import { expect, onboard, settle, test } from './fixtures';

test('service worker controls /start and supports offline navigation', async ({ page, consoleWatch }) => {
  test.setTimeout(60_000);

  await page.goto('/');
  await settle(page);

  await page.evaluate(async () => {
    const reg = await navigator.serviceWorker.ready;
    if (!reg.active) {
      await new Promise<void>(resolve => {
        const sw = reg.installing ?? reg.waiting;
        if (!sw) {
          resolve();
          return;
        }
        sw.addEventListener('statechange', () => {
          if (sw.state === 'activated') resolve();
        });
      });
    }
  });

  // Reload so the activated service worker controls this client.
  await page.reload();
  await settle(page);
  const controlled = await page.evaluate(() => navigator.serviceWorker.controller !== null);
  expect(controlled).toBe(true);

  const startRes = await page.goto('/start');
  expect(startRes?.status()).toBe(200);
  await settle(page);
  await expect(page.getByRole('heading', { name: 'أهلًا بيك في التحدّي' })).toBeVisible();

  await onboard(page);

  // Navigate offline to /start and app routes: SW must serve the SPA shell, never 504.
  await page.context().setOffline(true);
  try {
    for (const route of ['/start', '/today', '/progress', '/groups', '/honor', '/account', '/about']) {
      const res = await page.goto(route);
      expect(res?.status(), `offline status for ${route}`).toBe(200);
      await settle(page);
    }
  } finally {
    await page.context().setOffline(false);
  }
  expect(consoleWatch.errors).toEqual([]);
});
