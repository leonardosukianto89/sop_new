const { test, expect } = require('@playwright/test');
const { administratorUser, administratorPassword } = require('./test-data');

test('Print membuka preview A4, menyembunyikan kontrol saat cetak, dan meng-encode catatan', async ({ page }, testInfo) => {
  await page.goto('/Account/Login');
  await page.getByLabel('Username atau email').fill(administratorUser);
  await page.getByLabel('Password', { exact: true }).fill(administratorPassword);
  await page.getByRole('button', { name: 'Masuk ke ERP' }).click();
  await expect(page).toHaveURL(/\/$/);

  // Fixture dibuat hanya di server InMemory yang disediakan harness E2E.
  test.skip(Boolean(process.env.E2E_BASE_URL), 'Fixture print hanya untuk server E2E terisolasi.');
  await page.goto('/MasterData/Index?type=company');
  const companyHref = await page.locator('a[href*="/MasterData/Overview/"][href*="type=company"]').first().getAttribute('href');
  const companyId = new URL(companyHref, page.url()).pathname.split('/').at(-1);
  await page.goto(`/MasterData/CreateBranch?parentId=${companyId}`);
  await page.locator('#Input_Name').fill('Print QA Branch');
  await page.locator('#Input_Address').fill('Jl. Gudang 10, Jakarta');
  await page.getByRole('button', { name: 'Tambah Branch', exact: true }).click();
  await expect(page).toHaveURL(/\/MasterData\/Overview\/[0-9a-f-]+/);
  await page.goto('/MasterData/Index?type=branch');
  const branchHref = await page.locator('a[href*="/MasterData/Overview/"][href*="type=branch"]').first().getAttribute('href');
  const branchId = new URL(branchHref, page.url()).pathname.split('/').at(-1);

  await page.goto('/MasterData/CreateDepartment');
  await page.locator('#Input_Name').fill('Print QA Department');
  await page.locator('#Input_CompanyId').selectOption({ index: 1 });
  await page.locator('#Input_BranchId').selectOption(branchId);
  await page.getByRole('button', { name: 'Tambah Department', exact: true }).click();
  await expect(page).toHaveURL(/\/MasterData(?:\/Index)?\?type=department/);
  const departmentHref = await page.locator('a[href*="/MasterData/Overview/"][href*="type=department"]').first().getAttribute('href');
  const departmentId = new URL(departmentHref, page.url()).pathname.split('/').at(-1);

  await page.goto('/Purchasing/CreateRequest');
  await page.locator('#Input_BranchId').selectOption(branchId);
  await page.locator('#Input_DepartmentId').selectOption(departmentId);
  await page.locator('#Input_Note').fill('Kebutuhan operasional gudang.\n<script>window.injected = true</script>');
  await page.getByRole('button', { name: 'Buat PR', exact: true }).click();
  await expect(page).toHaveURL(/\/Purchasing\/Overview\/[0-9a-f-]+\?type=request/);
  const popupPromise = page.waitForEvent('popup');
  await page.getByRole('link', { name: 'Print (buka preview cetak)' }).click();
  const preview = await popupPromise;
  await preview.waitForLoadState();
  await expect(preview).toHaveURL(/\/Print\/Document\/purchase-request\/[0-9a-f-]+/);
  await expect(preview.locator('.company h1')).toHaveText('PT Perusahaan Contoh Indonesia');
  await expect(preview.locator('.status-notice')).toContainText('DRAFT');
  await expect(preview.locator('.document-notes')).toContainText('<script>window.injected = true</script>');
  expect(await preview.evaluate(() => window.injected)).toBeUndefined();
  expect(await preview.locator('.app-sidebar').count()).toBe(0);

  await preview.evaluate(() => { window.print = () => { window.printCalled = true; }; });
  await preview.getByRole('button', { name: 'Cetak / Simpan PDF' }).click();
  expect(await preview.evaluate(() => window.printCalled)).toBe(true);
  await preview.emulateMedia({ media: 'print' });
  await expect(preview.locator('.print-toolbar')).toBeHidden();
  await expect(preview.locator('.document-signatures')).toBeVisible();
  await preview.screenshot({ path: testInfo.outputPath('print-preview.png'), fullPage: true });
});
