import { defineConfig, devices } from '@playwright/test';
import { randomBytes } from 'node:crypto';

/**
 * E2E: the real production build (wwwroot), served by the real API in environment "E2E" on a throwaway
 * LocalDB database that the API drops and migrates at startup (Data/E2EDatabase.cs, name must end with _E2E).
 * `npm run e2e` builds first; `npx playwright test` alone reuses the last build.
 *
 * The super admin's password is random per run. The runner sets it once in process.env; workers inherit it.
 */
const port = 5180;
export const baseURL = `http://localhost:${port}`;

process.env['E2E_ADMIN_EMAIL'] ??= 'e2e-admin@regal-elfajr.test';
process.env['E2E_ADMIN_PASSWORD'] ??= `e2e-${randomBytes(12).toString('hex')}`;

const rateLimits = ['global', 'push', 'push-test', 'login', 'register', 'recover', 'auth-general', 'sync', 'groups', 'groups-create', 'leaderboard', 'admin', 'admin-messages'];

export default defineConfig({
  testDir: './e2e',
  testMatch: '**/*.e2e.ts',
  outputDir: './e2e/.results',
  fullyParallel: true,
  forbidOnly: !!process.env['CI'],
  retries: 0,
  reporter: [['list'], ['html', { outputFolder: './e2e/.report', open: 'never' }]],
  timeout: 30_000,
  expect: { timeout: 7_000 },
  use: {
    baseURL,
    locale: 'ar-EG',
    timezoneId: 'Africa/Cairo',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'mobile', use: { ...devices['Desktop Chrome'], viewport: { width: 360, height: 740 }, isMobile: true, hasTouch: true, deviceScaleFactor: 2 } },
    { name: 'desktop', use: { ...devices['Desktop Chrome'], viewport: { width: 1280, height: 800 } } },
  ],
  webServer: {
    command: 'dotnet run --project ../RegalElfajr.Api --no-launch-profile',
    url: `${baseURL}/api/health`,
    timeout: 240_000,
    reuseExistingServer: false,
    stdout: 'ignore',
    stderr: 'pipe',
    env: {
      ASPNETCORE_ENVIRONMENT: 'E2E',
      ASPNETCORE_URLS: baseURL,
      ConnectionStrings__Default:
        'Server=(localdb)\\MSSQLLocalDB;Database=RegalElfajr_E2E;Trusted_Connection=True;TrustServerCertificate=True',
      SuperAdmin__Email: process.env['E2E_ADMIN_EMAIL'],
      SuperAdmin__Password: process.env['E2E_ADMIN_PASSWORD'],
      SuperAdmin__DisplayName: 'محمد',
      ...Object.fromEntries(rateLimits.map(p => [`Security__RateLimits__${p}__PermitLimit`, '100000'])),
    },
  },
});
