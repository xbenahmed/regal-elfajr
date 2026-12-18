import { expect, expectNoHorizontalOverflow, login, onboard, settle, test, uniqueEmail } from './fixtures';

test('onboarding validates empty/short name and saves chosen settings', async ({ page }) => {
  await page.goto('/start');
  await settle(page);

  await page.getByRole('button', { name: 'يلا نبدأ، بسم الله' }).click();
  await expect(page).toHaveURL(/\/start$/);
  await expect(page.locator('#onb-name')).toHaveAttribute('aria-invalid', 'true');
  await expect(page.locator('#onb-name-error')).toHaveText('اكتب اسمك.');

  await page.getByLabel('تحب نناديك بإيه؟').fill('أ');
  await expect(page.locator('#onb-name-error')).toHaveText('الاسم لازم يكون حرفين على الأقل.');

  await page.getByLabel('تحب نناديك بإيه؟').fill('أحمد');
  await expect(page.locator('#onb-name-error')).toHaveCount(0);
  await page.getByLabel('المحافظة').selectOption('alexandria');
  await page.getByRole('button', { name: 'يلا نبدأ، بسم الله' }).click();

  await expect(page).toHaveURL(/\/today$/);
  await settle(page);
  await expect(page.locator('h1.greet')).toContainText('أحمد');
  await expectNoHorizontalOverflow(page);

  await page.reload();
  await settle(page);
  await expect(page.locator('h1.greet')).toContainText('أحمد');
});

test('register, logout, and login validate forms and complete without console errors', async ({ page }) => {
  await onboard(page, 'يوسف');

  await page.goto('/register');
  await settle(page);

  await page.getByLabel('الاسم اللي يظهر').fill('');
  await page.getByRole('button', { name: 'إنشاء الحساب' }).click();
  await expect(page.locator('#reg-name-error')).toHaveText('اكتب اسمك.');
  await expect(page.locator('#reg-email-error')).toHaveText('اكتب الإيميل.');
  await expect(page.locator('.field-error')).toHaveCount(3);

  const email = uniqueEmail('flow');
  const password = 'FajrPass!2026';
  await page.getByLabel('الاسم اللي يظهر').fill('يوسف');
  await page.getByLabel('الإيميل').fill(email);
  await page.getByLabel('كلمة السر', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'إنشاء الحساب' }).click();

  await expect(page.locator('.code-box')).toHaveText(/^FJR-/);
  await page.getByRole('button', { name: 'حفظته، كمّل' }).click();
  await expect(page).toHaveURL(/\/today$/);

  await page.goto('/account');
  await settle(page);
  await expect(page.locator('.email')).toHaveText(email);
  await page.getByRole('button', { name: 'تسجيل الخروج' }).click();
  await expect(page).toHaveURL(/\/$/);

  await page.goto('/login');
  await settle(page);

  await page.getByRole('button', { name: 'دخول', exact: true }).click();
  await expect(page.locator('#login-email-error')).toHaveText('اكتب الإيميل.');
  await expect(page.locator('.field-error')).toHaveCount(2);

  await login(page, email, password);
  await expect(page).toHaveURL(/\/today$/);
  await settle(page);
  await expectNoHorizontalOverflow(page);

  await page.goto('/account');
  await settle(page);
  await expect(page.locator('.email')).toHaveText(email);
});

test('theme toggle is visible across screens, switches theme, and persists', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'dark' });
  await page.goto('/');
  await settle(page);

  const html = page.locator('html');
  const themeColor = page.locator('meta[name="theme-color"]');
  await expect(html).not.toHaveClass(/\blight\b/);
  await expect(themeColor).toHaveAttribute('content', '#0B0A16');

  const toLight = page.getByRole('button', { name: 'الوضع الفاتح' });
  await expect(toLight).toBeVisible();
  await expect(toLight).toHaveAttribute('aria-pressed', 'false');
  await toLight.click();

  await expect(html).toHaveClass(/\blight\b/);
  await expect(themeColor).toHaveAttribute('content', '#F8F3EA');
  const toDark = page.getByRole('button', { name: 'الوضع الليلي' });
  await expect(toDark).toHaveAttribute('aria-pressed', 'true');

  await onboard(page);
  await expect(html).toHaveClass(/\blight\b/);
  await expect(page.getByRole('button', { name: 'الوضع الليلي' })).toBeVisible();

  for (const route of ['/progress', '/groups', '/honor', '/account', '/about']) {
    await page.goto(route);
    await settle(page);
    await expect(page.getByRole('button', { name: 'الوضع الليلي' })).toBeVisible();
    await expectNoHorizontalOverflow(page);
  }

  await page.goto('/account');
  await settle(page);
  await page.getByRole('button', { name: 'الوضع الليلي' }).click();
  await expect(html).not.toHaveClass(/\blight\b/);
  await expect(page.getByRole('radio', { name: 'ليلي' })).toHaveAttribute('aria-checked', 'true');

  await page.getByRole('radio', { name: 'فاتح' }).click();
  await expect(html).toHaveClass(/\blight\b/);
  await expect(page.getByRole('button', { name: 'الوضع الليلي' })).toHaveAttribute('aria-pressed', 'true');

  await page.reload();
  await settle(page);
  await expect(html).toHaveClass(/\blight\b/);
});
