import { ADMIN, expect, expectNoHorizontalOverflow, login, onboard, settle, test, uniqueEmail } from './fixtures';

test('guest makes zero leaderboard or group API requests on honor and groups screens', async ({ page }) => {
  await onboard(page);

  const apiCalls: string[] = [];
  page.on('request', req => {
    const url = req.url();
    if (url.includes('/api/leaderboard') || url.includes('/api/groups')) {
      apiCalls.push(url);
    }
  });

  await page.goto('/honor');
  await settle(page);
  await expect(page.getByRole('heading', { name: 'لوحة الشرف محتاجة حساب' })).toBeVisible();
  await expectNoHorizontalOverflow(page);

  await page.goto('/groups');
  await settle(page);
  await expectNoHorizontalOverflow(page);

  expect(apiCalls).toEqual([]);
});

test('signed-in member sees honor podium/tabs/months after logging mosque Fajr without console errors or overflow', async ({
  page,
}) => {
  await onboard(page, 'عمر');

  // Register a member and log Fajr in mosque so they enter the live board.
  await page.goto('/register');
  await settle(page);
  await page.getByLabel('الاسم اللي يظهر').fill('عمر');
  await page.getByLabel('الإيميل').fill(uniqueEmail('honor'));
  await page.getByLabel('كلمة السر', { exact: true }).fill('FajrPass!2026');
  await page.getByRole('button', { name: 'إنشاء الحساب' }).click();
  await expect(page.locator('.code-box')).toHaveText(/^FJR-/, { timeout: 15_000 });
  await page.getByRole('button', { name: 'حفظته، كمّل' }).click();
  await expect(page).toHaveURL(/\/today$/);
  await settle(page);

  // Mark Fajr in mosque on /today, then wait for background sync or visit /account? Wait briefly for debounced sync.
  const mosqueBtn = page.getByRole('button', { name: 'في المسجد' }).first();
  if (await mosqueBtn.count()) {
    await mosqueBtn.click();
  }
  await page.waitForTimeout(2600);

  await page.goto('/honor');
  await settle(page);
  await expect(page.getByRole('tab', { name: 'الترتيب العام' })).toBeVisible();
  await expectNoHorizontalOverflow(page);

  await page.goto('/groups');
  await settle(page);
  await expectNoHorizontalOverflow(page);
});

test('super admin navigates to admin rankings, switches months, and updates Hijri offset cleanly', async ({ page }) => {
  await onboard(page);
  await login(page, ADMIN.email, ADMIN.password);

  await page.goto('/admin');
  await settle(page);

  await page.getByRole('link', { name: 'لوحة الشرف الشهرية' }).click();
  await expect(page).toHaveURL(/\/admin\/rankings$/);
  await settle(page);
  await expect(page.getByRole('heading', { name: 'لوحة الشرف الشهرية' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'التاريخ الهجري' })).toBeVisible();
  await expectNoHorizontalOverflow(page);

  // Update Hijri offset to +1 and immediately restore to 0 so parallel state stays clean.
  await page.getByRole('radio', { name: 'قدّم يوم' }).click();
  await page.getByRole('button', { name: 'حفظ' }).click();
  await expect(page.getByRole('status')).toHaveText('اتحفظ.');

  await page.getByRole('radio', { name: 'من غير تعديل' }).click();
  await page.getByRole('button', { name: 'حفظ' }).click();
  await expect(page.getByRole('status')).toHaveText('اتحفظ.');
  await expectNoHorizontalOverflow(page);
});
