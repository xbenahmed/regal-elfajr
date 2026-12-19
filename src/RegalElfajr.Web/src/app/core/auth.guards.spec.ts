import { computed, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { AuthService } from './auth.service';
import { adminOnly, guestOnly, landingRedirect, passwordChange, signedIn } from './auth.guards';
import { LocalStore } from './local-store.service';

type Account = { roles: string[]; sessionExpired: boolean; mustChangePassword: boolean } | null;

/** `loaded` resolves only when the test says so, so every guard really awaits (the NG0203 regression). */
class SlowStore {
  private release!: () => void;
  readonly loaded = new Promise<void>(resolve => (this.release = resolve));
  onboardedAt: string | null = null;
  settings(): { onboardedAt: string | null } {
    return { onboardedAt: this.onboardedAt };
  }
  open(): void {
    this.release();
  }
}

class FakeAuth {
  readonly account = signal<Account>(null);
  readonly signedIn = computed(() => this.account() !== null);
  readonly sessionExpired = computed(() => this.account()?.sessionExpired ?? false);
  readonly mustChangePassword = computed(() => this.account()?.mustChangePassword ?? false);
}

describe('auth guards', () => {
  let store: SlowStore;
  let auth: FakeAuth;

  beforeEach(() => {
    store = new SlowStore();
    auth = new FakeAuth();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: LocalStore, useValue: store }, { provide: AuthService, useValue: auth }],
    });
  });

  /** Starts the guard inside the injection context, then lets the store load (the context is gone by then). */
  async function run(guard: typeof guestOnly | typeof passwordChange): Promise<boolean | UrlTree> {
    const pending = TestBed.runInInjectionContext(
      () => guard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot) as Promise<boolean | UrlTree>,
    );
    store.open();
    return pending;
  }

  const url = (result: boolean | UrlTree) => (result instanceof UrlTree ? TestBed.inject(Router).serializeUrl(result) : result);

  it('guestOnly lets a guest in, without NG0203 after the await', async () => {
    expect(await run(guestOnly)).toBe(true);
  });

  it('guestOnly redirects a signed-in user after the store loads', async () => {
    auth.account.set({ roles: [], sessionExpired: false, mustChangePassword: false });
    expect(url(await run(guestOnly))).toBe('/account');
  });

  it('signedIn sends a guest to /login', async () => {
    expect(url(await run(signedIn))).toBe('/login');
  });

  it('adminOnly needs the Admin or SuperAdmin role', async () => {
    auth.account.set({ roles: ['Admin'], sessionExpired: false, mustChangePassword: false });
    expect(await run(adminOnly)).toBe(true);
  });

  it('adminOnly sends a plain user to /account', async () => {
    auth.account.set({ roles: [], sessionExpired: false, mustChangePassword: false });
    expect(url(await run(adminOnly))).toBe('/account');
  });

  it('passwordChange forces /account/password after an admin reset', async () => {
    auth.account.set({ roles: [], sessionExpired: false, mustChangePassword: true });
    expect(url(await run(passwordChange))).toBe('/account/password');
  });

  it('landingRedirect lets a fresh guest see landing', async () => {
    expect(await run(landingRedirect)).toBe(true);
  });

  it('landingRedirect sends an onboarded guest straight to /today', async () => {
    store.onboardedAt = '2026-12-19T10:00:00.000Z';
    expect(url(await run(landingRedirect))).toBe('/today');
  });

  it('landingRedirect sends a signed-in user straight to /today even on a fresh device', async () => {
    auth.account.set({ roles: [], sessionExpired: false, mustChangePassword: false });
    expect(url(await run(landingRedirect))).toBe('/today');
  });
});
