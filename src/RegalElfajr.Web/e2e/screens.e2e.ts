import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import type { Page } from '@playwright/test';
import { ADMIN, login, onboard, settle, test } from './fixtures';

/**
 * Screenshot generator (skipped in normal test runs):
 *   SCREENS=1 npx playwright test screens
 * Captures docs/screenshots/{today,progress,honor,groups,admin-rankings}-{mobile,desktop}-{light,dark}.png
 * plus full screen & design mockup comparisons in e2e/.screens/.
 */
test.skip(!process.env['SCREENS'], 'set SCREENS=1 to capture screenshots');

const OUT = resolve(__dirname, '.screens');
const DOCS_OUT = resolve(__dirname, '../../../docs/screenshots');
const DESIGN = resolve(__dirname, '../../../docs/design/screens');

const PORTFOLIO_SCREENS = new Set(['today', 'progress', 'honor', 'groups', 'admin-rankings']);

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
  ['azkar-am', '/azkar/am'],
  ['azkar-pm', '/azkar/pm'],
  ['register', '/register', 'register'],
  ['login', '/login'],
  ['recover', '/recover'],
];

const SIGNED_IN: [name: string, route: string, design?: string][] = [
  ['honor', '/honor', 'honor'],
  ['groups', '/groups', 'groups'],
  ['account-signed-in', '/account'],
  ['admin', '/admin', 'admin'],
  ['admin-groups', '/admin/groups', 'admin-groups'],
  ['admin-users', '/admin/users'],
  ['admin-messages', '/admin/messages'],
  ['admin-rankings', '/admin/rankings'],
];

async function useTheme(page: Page, theme: 'dark' | 'light'): Promise<void> {
  await page.addInitScript(t => localStorage.setItem('rf.theme', t), theme);
}

async function shoot(page: Page, projectName: string, theme: string, list: typeof GUEST, onlyPortfolio = false): Promise<void> {
  for (const [name, route] of list) {
    if (onlyPortfolio && !PORTFOLIO_SCREENS.has(name)) continue;
    await page.goto(route);
    await settle(page);
    await page.evaluate(t => {
      const light = t === 'light';
      document.documentElement.classList.toggle('light', light);
      const meta = document.querySelector('meta[name="theme-color"]');
      if (meta) meta.setAttribute('content', light ? '#F8F3EA' : '#0B0A16');
    }, theme);
    await page.screenshot({ path: `${OUT}/${projectName}/${theme}/${name}.png`, fullPage: true });
    if (PORTFOLIO_SCREENS.has(name)) {
      await page.screenshot({ path: `${DOCS_OUT}/${name}-${projectName}-${theme}.png`, fullPage: true });
    }
  }
}

for (const theme of ['light', 'dark'] as const) {
  test(`guest screens · ${theme}`, async ({ page }, testInfo) => {
    test.setTimeout(120_000);
    await useTheme(page, theme);
    await onboard(page);
    await shoot(page, testInfo.project.name, theme, GUEST.filter(([n]) => n !== 'honor' && n !== 'groups'));
  });

  test(`signed-in screens · ${theme}`, async ({ page }, testInfo) => {
    test.setTimeout(120_000);
    await useTheme(page, theme);
    await onboard(page);
    await login(page, ADMIN.email, ADMIN.password);
    await shoot(page, testInfo.project.name, theme, SIGNED_IN);
  });

  test(`design mockups · ${theme}`, async ({ browser }, testInfo) => {
    test.setTimeout(120_000);
    if (testInfo.project.name !== 'mobile') return;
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
