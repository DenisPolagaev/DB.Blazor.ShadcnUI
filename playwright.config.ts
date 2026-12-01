import { defineConfig, devices } from "@playwright/test";

const port = Number(process.env.E2E_PORT ?? 5273);
const baseURL = process.env.E2E_BASE_URL ?? `http://127.0.0.1:${port}`;

export default defineConfig({
  testDir: "./tests/e2e",
  outputDir: "./tests/e2e/.results",
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  // One retry absorbs the two known timing-sensitive specs (typeset theme toggle, short media
  // sample) without hiding a real regression: a broken test fails both attempts.
  retries: 1,
  // The demo is one Blazor Web App; every page gets its own circuit, so parallel browser contexts
  // scale linearly. Four workers cut the suite from ~20 min to ~5 min on the dev machine; override
  // with E2E_WORKERS when the machine is busy.
  workers: Number(process.env.E2E_WORKERS ?? 4),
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
