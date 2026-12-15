const { test, expect } = require('@playwright/test');
const http = require('node:http');
const { administratorUser, administratorPassword } = require('./test-data');

test.beforeEach(async ({ page }) => {
  await page.goto('/Account/Login');
  await page.getByLabel('Username atau email').fill(administratorUser);
  await page.locator('#Input_Password').fill(administratorPassword);
  await page.getByRole('button', { name: 'Masuk ke ERP' }).click();
  await expect(page).toHaveURL(/\/$/);
});

test('UAT #207: buat Opportunity dan buka kembali detail', async ({ page }) => {
  await page.goto('/MasterData/CreateBusinessPartner');
  await page.locator('[name="Input.Name"]').fill('QA Customer ' + Date.now());
  await page.locator('form.master-form button[type="submit"]').click();
  await expect(page).toHaveURL(/\/MasterData\/Overview/i);
  await page.goto('/Opportunities/Create');
  const form = page.locator('form.form-grid');
  const title = 'QA Opportunity ' + Date.now();
  await form.locator('#Input_Title').fill(title);
  for (const field of ['BusinessPartnerId', 'OwnerUserId', 'CurrencyId']) {
    const select = form.locator('#Input_' + field);
    const value = await select.locator('option').evaluateAll(options =>
      options.find(option => option.value && !option.disabled)?.value);
    expect(value).toBeTruthy();
    await select.selectOption(value);
  }
  await form.getByRole('button', { name: 'Simpan', exact: true }).click();
  await expect(page).toHaveURL(/\/Opportunities\/Overview/i);
  await page.reload();
  await expect(page.locator('main')).toContainText(title);
  await expect(page.locator('main')).toContainText(/audit/i);
});

test('UAT #323: komentar muncul kembali di timeline tugas', async ({ page }) => {
  await page.goto('/Tasks/Create');
  await page.locator('#Input_Title').fill('QA comment task ' + Date.now());
  const administrator = page.locator('label').filter({ hasText: 'Built-in Administrator' })
    .locator('input[name="Input.AssigneeUserIds"]');
  await administrator.check();
  await page.locator('main button[type="submit"]').click();
  await expect(page).toHaveURL(/\/Tasks\/Overview/i);
  await page.locator('[data-tab-target="comment"]').click();
  const body = 'QA timeline comment ' + Date.now();
  await page.locator('#Comment_Body').fill(body);
  await page.locator('.comment-form button[type="submit"]').click();
  await expect(page.locator('.comment-list article').filter({ hasText: body })).toHaveCount(1);
  await page.reload();
  await page.locator('[data-tab-target="comment"]').click();
  const comment = page.locator('.comment-list article').filter({ hasText: body });
  await expect(comment).toBeVisible();
  await expect(comment.locator('strong')).toHaveText('Built-in Administrator');
  await expect(comment.locator('small')).toContainText(/\d{1,2}[:.]\d{2}/);
});

test('UAT #326: baca, dismiss, dan baca semua memperbarui badge', async ({ page }) => {
  const titles = ['QA Notification A ' + Date.now(), 'QA Notification B ' + Date.now()];
  for (const title of titles) {
    await page.goto('/Tasks/Create');
    await page.locator('#Input_Title').fill(title);
    await page.locator('label').filter({ hasText: 'Built-in Administrator' })
      .locator('input[name="Input.AssigneeUserIds"]').check();
    await page.locator('main button[type="submit"]').click();
    await expect(page).toHaveURL(/\/Tasks\/Overview/i);
  }
  await page.goto('/Notifications/Index');
  const badge = page.locator('.notification-button');
  const unreadCount = async () => Number((await badge.getAttribute('aria-label')).match(/\d+/)[0]);
  const initial = await unreadCount();
  expect(initial).toBeGreaterThanOrEqual(2);
  const first = page.locator('.notification-item').filter({ hasText: titles[0] });
  const second = page.locator('.notification-item').filter({ hasText: titles[1] });
  await expect(first).toHaveClass(/\bunread\b/);
  await first.getByRole('button', { name: 'Tandai dibaca', exact: true }).click();
  await expect(first).not.toHaveClass(/\bunread\b/);
  expect(await unreadCount()).toBe(initial - 1);
  await first.locator('form[action*="Dismiss"] button').click();
  await expect(first).toHaveCount(0);
  await expect(second).toHaveClass(/\bunread\b/);
  await page.getByRole('button', { name: 'Tandai semua dibaca' }).click();
  await expect(second).not.toHaveClass(/\bunread\b/);
  expect(await unreadCount()).toBe(0);
});

test('UAT #324: unggah, unduh, dan hapus lampiran tugas', async ({ page, baseURL }) => {
  test.skip(baseURL !== 'http://127.0.0.1:5180' ||
    process.env.Attachment__MalwareScanner__Endpoint !== 'http://127.0.0.1:5181/scan',
    'Requires the isolated local attachment test environment.');
  const scanner = http.createServer((request, response) => {
    request.resume();
    request.on('end', () => {
      response.setHeader('Content-Type', 'application/json');
      response.end(JSON.stringify({ status: request.headers['x-file-name'] === 'qa-task.txt' ? 'CLEAN' : 'INFECTED' }));
    });
  });
  await new Promise((resolve, reject) => {
    scanner.once('error', reject);
    scanner.listen(5181, '127.0.0.1', resolve);
  });
  try {
    await page.goto('/Tasks/Create');
    await page.locator('#Input_Title').fill('QA attachment task ' + Date.now());
    await page.locator('label').filter({ hasText: 'Built-in Administrator' })
      .locator('input[name="Input.AssigneeUserIds"]').check();
    await page.locator('main button[type="submit"]').click();
    await expect(page).toHaveURL(/\/Tasks\/Overview/i);
    await page.locator('[data-tab-target="attachment"]').click();
    const payload = Buffer.from('SSP QA attachment');
    await page.locator('#Upload').setInputFiles({ name: 'qa-task.txt', mimeType: 'text/plain', buffer: payload });
    await page.locator('.attachment-upload button[type="submit"]').click();
    const link = page.getByRole('link', { name: 'qa-task.txt' });
    const url = await link.getAttribute('href');
    const downloaded = await page.request.get(url);
    expect(downloaded.ok()).toBeTruthy();
    expect(await downloaded.body()).toEqual(payload);
    page.once('dialog', dialog => dialog.accept());
    await link.locator('xpath=ancestor::tr').locator('form[action*="DeleteAttachment"] button').click();
    await expect(link).toHaveCount(0);
    expect((await page.request.get(url)).status()).toBe(404);
  } finally {
    await new Promise(resolve => scanner.close(resolve));
  }
});

for (const scenario of [
  { id: 103, path: '/TaxCodes/Create', error: /(?:name|nama).*(?:required|wajib)/i },
  { id: 111, path: '/Inventory/Create?type=adjustment-reason', error: /nama reason wajib/i },
  { id: 115, path: '/Inventory/Create?type=reorder', error: /maximum tidak boleh lebih kecil dari minimum/i },
  { id: 263, path: '/Inventory/Create?type=transfer', error: /source dan destination harus berbeda/i },
]) {
  test(`UAT #${scenario.id}: pesan validasi server ditampilkan`, async ({ page }) => {
    await page.goto(scenario.path);
    const form = page.locator('form.master-form');
    await expect(form).toBeVisible();
    await form.evaluate((element, id) => {
      const setField = (name, value) => {
        const field = element.elements.namedItem(name);
        if (!field) throw new Error(`Field form tidak ditemukan: ${name}`);
        field.value = value;
      };
      if (id === 263) {
        const source = element.elements.namedItem('Input.WarehouseId');
        const warehouse = [...source.options].find(option => option.value && !option.disabled);
        if (!warehouse) throw new Error('Tidak ada gudang uji.');
        setField('Input.WarehouseId', warehouse.value);
        setField('Input.DestinationWarehouseId', warehouse.value);
      } else if (id === 115) {
        setField('Input.MinimumQuantity', '3');
        setField('Input.MaximumQuantity', '2');
      } else {
        setField('Input.Name', '');
      }
      HTMLFormElement.prototype.submit.call(element);
    }, scenario.id);
    await expect(page.locator('.validation-summary-errors')).toContainText(scenario.error);
  });
}
