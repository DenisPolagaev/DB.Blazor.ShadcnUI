import { defineConfig, devices } from "@playwright/test";

const port = Number(process.env.E2E_PORT ?? 5273);
const baseURL = process.env.E2E_BASE_URL ?? `http://127.0.0.1:${port}`;

export default defineConfig({
  testDir: "./tests/e2e",
  outputDir: "./tests/e2e/.results",
  fullyParallel: false,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  workers: 1,
  timeout: 45_000,
  expect: { timeout: 10_000 },
  reporter: process.env.CI ? [["list"], ["html", { open: "never" }]] : [["list"]],
  use: {
    baseURL,
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
    video: "off",
  },
  projects: [
    {
      name: "chromium",
      // The demo is a Blazor Web App (Server + WASM); any Chromium channel works. Edge is
      // preinstalled on the Windows CI/dev image, so no browser download is required.
      use: {
        ...devices["Desktop Chrome"],
        channel: process.env.E2E_CHANNEL ?? "msedge",
        viewport: { width: 1440, height: 960 },
      },
    },
  ],
  webServer: {
    command: `dotnet run --project samples/DB.Blazor.ShadcnUI.Demo/DB.Blazor.ShadcnUI.Demo.csproj --urls ${baseURL}`,
    url: `${baseURL}/docs/components/button`,
    reuseExistingServer: !process.env.CI,
    timeout: 180_000,
    stdout: "pipe",
    stderr: "pipe",
  },
});
