import { test as base, expect, type Page } from '@playwright/test';

/** Console messages that are not app bugs (none for now: add a pattern only with a reason next to it). */
const IGNORED_CONSOLE: RegExp[] = [];

export interface ConsoleWatch {
  /** Errors seen so far (console.error, uncaught exceptions, failed requests the browser logs). */
  readonly errors: string[];
}

/**
 * Every test gets `consoleWatch`, and fails at the end if the page logged an error or threw.
 * A test that expects an error (e.g. a 401 it provokes) clears `consoleWatch.errors` itself.
 */
export const test = base.extend<{ consoleWatch: ConsoleWatch }>({
  consoleWatch: [
    async ({ page }, use, testInfo) => {
      const watch: ConsoleWatch = { errors: [] };
      await page.addInitScript(() => {
        window.addEventListener('securitypolicyviolation', ev => {
          console.error(`CSP violation: ${ev.violatedDirective} blocked ${ev.blockedURI || ev.sourceFile || 'inline'}`);
        });
      });
      page.on('console', msg => {
        if (msg.type() !== 'error') return;
        const text = msg.text();
        if (IGNORED_CONSOLE.some(re => re.test(text))) return;
        const at = msg.location();
        watch.errors.push(`${text}${at.url ? ` (${at.url}:${at.lineNumber})` : ''}`);
      });
      page.on('pageerror', err => watch.errors.push(`Uncaught: ${err.message}`));
      await use(watch);
      if (testInfo.status === testInfo.expectedStatus) {
        expect(watch.errors, `console errors on ${page.url()}`).toEqual([]);
      }
    },
    { auto: true },
  ],
});

export { expect };

/**
 * The page must never be wider than the device (the bug Mohamed saw in DevTools' mobile view).
 *
 * `innerWidth` alone is not enough: on a mobile viewport Chrome zooms out to fit wide content, and `innerWidth`
 * grows with it (360 → 858 on the admin screen), so `scrollWidth <= innerWidth` passed on a broken page.
 * So the device width from the Playwright project is checked as well.
 */
export async function expectNoHorizontalOverflow(page: Page): Promise<void> {
  const device = page.viewportSize()?.width ?? 0;
  const size = await page.evaluate(limit => {
    const root = document.scrollingElement ?? document.documentElement;
    const tooWide = (el: Element): boolean => el.getBoundingClientRect().width > limit + 1;
    // The innermost elements wider than the device: those are the ones to fix.
    const culprits = [...document.querySelectorAll<HTMLElement>('body *')]
      .filter(el => tooWide(el) && ![...el.children].some(tooWide))
      .slice(0, 6)
      .map(el => `${el.tagName.toLowerCase()}${el.classList.length ? '.' + [...el.classList].join('.') : ''} (${Math.round(el.getBoundingClientRect().width)}px)`);
    return { scrollWidth: root.scrollWidth, innerWidth, culprits };
  }, device);
  const hint = `too wide: ${size.culprits.join(', ') || '(none found)'}`;
  expect(size.innerWidth, `the page zoomed out to fit wide content; ${hint}`).toBe(device);
  expect(size.scrollWidth, `horizontal overflow; ${hint}`).toBeLessThanOrEqual(size.innerWidth);
}

/** Waits until Angular rendered the route (the bootstrap is async, the router lazy-loads). */
export async function settle(page: Page): Promise<void> {
  await page.waitForLoadState('networkidle');
  await page.locator('app-root > :not(router-outlet)').first().waitFor();
  // Fonts change line breaks and therefore widths.
  await page.evaluate(() => document.fonts.ready.then(() => undefined));
}

/** Finishes onboarding through the UI with the defaults (Cairo, default challenges). */
export async function onboard(page: Page, name = 'أحمد'): Promise<void> {
  await page.goto('/start');
  await settle(page);
  await page.getByLabel('تحب نناديك بإيه؟').fill(name);
  await page.getByRole('button', { name: 'يلا نبدأ، بسم الله' }).click();
  await expect(page).toHaveURL(/\/today$/);
}

/** A fresh email per call, so tests can run in parallel against one database. */
export function uniqueEmail(prefix = 'user'): string {
  return `${prefix}-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 8)}@e2e.test`;
}

export const ADMIN = {
  email: process.env['E2E_ADMIN_EMAIL'] ?? '',
  password: process.env['E2E_ADMIN_PASSWORD'] ?? '',
};

export async function login(page: Page, email: string, password: string): Promise<void> {
  await page.goto('/login');
  await settle(page);
  await page.getByLabel('الإيميل').fill(email);
  await page.getByLabel('كلمة السر', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'دخول', exact: true }).click();
  await expect(page).not.toHaveURL(/\/login$/);
}
