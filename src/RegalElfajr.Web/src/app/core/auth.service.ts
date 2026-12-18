import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { loginPlan } from './account-rules';
import { AUTH_ERRORS, AuthError, httpErrorToAuthError } from './auth-errors';
import { silentHttpContext } from './http-error.interceptor';
import { LocalStore } from './local-store.service';
import { AccountDto, AccountInfo, Settings } from './models';
import { applyServerProfile } from './profile-sync';
import { pushGovernorate } from './push-request';
import { SyncService } from './sync.service';
import { ThemeService } from './theme.service';

export type AuthResult<T> = { ok: true; value: T } | { ok: false; error: AuthError };

export interface RegisterInput {
  name: string;
  avatarKey: string;
  email: string;
  password: string;
  showOnLeaderboard: boolean;
}

interface AuthResponse {
  user: AccountDto;
  recoveryCode?: string;
}

/** Accounts. The server owns the cookie; the device remembers who is signed in (`settings.account`). */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly store = inject(LocalStore);
  private readonly http = inject(HttpClient);
  private readonly sync = inject(SyncService);
  private readonly theme = inject(ThemeService);

  readonly account = computed<AccountInfo | null>(() => this.store.settings().account);
  readonly signedIn = computed(() => this.account() !== null);
  readonly sessionExpired = computed(() => this.account()?.sessionExpired ?? false);
  readonly mustChangePassword = computed(() => this.account()?.mustChangePassword ?? false);

  constructor() {
    // Never blocks start-up: confirm the cookie is still good in the background.
    void this.store.loaded.then(() => this.checkSession());
  }

  async register(input: RegisterInput): Promise<AuthResult<{ recoveryCode: string }>> {
    const s = this.store.settings();
    const body = {
      email: input.email.trim(),
      password: input.password,
      profile: {
        displayName: input.name.trim(),
        avatarKey: input.avatarKey,
        governorate: pushGovernorate(s).id,
        enabledHabits: s.enabledHabits,
        quranGoal: s.quranGoal,
        showOnLeaderboard: input.showOnLeaderboard,
        theme: this.theme.setting(),
      },
    };
    const result = await this.call(() => this.http.post<AuthResponse>('/api/auth/register', body));
    if (!result.ok) {
      return result;
    }
    await this.signedInAs(result.value.user, true);
    return { ok: true, value: { recoveryCode: result.value.recoveryCode ?? '' } };
  }

  async login(email: string, password: string): Promise<AuthResult<void>> {
    const result = await this.call(() => this.http.post<AuthResponse>('/api/auth/login', { email: email.trim(), password }));
    if (!result.ok) {
      return result;
    }
    await this.signedInAs(result.value.user, false);
    return { ok: true, value: undefined };
  }

  async recover(email: string, code: string, newPassword: string): Promise<AuthResult<{ recoveryCode: string }>> {
    const result = await this.call(() =>
      this.http.post<AuthResponse>('/api/auth/recover', { email: email.trim(), recoveryCode: code, newPassword }),
    );
    if (!result.ok) {
      return result;
    }
    await this.signedInAs(result.value.user, false);
    return { ok: true, value: { recoveryCode: result.value.recoveryCode ?? '' } };
  }

  async changePassword(current: string, next: string): Promise<AuthResult<void>> {
    const result = await this.call(() =>
      this.http.post<void>('/api/auth/change-password', { currentPassword: current, newPassword: next }),
    );
    const account = this.account();
    if (result.ok && account) {
      await this.store.setSettings({ account: { ...account, mustChangePassword: false } }, { fromServer: true });
    }
    return result.ok ? { ok: true, value: undefined } : result;
  }

  async newRecoveryCode(password: string): Promise<AuthResult<{ recoveryCode: string }>> {
    return this.call(() => this.http.post<{ recoveryCode: string }>('/api/auth/recovery-code', { password }));
  }

  /**
   * Signs out and wipes the device's logs and profile (the data lives on the server). Unless `force`, a final sync
   * runs first, and `'unsynced'` is returned when rows could not be pushed so the screen can ask.
   */
  async logout(force = false): Promise<'ok' | 'unsynced'> {
    if (!force) {
      await this.sync.syncNow();
      if ((await this.store.countUnsynced()) > 0) {
        return 'unsynced';
      }
    }
    try {
      await firstValueFrom(this.http.post<void>('/api/auth/logout', { pushEndpoint: this.store.settings().pushEndpoint }));
    } catch {
      // offline: the cookie expires on its own; the device is wiped either way
    }
    await this.store.clearAccountData();
    return 'ok';
  }

  async deleteAccount(password: string): Promise<AuthResult<void>> {
    const result = await this.call(() => this.http.post<void>('/api/auth/delete-account', { password }));
    if (!result.ok) {
      return result;
    }
    await this.store.clearAccountData();
    return { ok: true, value: undefined };
  }

  /** After register / login / recover: decide what happens to the logs on the device, then adopt the account. */
  private async signedInAs(user: AccountDto, fromRegister: boolean): Promise<void> {
    const previous = this.store.settings().account;
    const plan = loginPlan(previous?.userId ?? null, user.id);
    if (plan === 'wipe') {
      await this.store.clearAccountData();
    }
    const info: AccountInfo = {
      userId: user.id,
      email: user.email,
      roles: user.roles,
      mustChangePassword: user.mustChangePassword,
      sessionExpired: false,
    };
    // Register: the device seeded the account, so the device profile stays. Login: the account wins.
    const profile: Partial<Settings> = fromRegister
      ? {
          profileDirty: false,
          profileUpdatedAt: user.profile.updatedAt,
          showOnLeaderboard: user.profile.showOnLeaderboard,
          theme: user.profile.theme,
        }
      : (applyServerProfile(this.store.settings(), user.profile, true) ?? {});
    await this.store.setSettings({ ...profile, account: info, pushSynced: null }, { fromServer: true });
    if (plan === 'merge' || fromRegister) {
      await this.store.markAllUnsynced();
    }
    void this.sync.syncNow();
  }

  /** Re-reads `/api/auth/me` so role promotions or revocations (e.g. creating or leaving a group) reflect immediately. */
  async refreshSession(): Promise<void> {
    await this.checkSession();
  }

  private async checkSession(): Promise<void> {
    const account = this.account();
    if (!account || account.sessionExpired || navigator.onLine === false) {
      return;
    }
    try {
      const { user } = await firstValueFrom(
        this.http.get<AuthResponse>('/api/auth/me', { context: silentHttpContext() }),
      );
      if (user.id === account.userId) {
        await this.store.setSettings(
          { account: { ...account, roles: user.roles, mustChangePassword: user.mustChangePassword } },
          { fromServer: true },
        );
      }
    } catch (err) {
      if (err instanceof HttpErrorResponse && err.status === 401) {
        await this.store.setSettings({ account: { ...account, sessionExpired: true } }, { fromServer: true });
      }
    }
  }

  private async call<T>(request: () => import('rxjs').Observable<T>): Promise<AuthResult<T>> {
    try {
      return { ok: true, value: await firstValueFrom(request()) };
    } catch (err) {
      return { ok: false, error: httpErrorToAuthError(err) };
    }
  }
}
