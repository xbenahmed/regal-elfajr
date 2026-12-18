import { ADMIN, expectNoHorizontalOverflow, login, onboard, settle, test } from './fixtures';

/** Every screen a guest can open. Each loads with no console error and no horizontal scroll. */
const GUEST_ROUTES = [
  '/',
  '/start',
  '/today',
  '/progress',
  '/groups',
  '/honor',
  '/account',
  '/about',
  '/accepted',
  '/azkar/am',
  '/azkar/pm',
  '/login',
  '/register',
  '/recover',
];

/** Signed-in screens, opened as the super admin (sees every admin screen too). */
const ADMIN_ROUTES = ['/groups', '/honor', '/account', '/messages', '/account/password', '/admin', '/admin/users', '/admin/groups', '/admin/messages', '/admin/rankings'];

test.describe('guest', () => {
  test.beforeEach(async ({ page }) => {
    await onboard(page);
  });

  for (const route of GUEST_ROUTES) {
    test(`${route} loads cleanly`, async ({ page }) => {
      await page.goto(route);
      await settle(page);
      await expectNoHorizontalOverflow(page);
    });
  }

});

test.describe('super admin', () => {
  test.beforeEach(async ({ page }) => {
    await onboard(page);
    await login(page, ADMIN.email, ADMIN.password);
  });

  for (const route of ADMIN_ROUTES) {
    test(`${route} loads cleanly`, async ({ page }) => {
      await page.goto(route);
      await settle(page);
      await expectNoHorizontalOverflow(page);
    });
  }
});

test('/start and / load on a fresh device (before onboarding)', async ({ page }) => {
  for (const route of ['/', '/start']) {
    await page.goto(route);
    await settle(page);
    await expectNoHorizontalOverflow(page);
  }
});
