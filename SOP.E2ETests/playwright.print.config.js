const config = require('./playwright.config');

module.exports = {
  ...config,
  testMatch: '**/print.spec.js',
  globalSetup: require.resolve('./tests/print-setup'),
};
