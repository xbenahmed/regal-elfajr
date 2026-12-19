import { inject } from '@angular/core';
import { CanActivateChildFn, CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { LocalStore } from './local-store.service';

// Every guard resolves its dependencies BEFORE the first `await`: the injection context exists only while the guard
// runs synchronously, so an `inject()` after `await` throws NG0203 (Mohamed's Chrome test, 2026-12-16).

/** Returning or signed-in users go straight to `/today` instead of seeing the landing screen again. */
export const landingRedirect: CanActivateFn = async () => {
  const store = inject(LocalStore);
  const auth = inject(AuthService);
  const router = inject(Router);
  await store.loaded;
  return store.settings().onboardedAt !== null || auth.signedIn() ? router.createUrlTree(['/today']) : true;
};

/** Login, register and recover are for guests. A signed-in user goes to «حسابي» instead. */
export const guestOnly: CanActivateFn = async () => {
  const store = inject(LocalStore);
  const auth = inject(AuthService);
  const router = inject(Router);
  await store.loaded;
  // An expired session may sign in again (or as someone else).
  return auth.signedIn() && !auth.sessionExpired() ? router.createUrlTree(['/account']) : true;
};

/** Change-password and delete-account need an account. */
export const signedIn: CanActivateFn = async () => {
  const store = inject(LocalStore);
  const auth = inject(AuthService);
  const router = inject(Router);
  await store.loaded;
  return auth.signedIn() ? true : router.createUrlTree(['/login']);
};

/**
 * The admin area needs a signed-in account with the `Admin` or `SuperAdmin` role.
 * UX only: the server enforces every admin call (DB-backed policies), so this just keeps the screens out of reach.
 */
export const adminOnly: CanActivateFn = async () => {
  const store = inject(LocalStore);
  const auth = inject(AuthService);
  const router = inject(Router);
  await store.loaded;
  const roles = auth.account()?.roles ?? [];
  const isAdmin = roles.includes('Admin') || roles.includes('SuperAdmin');
  return auth.signedIn() && isAdmin ? true : router.createUrlTree(['/account']);
};

/** After an admin reset the app forces a password change before anything else. */
export const passwordChange: CanActivateChildFn = async () => {
  const store = inject(LocalStore);
  const auth = inject(AuthService);
  const router = inject(Router);
  await store.loaded;
  return auth.mustChangePassword() ? router.createUrlTree(['/account/password']) : true;
};
