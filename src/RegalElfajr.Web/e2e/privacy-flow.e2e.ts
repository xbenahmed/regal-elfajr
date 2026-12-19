import { ADMIN, expect, login, onboard, settle, test, uniqueEmail } from './fixtures';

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

async function logFajrMosqueAndSync(page: import('@playwright/test').Page): Promise<void> {
  await page.goto('/today');
  await settle(page);
  const syncDone = page.waitForResponse(
    res => res.url().includes('/api/sync') && res.request().method() === 'POST' && res.status() === 200,
    { timeout: 15_000 },
  );
  await page.getByRole('button', { name: 'في المسجد' }).first().click();
  await syncDone;
  await settle(page);
}

test('privacy flow (mobile 360px, light): encouragement-only messaging, anonymity, SuperAdmin sender, and opt-out', async ({
  page,
  browser,
  consoleWatch,
}, testInfo) => {
  test.skip(testInfo.project.name !== 'mobile', 'mobile-only 360px light spec (avoids duplicate run within 5-min leaderboard cache)');
  test.setTimeout(60_000);
  await page.setViewportSize({ width: 360, height: 740 });
  const password = 'FajrPass!2026';
  const emailA = uniqueEmail('priv-a');
  const emailB = uniqueEmail('priv-b');
  const nameA = 'خالد الفجري';
  const nameB = 'طارق السكندري';
  const groupName = `نور ${emailA.slice(7, 13)}`;

  // Pre-seed B's account & Fajr log before A creates the group so the 5-min server leaderboard cache includes both
  const ctxB = await browser.newContext({ viewport: { width: 360, height: 740 } });
  const pageB = await ctxB.newPage();
  try {
    await onboard(pageB, nameB);
    await registerUser(pageB, nameB, emailB, password);
    await logFajrMosqueAndSync(pageB);

    // 1. A registers, logs Fajr in mosque, creates a group, checks admin panel hides names & composer
    await onboard(page, nameA);
    await registerUser(page, nameA, emailA, password);
    await logFajrMosqueAndSync(page);

    await page.goto('/groups');
    await settle(page);
    await page.locator('.head-actions').getByRole('button', { name: 'أنشئ مجموعة' }).click();
    await page.getByLabel('اسم المجموعة').fill(groupName);
    await page.getByLabel('نوع المجموعة').selectOption('friends');
    await page.getByRole('button', { name: 'أنشئ المجموعة' }).click();
    await expect(page.locator('.link-box')).toHaveText(/\/join\/FJR-[A-Z0-9]{5}$/, { timeout: 10_000 });
    const joinPath = new URL((await page.locator('.link-box').textContent())!.trim()).pathname;
    await page.getByRole('button', { name: 'تم' }).click();

    await page.goto('/admin');
    await settle(page);
    await expect(page.getByText(nameB)).toHaveCount(0);
    await expect(page.getByRole('link', { name: 'الرسائل' })).toHaveCount(0);
    await expect(page.getByRole('link', { name: 'المستخدمين' })).toHaveCount(0);
    await expect(page.locator('app-compose-message')).toHaveCount(0);

    // 2. B joins via link (sees no admin name), sends encouragement to A
    await pageB.goto(joinPath);
    await settle(pageB);
    await expect(pageB.getByRole('heading', { name: `تنضم لـ«${groupName}»؟` })).toBeVisible();
    await expect(pageB.locator('app-join-confirm')).not.toContainText(nameA);
    await pageB.locator('app-join-confirm').getByRole('button', { name: 'انضم', exact: true }).click();
    await expect(pageB.locator('app-group-card')).toContainText(groupName);
    await expect(pageB.locator('app-group-card')).not.toContainText(nameA);

    await pageB.goto('/groups');
    await settle(pageB);
    const rowA = pageB.locator('app-group-top .row', { hasText: nameA });
    await expect(rowA).toBeVisible({ timeout: 10_000 });
    await rowA.getByRole('button', { name: 'تشجيع' }).click();
    const sendDone = pageB.waitForResponse(
      res => res.url().includes('/encourage') && res.request().method() === 'POST',
      { timeout: 10_000 },
    );
    await pageB.locator('.picker-item', { hasText: 'شِد حيلك يا بطل' }).click();
    expect((await sendDone).status()).toBe(200);

    // 3. A sees «وصلك تشجيع من صديق في مجموعتك» with no sender name
    await page.goto('/messages');
    await settle(page);
    await expect(page.locator('body')).toContainText('وصلك تشجيع من صديق في مجموعتك: شِد حيلك يا بطل');
    await expect(page.locator('body')).not.toContainText(nameB);

    // 4. SuperAdmin messages B -> B sees sender strictly as «رجال الفجر»
    const ctxS = await browser.newContext({ viewport: { width: 360, height: 740 } });
    const pageS = await ctxS.newPage();
    try {
      await onboard(pageS, 'مدير');
      await login(pageS, ADMIN.email, ADMIN.password);
      const sentOk = await pageS.evaluate(async () => {
        const res = await fetch('/api/admin/messages', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json', 'X-Requested-With': 'XMLHttpRequest' },
          body: JSON.stringify({ target: 'all', kind: 'admin', body: 'رسالة اختبار من الإدارة' }),
        });
        return res.status;
      });
      expect(sentOk).toBe(201);
    } finally {
      await ctxS.close();
    }

    await pageB.goto('/messages');
    await settle(pageB);
    await expect(pageB.locator('body')).toContainText('رسالة اختبار من الإدارة');
    await expect(pageB.locator('body')).toContainText('رجال الفجر');

    // 5. B turns encouragement off -> syncs -> A's encouragement to B is rejected (409)
    await pageB.goto('/account');
    await settle(pageB);
    const optOutSync = pageB.waitForResponse(
      res => res.url().includes('/api/sync') && res.request().method() === 'POST' && res.status() === 200,
      { timeout: 15_000 },
    );
    await pageB.getByRole('radiogroup', { name: 'استقبال رسائل التشجيع' }).getByRole('radio', { name: 'موقوف' }).click();
    await optOutSync;
    await settle(pageB);

    // Clear A's 5-min client leaderboard cache so A fetches the live 2-member board
    await page.evaluate(async () => {
      const req = indexedDB.open('regal-elfajr');
      await new Promise<void>((resolve, reject) => {
        req.onerror = () => reject(req.error);
        req.onsuccess = () => {
          const db = req.result;
          const tx = db.transaction('settings', 'readwrite');
          tx.objectStore('settings').delete('leaderboardCache');
          tx.oncomplete = () => { db.close(); resolve(); };
          tx.onerror = () => { db.close(); reject(tx.error); };
        };
      });
    });

    await page.goto('/groups');
    await settle(page);
    const rowB = page.locator('app-group-top .row', { hasText: nameB });
    await expect(rowB).toBeVisible({ timeout: 10_000 });
    await rowB.getByRole('button', { name: 'تشجيع' }).click();
    const rejectedResp = page.waitForResponse(
      res => res.url().includes('/encourage') && res.request().method() === 'POST',
      { timeout: 10_000 },
    );
    await page.locator('.picker-item', { hasText: 'ربنا يثبّتك' }).click();
    expect((await rejectedResp).status()).toBe(409);
    // Allow browser to emit the console line for the intentional 409 Conflict before clearing only that entry.
    await page.waitForTimeout(150);
    consoleWatch.errors = consoleWatch.errors.filter(e => !(e.includes('409 (Conflict)') && e.includes('/encourage')));
  } finally {
    await ctxB.close();
  }
});
