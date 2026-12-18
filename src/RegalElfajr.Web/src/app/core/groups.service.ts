import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { DestroyRef, Injectable, Signal, computed, effect, inject, signal } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';
import { AuthService } from './auth.service';
import type { AuthResult } from './auth.service';
import { AUTH_ERRORS, AuthError, httpErrorToAuthError } from './auth-errors';
import { silentHttpContext } from './http-error.interceptor';
import { InboxService } from './inbox.service';
import { LocalStore } from './local-store.service';
import { CreateSelfGroupRequest, GroupPreview, MyGroup } from './models';

/** First load after start-up or sign-in; the cache is on screen meanwhile. */
const START_DELAY_MS = 1500;

/**
 * «مجموعتي» groups view. The last answer is cached in `groupsCache` and shown offline. Join and leave need the
 * network. A guest never causes a request: every call returns `error` without touching the server.
 */
@Injectable({ providedIn: 'root' })
export class GroupsService {
  private readonly store = inject(LocalStore);
  private readonly http = inject(HttpClient);
  private readonly inbox = inject(InboxService);
  private readonly auth = inject(AuthService);

  private readonly busy = signal(false);
  private running: Promise<void> | null = null;
  private timer: ReturnType<typeof setTimeout> | undefined;

  readonly groups: Signal<MyGroup[]> = computed(() => this.store.settings().groupsCache ?? []);
  readonly loading: Signal<boolean> = this.busy.asReadonly();
  readonly hasGroups = computed(() => this.groups().length > 0);
  /** False until the first answer arrives on this device (null cache), so a screen can show «loading», not «no groups». */
  readonly loaded = computed(() => this.store.settings().groupsCache !== null);

  private readonly sessionUser = computed(() => {
    const account = this.store.settings().account;
    return account && !account.sessionExpired ? account.userId : null;
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
    effect(() => {
      if (this.store.ready() && this.sessionUser()) {
        clearTimeout(this.timer);
        this.timer = setTimeout(() => void this.refresh(), START_DELAY_MS);
      }
    });
  }

  /** Reloads «mine». One at a time; resolves when done and never throws. Offline or a guest: the cache stays. */
  refresh(): Promise<void> {
    clearTimeout(this.timer);
    this.running ??= this.run().finally(() => (this.running = null));
    return this.running;
  }

  /** Creates a self-serve group for the caller, updates local group cache, and refreshes roles so Admin unlocks. */
  async create(request: CreateSelfGroupRequest): Promise<AuthResult<MyGroup>> {
    const result = await this.call(() => this.http.post<MyGroup>('/api/groups', request));
    if (result.ok) {
      await this.running;
      const created = result.value;
      const next = [...this.groups().filter(g => g.id !== created.id), created];
      await this.store.setSettings({ groupsCache: next }, { fromServer: true });
      await this.auth.refreshSession();
      this.afterMembershipChange();
    }
    return result;
  }

  /** Group name, kind, place, member count and admins for a code, shown before the user agrees to join. */
  async preview(code: string): Promise<AuthResult<GroupPreview>> {
    return this.call(() =>
      this.http.get<GroupPreview>('/api/groups/preview', { params: new HttpParams().set('code', code) }),
    );
  }

  async join(code: string): Promise<AuthResult<MyGroup>> {
    const result = await this.call(() => this.http.post<MyGroup>('/api/groups/join', { code }));
    if (result.ok) {
      // A refresh that started before the join would answer without the new group: let it land first.
      await this.running;
      const joined = result.value;
      const current = this.groups();
      const next = current.some(g => g.id === joined.id)
        ? current.map(g => (g.id === joined.id ? joined : g))
        : [...current, joined];
      await this.store.setSettings({ groupsCache: next }, { fromServer: true });
      this.afterMembershipChange();
    }
    return result;
  }

  async leave(groupId: string): Promise<AuthResult<void>> {
    const result = await this.call(() =>
      this.http.delete<void>(`/api/groups/${encodeURIComponent(groupId)}/membership`),
    );
    if (!result.ok) {
      return result;
    }
    await this.running;
    await this.store.setSettings({ groupsCache: this.groups().filter(g => g.id !== groupId) }, { fromServer: true });
    await this.auth.refreshSession();
    this.afterMembershipChange();
    return { ok: true, value: undefined };
  }

  /** A join or leave changes the inbox too (group messages follow membership). */
  private afterMembershipChange(): void {
    void this.inbox.refresh();
    void this.refresh();
  }

  private canCall(): boolean {
    return this.sessionUser() !== null && navigator.onLine !== false;
  }

  private async run(): Promise<void> {
    await this.store.loaded;
    if (!this.canCall()) {
      return;
    }
    const user = this.sessionUser();
    this.busy.set(true);
    try {
      const { items } = await firstValueFrom(
        this.http.get<{ items: MyGroup[] }>('/api/groups/mine', { context: silentHttpContext() }),
      );
      if (this.sessionUser() === user) {
        await this.store.setSettings({ groupsCache: items }, { fromServer: true });
      }
    } catch (err) {
      await this.expireOn401(err);
    } finally {
      this.busy.set(false);
    }
  }

  /** Same mapping as AuthService, plus the guest/offline short-cuts and the 401 → session-expired rule. */
  private async call<T>(request: () => Observable<T>): Promise<AuthResult<T>> {
    await this.store.loaded;
    if (this.sessionUser() === null) {
      return { ok: false, error: 'error' };
    }
    if (navigator.onLine === false) {
      return { ok: false, error: 'offline' };
    }
    try {
      return { ok: true, value: await firstValueFrom(request()) };
    } catch (err) {
      await this.expireOn401(err);
      return { ok: false, error: httpErrorToAuthError(err) };
    }
  }

  private async expireOn401(err: unknown): Promise<void> {
    if (err instanceof HttpErrorResponse && err.status === 401) {
      const account = this.store.settings().account;
      if (account) {
        await this.store.setSettings({ account: { ...account, sessionExpired: true } }, { fromServer: true });
      }
    }
  }
}
