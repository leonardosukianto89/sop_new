const { test, expect } = require('@playwright/test');
const fs = require('node:fs');

test('Default demo opens five flows, calculates dated tax, prints and downloads financial exports', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'demo-release', 'Requires playwright.demo.config.js and its isolated InMemory server.');
  const browserErrors = [];
  page.on('pageerror', error => browserErrors.push(error.message));

  await test.step('Normal login and existing default demo dataset', async () => {
    await page.goto('/Account/Login');
    await page.locator('#Input_Login').fill('yuckzzzz89@gmail.com');
    await page.locator('#Input_Password').fill('Admin1234!');
    await page.getByRole('button', { name: 'Masuk ke ERP' }).click();
    await page.waitForURL(/\/Setup/);
    await page.locator('input[type=radio][value=Demo]').check();
    await page.getByRole('button', { name: 'Selesaikan setup' }).click({ timeout: 300_000 });
    await page.waitForURL(/\/$/, { timeout: 300_000 });
    await expect(page.locator('.demo-scenario')).toHaveCount(5);
    await page.screenshot({ path: testInfo.outputPath('dashboard.png'), fullPage: true });
  });

  await test.step('Stored sales example opens an A4 print without application controls', async () => {
    const link = await page.locator('#flow-sales .demo-examples a').first().getAttribute('href');
    const id = link.match(/[0-9a-f]{8}-[0-9a-f-]{27,}/i)[0];
    await page.goto(`/Print/Document/sales-order/${id}`);
    await expect(page.locator('.document-number')).not.toHaveText('');
    await expect(page.locator('table tbody tr').first()).toBeVisible();
    await page.emulateMedia({ media: 'print' });
    await expect(page.locator('.print-toolbar')).toBeHidden();
    await page.pdf({ path: testInfo.outputPath('sales-order.pdf'), format: 'A4' });
    await page.emulateMedia({ media: 'screen' });
  });

  await test.step('English interface and dated DPP calculation', async () => {
    await page.goto('/TaxCodes/Calculator');
    await page.locator('form.language-switch button[value=en]').click();
    await expect(page.getByRole('heading', { name: 'Tax Calculator', exact: true })).toBeVisible();
    const code = await page.locator('#Input_TaxCodeIds option').filter({ hasText: 'DEMO-PPN-NL' }).getAttribute('value');
    await page.locator('#Input_TaxCodeIds').selectOption(code);
    await page.locator('#Input_Date').fill('2026-10-29');
    await page.locator('#Input_Amount').fill('1000000');
    await page.getByRole('button', { name: 'Calculate', exact: true }).click();
    await expect(page.locator('dl')).toContainText('1,110,000.00');
    await page.screenshot({ path: testInfo.outputPath('tax-calculator.png'), fullPage: true });
  });

  await test.step('Existing payment follows approval, posting and a dated reversal with print history', async () => {
    const login = async (account, password) => {
      const token = await page.locator('input[name="__RequestVerificationToken"]').first().inputValue();
      const logout = await page.request.post('/Account/Logout', { form: { __RequestVerificationToken: token } });
      expect(logout.ok()).toBeTruthy();
      await page.goto('/Account/Login');
      await page.locator('#Input_Login').fill(account);
      await page.locator('#Input_Password').fill(password);
      await page.locator('form:has(#Input_Login) button[type=submit]').click();
      await page.waitForURL(url => !url.pathname.includes('/Account/Login'));
    };
    await page.goto('/Payments/Index?type=payment');
    await page.getByRole('link', { name: 'PAY00001', exact: true }).click();
    const paymentUrl = page.url();
    await page.getByRole('button', { name: 'Submit', exact: true }).click();
    await expect(page.locator('.document-workflow')).toContainText('Running');
    const hint = await page.locator('.document-workflow p').nth(1).innerText();
    const approver = hint.substring(hint.indexOf(':') + 1).trim().split(',')[0];
    const inboxUrl = await page.locator('.document-workflow a').getAttribute('href');
    const instanceId = new URL(inboxUrl, page.url()).searchParams.get('instanceId');
    expect(approver).toBeTruthy();
    await login(approver, 'Demo1234!');
    await page.goto(inboxUrl);
    const approval = page.locator('.approval-action-form').filter({ has: page.locator(`input[name=instanceId][value="${instanceId}"]`) });
    await approval.locator('button[name=action][value=Approved]').click();
    await login('yuckzzzz89@gmail.com', 'Admin1234!');
    await page.goto(paymentUrl);
    await expect(page.locator('.status-pill').first()).toContainText('Approved');
    await page.getByRole('button', { name: 'Post payment', exact: true }).click();
    await expect(page.locator('.status-pill').first()).toContainText('Posted');
    await page.locator('[data-payment-reversal] summary').click();
    await page.locator('#ReversalDate').fill('2026-10-29');
    await page.locator('#ReversalReason').fill('Demo: duplicate bank reference');
    await page.getByRole('button', { name: 'Reverse payment', exact: true }).click();
    await expect(page.locator('.status-pill').first()).toContainText('Reversed');
    await expect(page.locator('[data-payment-correction]')).toContainText('Demo: duplicate bank reference');
    await expect(page.locator('[data-payment-reversal]')).toHaveCount(0);
    await page.screenshot({ path: testInfo.outputPath('payment-reversal.png'), fullPage: true });
    const journal = await page.getByRole('link', { name: 'View reversal journal', exact: true }).getAttribute('href');
    await page.goto(journal);
    await expect(page.locator('.status-pill').first()).toContainText('Posted');
    const id = new URL(paymentUrl).pathname.match(/[0-9a-f]{8}-[0-9a-f-]{27,}/i)[0];
    await page.goto(`/Print/Document/payment/${id}`);
    await expect(page.locator('body')).toContainText('Demo: duplicate bank reference');
    await expect(page.locator('body')).toContainText('Reversed');
    await page.pdf({ path: testInfo.outputPath('payment-reversed.pdf'), format: 'A4' });
  });

  for (const format of ['CSV', 'XLSX', 'PDF']) {
    await test.step(`Queued ${format} export produces a downloadable file`, async () => {
      await page.goto('/Reports/Financial?Report=trial-balance&From=2026-01-01&To=2026-12-31');
      await expect(page.getByRole('heading', { name: 'Financial Statements', exact: true })).toBeVisible();
      await expect(page.locator('.validation-summary')).toHaveText('');
      await page.locator(`button[name=format][value=${format}]`).click();
      await page.waitForURL(/\/Reports\/Overview/);
      const executionUrl = page.url();
      const downloadLink = page.locator('a[href*="/Reports/Download"]').first();
      await expect(async () => {
        await page.goto(executionUrl);
        expect(await page.locator('main').innerText()).not.toMatch(/— Failed/);
        await expect(downloadLink).toBeVisible({ timeout: 1_000 });
      }).toPass({ timeout: 90_000, intervals: [1_000, 2_000] });
      const pending = page.waitForEvent('download');
      await downloadLink.click();
      const download = await pending;
      const output = testInfo.outputPath(`trial-balance.${format.toLowerCase()}`);
      await download.saveAs(output);
      const bytes = fs.readFileSync(output);
      expect(bytes.length).toBeGreaterThan(50);
      if (format === 'XLSX') expect(bytes.subarray(0, 2).toString()).toBe('PK');
      if (format === 'PDF') expect(bytes.subarray(0, 4).toString()).toBe('%PDF');
      if (format === 'CSV') expect(bytes.toString('utf8')).toContain('Closing Debit');
    });
  }
  expect(browserErrors).toEqual([]);
});
