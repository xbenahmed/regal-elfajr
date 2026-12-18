import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import type { Page } from '@playwright/test';
import { ADMIN, login, onboard, settle, test } from './fixtures';

/**
 * Not a check: `SCREENS=1 npx playwright test screens --project=mobile` saves full-page screenshots of every
 * screen at 360px, dark and light, next to the design mockups, into e2e/.screens/ for a side-by-side look.
 */
test.skip(!process.env['SCREENS'], 'set SCREENS=1 to capture screenshots');

const OUT = resolve(__dirname, '.screens');
const DESIGN = resolve(__dirname, '../../../docs/design/screens');

const GUEST: [name: string, route: string, design?: string][] = [
  ['landing', '/', 'welcome'],
  ['start', '/start', 'onboarding'],
  ['today', '/today', 'today'],
  ['progress', '/progress', 'progress'],
  ['groups', '/groups', 'groups'],
  ['honor', '/honor', 'honor'],
  ['account', '/account'],
  ['about', '/about', 'about'],
  ['accepted', '/accepted', 'accepted'],
  ['register', '/register', 'register'],
  ['login', '/login'],
  ['recover', '/recover'],
];

const SIGNED_IN: [name: string, route: string, design?: string][] = [
  ['account-signed-in', '/account'],
  ['admin', '/admin', 'admin'],
  ['admin-groups', '/admin/groups', 'admin-groups'],
  ['admin-users', '/admin/users'],
  ['admin-messages', '/admin/messages'],
];

async function useTheme(page: Page, theme: 'dark' | 'light'): Promise<void> {
  await page.addInitScript(t => localStorage.setItem('rf.theme', t), theme);
}

async function shoot(page: Page, theme: string, list: typeof GUEST): Promise<void> {
  for (const [name, route] of list) {
    await page.goto(route);
    await settle(page);
    await page.screenshot({ path: `${OUT}/${theme}/${name}.png`, fullPage: true });
  }
}

for (const theme of ['dark', 'light'] as const) {
  test(`guest screens · ${theme}`, async ({ page }) => {
    test.setTimeout(120_000);
    await useTheme(page, theme);
    await onboard(page);
    await shoot(page, theme, GUEST);
  });

  test(`signed-in screens · ${theme}`, async ({ page }) => {
    test.setTimeout(120_000);
    await useTheme(page, theme);
    await onboard(page);
    await login(page, ADMIN.email, ADMIN.password);
    await shoot(page, theme, SIGNED_IN);
  });

  test(`design mockups · ${theme}`, async ({ browser }) => {
    test.setTimeout(120_000);
    const page = await browser.newPage({ viewport: { width: 390, height: 844 } });
    const dir = theme === 'dark' ? DESIGN : `${DESIGN}/light`;
    for (const [, , design] of [...GUEST, ...SIGNED_IN]) {
      if (!design) continue;
      await page.goto(pathToFileURL(`${dir}/${design}.html`).href);
      await page.waitForLoadState('load');
      await page.screenshot({ path: `${OUT}/${theme}/design-${design}.png`, fullPage: true });
    }
    await page.close();
  });
}
