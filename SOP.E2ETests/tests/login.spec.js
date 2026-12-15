const { test, expect } = require('@playwright/test');
const fs = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');

const registeredUser =
  process.env.E2E_USER || 'yuckzzzz89@gmail.com';
const correctPassword = process.env.E2E_PASSWORD || 'Admin1234!';
const invalidCredentialsMessage =
  'Username/email atau password tidak valid.';

async function submitLogin(page, { password = correctPassword, rememberMe = false } = {}) {
  await page.goto('/Account/Login');
  await page.getByLabel('Username atau email').fill(registeredUser);
  await page.locator('#Input_Password').fill(password);

  if (rememberMe) {
    await page.getByLabel('Ingat saya di perangkat ini').check();
  }

  await page.getByRole('button', { name: 'Masuk ke ERP' }).click();
}

async function expectDashboard(page) {
  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByRole('heading', { name: /Selamat datang,/ })).toBeVisible();
}

test.describe('Autentikasi login', () => {
  test('UAT #4: logout administrator mengakhiri sesi', async ({ page }) => {
    await submitLogin(page);
    await expectDashboard(page);
    await page.locator('.user-menu summary').click();
    await page.getByRole('button', { name: 'Keluar', exact: true }).click();
    await expect(page).toHaveURL(/\/Account\/Login(?:\?.*)?$/);
    await page.goto('/');
    await expect(page).toHaveURL(/\/Account\/Login(?:\?.*)?$/);
  });

  test('user terdaftar dengan password benar berhasil masuk ke dashboard', async ({ page }) => {
    await submitLogin(page);

    await expectDashboard(page);
  });

  test('user terdaftar dengan password salah mendapat pop up notifikasi', async ({ page }) => {
    await submitLogin(page, { password: 'Password-yang-salah-123!' });

    await expect(page).toHaveURL(/\/Account\/Login(?:\?.*)?$/);
    await expect(page.getByRole('alert')).toContainText(invalidCredentialsMessage);
  });

  test('user tidak terdaftar mendapat pop up notifikasi', async ({ page }) => {
    await page.goto('/Account/Login');
    await page
      .getByLabel('Username atau email')
      .fill(`tidak.terdaftar.${Date.now()}@example.test`);
    await page.getByLabel('Password', { exact: true }).fill(correctPassword);
    await page.getByRole('button', { name: 'Masuk ke ERP' }).click();

    await expect(page).toHaveURL(/\/Account\/Login(?:\?.*)?$/);
    await expect(page.getByRole('alert')).toContainText(invalidCredentialsMessage);
  });

  test('Ingat saya mempertahankan login setelah browser ditutup dan dibuka kembali', async ({
    playwright,
    baseURL,
  }) => {
    const profileDirectory = await fs.mkdtemp(
      path.join(os.tmpdir(), 'sop-e2e-remember-me-'),
    );
    let context;

    try {
      context = await playwright.chromium.launchPersistentContext(
        profileDirectory,
        { headless: true, baseURL },
      );
      let page = context.pages()[0] || (await context.newPage());

      await submitLogin(page, { rememberMe: true });
      await expectDashboard(page);

      const authCookie = (await context.cookies()).find(
        (cookie) => cookie.name === 'SOP.ERP.Auth',
      );
      expect(authCookie, 'cookie autentikasi harus dibuat').toBeTruthy();
      expect(
        authCookie.expires,
        'cookie Ingat saya harus persisten, bukan session cookie',
      ).toBeGreaterThan(Date.now() / 1000);

      await context.close();
      context = undefined;

      context = await playwright.chromium.launchPersistentContext(
        profileDirectory,
        { headless: true, baseURL },
      );
      page = context.pages()[0] || (await context.newPage());
      await page.goto('/Account/Login');

      await expectDashboard(page);
    } finally {
      await context?.close();
      await fs.rm(profileDirectory, { recursive: true, force: true });
    }
  });

  test('user yang sudah login dan membuka form login langsung ke dashboard', async ({ page }) => {
    await submitLogin(page);
    await expectDashboard(page);

    await page.goto('/Account/Login');

    await expectDashboard(page);
  });

  test('user yang belum login dan membuka dashboard dialihkan ke login', async ({ page }) => {
    await page.goto('/');

    await expect(page).toHaveURL(/\/Account\/Login\?ReturnUrl=%2F$/i);
    await expect(
      page.getByRole('heading', { name: 'Selamat datang kembali' }),
    ).toBeVisible();
  });
});
