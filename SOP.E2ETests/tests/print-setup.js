const { chromium } = require('@playwright/test');
const { administratorUser, administratorPassword } = require('./test-data');

module.exports = async (config) => {
  if (process.env.E2E_BASE_URL) return;
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage({ baseURL: config.projects[0].use.baseURL });
    await page.goto('/Account/Login');
    await page.getByLabel('Username atau email').fill(administratorUser);
    await page.getByLabel('Password', { exact: true }).fill(administratorPassword);
    await page.getByRole('button', { name: 'Masuk ke ERP' }).click();
    if (new URL(page.url()).pathname === '/Setup') {
      await page.locator('input[type="radio"][value="Production"]').check();
      await page.getByRole('button', { name: 'Selesaikan setup' }).click();
    }
    await page.waitForURL(/\/$/);
  } finally {
    await browser.close();
  }
};
