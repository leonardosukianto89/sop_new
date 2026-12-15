const { devices } = require('@playwright/test');
const config = require('./playwright.config');
const baseURL = 'http://127.0.0.1:5194';

module.exports = {
  ...config,
  globalSetup: undefined,
  testMatch: '**/demo-release.spec.js',
  timeout: 600_000,
  use: { ...config.use, baseURL },
  projects: [{ name: 'demo-release', use: { ...devices['Desktop Chrome'] } }],
  webServer: {
    ...config.webServer,
    command: 'dotnet run --project ../SOP/SOP.csproj --configuration Release --no-build --no-launch-profile --urls=http://127.0.0.1:5194',
    url: `${baseURL}/health/live`,
    reuseExistingServer: false,
    env: {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Development',
      Database__Provider: 'InMemory',
      Database__InMemoryName: `Demo-Acceptance-${process.pid}`,
      DemoData__Enabled: 'false',
      BootstrapAdmin__Password: 'Admin1234!',
      SettingSecrets__MasterKeyBase64: require('node:crypto').randomBytes(32).toString('base64'),
      SettingSecrets__KeyReference: 'demo-acceptance:v1',
      Attachment__Storage__EncryptionKeyBase64: require('node:crypto').randomBytes(32).toString('base64'),
      Attachment__Storage__EncryptionKeyReference: 'demo-acceptance:v1',
      Logging__LogLevel__Default: 'Warning',
    },
  },
};
