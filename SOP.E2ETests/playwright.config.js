const { defineConfig, devices } = require('@playwright/test');

const localBaseUrl = 'http://127.0.0.1:5180';
const baseURL = process.env.E2E_BASE_URL || localBaseUrl;
const startsLocalServer = !process.env.E2E_BASE_URL;

module.exports = defineConfig({
  testDir: './tests',
  globalSetup: require.resolve('./tests/global-setup'),
  fullyParallel: false,
  workers: 1,
  timeout: 45_000,
  expect: {
    timeout: 10_000,
  },
  forbidOnly: Boolean(process.env.CI),
  retries: process.env.CI ? 1 : 0,
  reporter: [
    ['list'],
    ['html', { outputFolder: 'playwright-report', open: 'never' }],
  ],
  use: {
    baseURL,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    video: 'retain-on-failure',
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'] },
    },
  ],
  webServer: startsLocalServer
    ? {
        command:
          'dotnet run --project ../SOP/SOP.csproj --configuration E2E --no-launch-profile --urls=http://127.0.0.1:5180',
        url: `${localBaseUrl}/health/live`,
        reuseExistingServer: false,
        timeout: 300_000,
        env: {
          ...process.env,
          ASPNETCORE_ENVIRONMENT: 'Development',
          DOTNET_ENVIRONMENT: 'Development',
          Database__Provider: 'InMemory',
          Database__InMemoryName: `SOP-E2E-${process.pid}`,
          DemoData__Enabled: process.env.E2E_DEMO_DATA === '1' ? 'true' : 'false',
          BootstrapAdmin__Password:
            process.env.E2E_PASSWORD || 'Admin1234!',
          SettingSecrets__MasterKeyBase64:
            require('node:crypto').randomBytes(32).toString('base64'),
          SettingSecrets__KeyReference: 'e2e:v1',
          Attachment__Storage__EncryptionKeyBase64:
            require('node:crypto').randomBytes(32).toString('base64'),
          Attachment__Storage__EncryptionKeyReference: 'e2e:v1',
        },
      }
    : undefined,
});
