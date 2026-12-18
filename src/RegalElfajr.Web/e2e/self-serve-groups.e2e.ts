import { ADMIN, expect, expectNoHorizontalOverflow, login, onboard, settle, test, uniqueEmail } from './fixtures';

async function registerUser(
  page: import('@playwright/test').Page,
  name: string,
  email: string,
  password: string,
): Promise<void> {
  await page.goto('/register');
  await settle(page);
  await page.getByLabel('الاسم اللي يظهر').fill(name);
  await page.getByLabel('الإيميل').fill(email);
  await page.getByLabel('كلمة السر', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'إنشاء الحساب' }).click();
  await expect(page.locator('.code-box')).toHaveText(/^FJR-/, { timeout: 15_000 });
  await page.getByRole('button', { name: 'حفظته، كمّل' }).click();
  await expect(page).toHaveURL(/\/today$/);
  await settle(page);
}

test('self-serve groups: create, share link, second user joins, creator sees member in admin panel, super admin sees creator & deletes', async ({
  page,
  browser,
  context,
}) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  const password = 'FajrPass!2026';
  const creatorEmail = uniqueEmail('creator');
  const memberEmail = uniqueEmail('member');
  const groupName = `شلة ${creatorEmail.slice(8, 16)}`;

  // 1. User 1 registers and opens «مجموعتي»
  await onboard(page, 'كريم');
  await registerUser(page, 'كريم', creatorEmail, password);

  await page.goto('/groups');
  await settle(page);
  await expectNoHorizontalOverflow(page);

  // 2. Empty validation + create group + success screen (copy, share, WhatsApp link)
  await page.locator('.head-actions').getByRole('button', { name: 'أنشئ مجموعة' }).click();
  await page.getByRole('button', { name: 'أنشئ المجموعة' }).click();
  await expect(page.locator('#create-group-name-error')).toHaveText('اكتب اسم المجموعة.');

  await page.getByLabel('اسم المجموعة').fill(groupName);
  await page.getByLabel('نوع المجموعة').selectOption('friends');
  await page.getByLabel('المكان (اختياري)').fill('المعادي');
  await page.getByRole('button', { name: 'أنشئ المجموعة' }).click();

  await expect(page.locator('.link-box')).toHaveText(/\/join\/FJR-[A-Z0-9]{5}$/, { timeout: 10_000 });
  const joinUrl = (await page.locator('.link-box').textContent())!.trim();
  const joinPath = new URL(joinUrl).pathname;

  await page.getByRole('button', { name: 'نسخ اللينك' }).click();
  await expect(page.locator('app-create-group-dialog .copied')).toHaveText('اتنسخ اللينك');
  const waHref = await page.locator('app-create-group-dialog a.btn-wa').getAttribute('href');
  expect(waHref).toContain('https://wa.me/?text=');

  await page.getByRole('button', { name: 'تم' }).click();
  await expect(page.locator('app-group-card')).toContainText(groupName);
  await expectNoHorizontalOverflow(page);

  // 3. Creator immediately gets «لوحة الأدمن» in «حسابي» scoped to their group
  await page.goto('/account');
  await settle(page);
  const adminLink = page.getByRole('link', { name: 'لوحة الأدمن' });
  await expect(adminLink).toBeVisible();
  await adminLink.click();
  await expect(page).toHaveURL(/\/admin/);
  await settle(page);
  await expectNoHorizontalOverflow(page);

  // 4. Second user registers and opens /join/{code}
  const viewport = page.viewportSize() ?? { width: 360, height: 740 };
  const secondContext = await browser.newContext({ viewport });
  const secondPage = await secondContext.newPage();
  try {
    await onboard(secondPage, 'عمر');
    await registerUser(secondPage, 'عمر', memberEmail, password);
    await secondPage.goto(joinPath);
    await settle(secondPage);
    await expect(secondPage.getByRole('heading', { name: `تنضم لـ«${groupName}»؟` })).toBeVisible();
    await secondPage.locator('app-join-confirm').getByRole('button', { name: 'انضم', exact: true }).click();
    await expect(secondPage.getByText(`أهلًا بيك في «${groupName}»`)).toBeVisible();
    await expectNoHorizontalOverflow(secondPage);
  } finally {
    await secondContext.close();
  }

  // 5. Creator opens /admin overview and sees aggregate count only (no member names or /admin/users)
  await page.goto('/admin');
  await settle(page);
  await expect(page.getByText('عمر')).toHaveCount(0);
  await expect(page.getByRole('link', { name: 'المستخدمين' })).toHaveCount(0);
  await expect(page.getByRole('link', { name: 'الرسائل' })).toHaveCount(0);
  await expectNoHorizontalOverflow(page);

  // 6. SuperAdmin sees creator & created date on /admin/groups and deletes the test group
  const superContext = await browser.newContext({ viewport });
  const superPage = await superContext.newPage();
  try {
    await onboard(superPage, 'مشرف');
    await login(superPage, ADMIN.email, ADMIN.password);
    await superPage.goto('/admin/groups');
    await settle(superPage);
    const row = superPage.locator('table.gt tbody tr', { hasText: groupName });
    await expect(row).toBeVisible();
    await expect(row).toContainText('كريم');
    await expectNoHorizontalOverflow(superPage);

    await row.getByRole('button', { name: 'إدارة' }).click();
    await superPage.getByRole('button', { name: 'حذف المجموعة نهائيًا' }).click();
    await superPage.getByRole('button', { name: 'تأكيد الحذف النهائي' }).click();
    await expect(row).toHaveCount(0);
  } finally {
    await superContext.close();
  }
});
