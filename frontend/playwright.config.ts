import { defineConfig, devices } from "@playwright/test";

/**
 * Browser journeys against a running system (docker compose up, or the API and web
 * app started locally). Point E2E_BASE_URL elsewhere to test another copy.
 * Run: npx playwright test   (see docs/technical/07-testing-and-ci.md)
 */
export default defineConfig({
  testDir: "./e2e",
  timeout: 60_000,
  expect: { timeout: 10_000 },
  fullyParallel: false,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? [["list"], ["html", { open: "never" }]] : "list",
  use: {
    baseURL: process.env.E2E_BASE_URL ?? "http://localhost:3000",
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
  },
  projects: [
    { name: "desktop", use: { ...devices["Desktop Chrome"] } },
    // Most patients will use a phone; every journey also runs at phone size.
    { name: "phone", use: { ...devices["Pixel 7"] } },
  ],
});
