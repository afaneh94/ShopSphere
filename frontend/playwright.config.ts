import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end smoke test of the main purchase journey against the real API and database.
 * The API must already be running (see README, "End-to-end test"); the Angular dev server is started
 * here unless one is already listening on 4202.
 */
export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  forbidOnly: !!process.env['CI'],
  retries: process.env['CI'] ? 1 : 0,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: process.env['E2E_BASE_URL'] ?? 'http://localhost:4202',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure'
  },
  projects: [
    // Uses the locally installed Chrome, so no browser download is needed (`npx playwright install` for Chromium otherwise).
    { name: 'chrome', use: { ...devices['Desktop Chrome'], channel: 'chrome' } }
  ],
  webServer: {
    command: 'npm start',
    url: 'http://localhost:4202',
    reuseExistingServer: true,
    timeout: 180_000
  }
});
