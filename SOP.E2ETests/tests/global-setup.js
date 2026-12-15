const { chromium } = require('@playwright/test');
const {
  administratorPassword,
  administratorUser,
  collaboratorPassword,
  collaboratorUser,
} = require('./test-data');

module.exports = async (config) => {
  const baseURL = config.projects[0].use.baseURL;
  const browser = await chromium.launch();

  try {
    const page = await browser.newPage({ baseURL });
    await page.goto('/Account/Login');
    await page.getByLabel('Username atau email').fill(administratorUser);
    await page
      .locator('#Input_Password')
      .fill(administratorPassword);
    await page.getByRole('button', { name: 'Masuk ke ERP' }).click();

    if (new URL(page.url()).pathname === '/Setup') {
      await page.locator('input[type="radio"][value="Production"]').check();
      await page.getByRole('button', { name: 'Selesaikan setup' }).click();
    }

    await page.waitForURL(/\/$/);

    if (!process.env.E2E_BASE_URL && process.env.E2E_SKIP_COMPANY_FIXTURES !== '1') {
      await provisionAlternativeCurrency(page);
      await provisionCollaborator(page);
    }
  } finally {
    await browser.close();
  }
};

async function provisionAlternativeCurrency(page) {
  await page.goto('/MasterData/CreateCurrency');
  await page.getByLabel(/Currency Code/).fill('TST');
  await page.getByLabel(/^Nama/).fill('Test Currency');
  await page.locator('#Input_Symbol').fill('T$');
  await page.locator('#Input_RoundingIncrement').fill('1');
  await page.getByLabel('ISO Currency', { exact: true }).uncheck();
  // jquery-validation's floating-point `step` check rejects valid values when
  // the HTML step is 1e-9. The server still validates this submitted value.
  await page
    .locator('#Input_RoundingIncrement')
    .evaluate((input) => input.removeAttribute('step'));
  await page.getByRole('button', { name: 'Tambah Currency' }).click();
  await page.waitForURL(/\/MasterData\/Overview\/[0-9a-f-]+\?type=currency/i);
}

async function provisionCollaborator(page) {
  await page.goto('/Users/Create');
  await page.getByLabel(/Nama lengkap/).fill('E2E Collaborator');
  await page.getByLabel(/Username/).fill(collaboratorUser);
  await page.getByLabel(/^Email/).fill('e2e.collaborator@example.test');
  await page.locator('input[type="radio"][value="Password"]').check();
  await page.locator('#Input_InitialPassword').fill(collaboratorPassword);

  const guestRole = page.locator('.role-choice').filter({ hasText: 'Guest' });
  const administratorRole = page
    .locator('.role-choice')
    .filter({ hasText: 'Administrator' });
  await guestRole.getByRole('checkbox').uncheck();
  await administratorRole.getByRole('checkbox').check();
  await page
    .getByLabel('Primary role')
    .selectOption({ label: 'Administrator (RL0001)' });
  await page.getByRole('button', { name: 'Buat user' }).click();
  await page.waitForURL(/\/Users(?:\?.*)?$/);
}
