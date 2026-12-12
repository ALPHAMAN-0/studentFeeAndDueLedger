import { defineConfig, devices } from '@playwright/test';

// End-to-end tests drive the real UI against the real API, PostgreSQL and Redis.
// Start the app first (docker compose up --build from the repository root), then: npm run e2e
export default defineConfig({
  testDir: './e2e',
  testMatch: '**/*.e2e.ts', // not *.test.ts, so Vitest leaves these alone
  timeout: 60_000,
  reporter: 'list',
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:3000',
    timezoneId: 'America/New_York', // the UI must show Bangladesh time whatever the computer's zone
    trace: 'retain-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
});
