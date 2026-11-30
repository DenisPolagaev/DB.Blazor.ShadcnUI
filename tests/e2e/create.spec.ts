import { expect, type Page } from "@playwright/test";
import { test } from "@playwright/test";
import { waitForBlazor, watchErrors } from "./helpers";

/**
 * The design-system builder (`/create`): the customizer commits presets into the URL, the iframe
 * re-renders every visual choice, and the actions copy/share the same preset the page displays.
 */

async function openCreate(page: Page, path = "/create"): Promise<void> {
  // The welcome dialog is a first-visit localStorage gate; skip it for the interaction tests.
  await page.addInitScript(() => {
    try {
      localStorage.setItem("dp-create-welcome", "1");
    } catch {
      // storage disabled
    }
  });

  const response = await page.goto(path, { waitUntil: "domcontentloaded" });
  expect(response?.status(), `create page ${path}`).toBeLessThan(400);
  await expect(page.locator(".create-customizer")).toBeVisible({ timeout: 30_000 });
  await waitForBlazor(page);
}

/** Opens a customizer picker, retrying until Blazor has attached its handlers. */
async function openPicker(page: Page, field: string): Promise<void> {
  const trigger = page.locator(`[data-field='${field}']`);
  await expect(trigger).toBeVisible();

  for (let attempt = 0; attempt < 40; attempt++) {
    if (await page.locator("[data-slot='dropdown-menu-radio-item']").first().isVisible().catch(() => false)) {
      return;
    }

    await trigger.click({ force: true }).catch(() => undefined);
    await page.waitForTimeout(250);
  }

  throw new Error(`picker "${field}" did not open`);
}

async function choose(page: Page, field: string, label: string): Promise<void> {
  await openPicker(page, field);
  await page.getByRole("menuitemradio", { name: label, exact: true }).click();
  // The menu closes and the commit lands in the URL.
  await expect(page.locator("[data-slot='dropdown-menu-content']")).toHaveCount(0, { timeout: 10_000 });
}

function previewFrame(page: Page) {
  return page.frameLocator(".create-preview-frame");
}

/**
 * The preview iframe is kept alive: a committed change is posted into the running document instead
 * of reloading it. A composition switch (or navigating away) can still abort an in-flight
 * WebAssembly download, so those `_framework` requests stay the only tolerated noise.
 */
function expectNoErrors(errors: string[]): void {
  const iframeReloadNoise =
    /mono_download_assets|(_framework\/[^\s]*\.(wasm|pdb|dll)[^\n]*Failed to fetch)|(Fetch API cannot load[^\n]*_framework\/)/i;
  expect(errors.filter((message) => !iframeReloadNoise.test(message))).toEqual([]);
}

async function presetCode(page: Page): Promise<string> {
  return (await page.locator("[data-slot='create-preset-code']").first().textContent())?.trim() ?? "";
}

test.describe("create page", () => {
  test("renders the preview, every picker and the default preset", async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);

    await openCreate(page);

    await expect(page.locator(".create-preview-frame")).toBeVisible();
    await expect(page.locator("[data-field='style']")).toContainText("Nova");
    await expect(page.locator("[data-field='baseColor']")).toContainText("Neutral");
    await expect(page.locator("[data-field='theme']")).toContainText("Neutral");
    await expect(page.locator("[data-field='chartColor']")).toContainText("Neutral");
    await expect(page.locator("[data-field='fontHeading']")).toContainText("Inter");
    await expect(page.locator("[data-field='font']")).toContainText("Inter");
    await expect(page.locator("[data-field='iconLibrary']")).toContainText("Lucide");
    await expect(page.locator("[data-field='radius']")).toContainText("Default");
    await expect(page.locator("[data-field='menuColor']")).toContainText("Default");
    await expect(page.locator("[data-field='menuAccent']")).toContainText("Subtle");

    expect(await presetCode(page)).toBe("--preset b0");
    await expect(previewFrame(page).locator("[data-slot='create-preview-root']")).toHaveClass(/style-nova/);

    expectNoErrors(errors);
  });

  test("changing the style updates the iframe wrapper class", async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await openCreate(page);

    await choose(page, "style", "Luma");

    await expect(page.locator("[data-field='style']")).toContainText("Luma");
    expect(page.url()).toContain("preset=");
    await expect(previewFrame(page).locator("[data-slot='create-preview-root']")).toHaveClass(/style-luma/, {
      timeout: 30_000,
    });

    expectNoErrors(errors);
  });

  test("a picker change updates the live preview without reloading it", async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await openCreate(page);

    const root = previewFrame(page).locator("[data-slot='create-preview-root']");
    await expect(root).toHaveClass(/style-nova/);
    const origin = await root.evaluate(() => performance.timeOrigin);

    await choose(page, "style", "Luma");
    await expect(root).toHaveClass(/style-luma/, { timeout: 30_000 });

    // A reload would replace the document (and its time origin).
    expect(await root.evaluate(() => performance.timeOrigin)).toBe(origin);
    expectNoErrors(errors);
  });

  test("the icon library changes the rendered select chevron", async ({ page }) => {
    test.setTimeout(180_000);
    const errors = watchErrors(page);
    await openCreate(page);

    const chevron = previewFrame(page).locator("[data-slot='select-trigger'] svg").first();
    await expect(chevron).toHaveAttribute("viewBox", "0 0 24 24", { timeout: 30_000 });

    await choose(page, "iconLibrary", "Phosphor");

    await expect(previewFrame(page).locator("[data-slot='select-trigger'] svg").first()).toHaveAttribute(
      "viewBox",
      "0 0 256 256",
      { timeout: 30_000 },
    );

    expectNoErrors(errors);
  });

  test("the radius choice changes --radius inside the iframe", async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await openCreate(page);

    await choose(page, "radius", "Large");

    // The live document re-renders its tokens; poll until it reports the new value.
    await expect
      .poll(
        async () =>
          await previewFrame(page)
            .locator("[data-slot='create-preview-root']")
            .evaluate((element) => getComputedStyle(element).getPropertyValue("--radius").trim()),
        { timeout: 30_000 },
      )
      .toBe("0.875rem");

    expectNoErrors(errors);
  });

  test("copy preset puts the code on the clipboard", async ({ page, browserName }) => {
    test.skip(browserName !== "chromium", "the clipboard read API is Chromium-only in Playwright");
    test.setTimeout(120_000);
    await page.context().grantPermissions(["clipboard-read", "clipboard-write"]);
    await openCreate(page);

    await page.locator(".create-code-action").click();

    await expect
      .poll(async () => page.evaluate(() => navigator.clipboard.readText()))
      .toContain("--preset b");
  });

  test("get code shows the CSS, the Razor usage and the three templates", async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await openCreate(page);

    await page.getByRole("button", { name: "Get Code" }).click();

    const dialog = page.locator("[data-slot='dialog-content']").filter({ hasText: "Get Code" });
    await expect(dialog).toBeVisible();
    await expect(dialog).toContainText("CSS tokens");
    await expect(dialog).toContainText("Blazor usage");
    await expect(dialog.locator("#create-css-code")).toContainText("--radius:");
    await expect(dialog.locator("#create-usage-code")).toContainText("IconLibraryProvider");
    await expect(dialog.locator("#create-template-code")).toContainText("Components/App.razor");

    await dialog.getByRole("button", { name: "Blazor WebAssembly" }).click();
    await expect(dialog.locator("#create-template-code")).toContainText("blazor.webassembly.js");
    await expect(dialog).toContainText("wwwroot/index.html");

    await dialog.getByRole("button", { name: "MAUI Blazor" }).click();
    await expect(dialog.locator("#create-template-code")).toContainText("MainPage.xaml");
    await expect(dialog.locator("#create-template-code")).toContainText("BlazorWebView");

    expectNoErrors(errors);
  });

  test("random changes the preset and reset returns to b0", async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await openCreate(page);

    const before = await presetCode(page);
    await page.locator(".create-customizer-actions").getByRole("button", { name: "Shuffle" }).click();
    await expect.poll(() => presetCode(page)).not.toBe(before);
    expect(page.url()).toContain("preset=");

    // Reset lives in the customizer menu, like upstream.
    await page.locator("[data-slot='create-menu-trigger']").click();
    await page.getByRole("menuitem", { name: "Reset", exact: true }).click();
    await expect.poll(() => presetCode(page)).toBe("--preset b0");

    expectNoErrors(errors);
  });

  test("keyboard shortcuts move the preset, the URL and the visible UI together", async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await openCreate(page);

    const before = await presetCode(page);
    const presetSlug = (code: string) => new URL(page.url()).searchParams.get("preset");

    // The shortcut listener is installed with the first URL rewrite.
    await expect.poll(() => page.url(), { timeout: 30_000 }).toContain("preset=");

    // `r` randomizes; the JsInvokable entry point has to re-render, not only rewrite the URL.
    await page.locator("[data-slot='create-menu-trigger']").focus();
    await page.keyboard.press("r");
    await expect.poll(() => presetCode(page)).not.toBe(before);
    const shuffled = await presetCode(page);
    expect(presetSlug(shuffled)).toBe(shuffled.replace("--preset ", ""));

    // Ctrl+Z steps back and the pickers show the restored preset too.
    await page.keyboard.press("Control+z");
    await expect.poll(() => presetCode(page)).toBe(before);
    expect(presetSlug(before)).toBe(before.replace("--preset ", ""));

    expectNoErrors(errors);
  });

  test("shortcuts forwarded from the preview iframe work", async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await openCreate(page);

    const before = await presetCode(page);

    // The frame installs its forwarder with the preview module; then focus it and shuffle.
    const frame = previewFrame(page);
    await expect(frame.locator("html")).toHaveAttribute("data-dp-create-shortcuts", "1", { timeout: 30_000 });
    await frame.locator("body").click({ position: { x: 6, y: 6 } });
    await page.keyboard.press("r");
    await expect.poll(() => presetCode(page)).not.toBe(before);

    expectNoErrors(errors);
  });

  test("a preset URL restores the design system", async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await openCreate(page, "/create?preset=b1Ymqvgiu");

    expect(await presetCode(page)).toBe("--preset b1Ymqvgiu");
    await expect(page.locator("[data-field='theme']")).toContainText("Blue");
    await expect(previewFrame(page).locator("[data-slot='create-preview-root']")).toHaveClass(/style-nova/);

    expectNoErrors(errors);
  });

  test("the theme switch toggles .dark in the iframe", async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await openCreate(page);

    const root = previewFrame(page).locator("[data-slot='create-preview-root']");
    await expect(root).not.toHaveClass(/\bdark\b/);

    await page.locator(".create-preview-mode").getByRole("button").click();

    await expect(previewFrame(page).locator("[data-slot='create-preview-root']")).toHaveClass(/\bdark\b/, {
      timeout: 30_000,
    });
    // The mode is URL state, so a shared or reloaded URL keeps it.
    await expect.poll(() => page.url()).toContain("dark=true");

    await page.reload({ waitUntil: "domcontentloaded" });
    await expect(page.locator(".create-customizer")).toBeVisible({ timeout: 30_000 });
    await expect(previewFrame(page).locator("[data-slot='create-preview-root']")).toHaveClass(/\bdark\b/, {
      timeout: 30_000,
    });

    expectNoErrors(errors);
  });

  test("the size param zooms the preview document", async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await openCreate(page, "/create?preset=b0&size=80");

    // The `size` param is the iframe zoom: 80% lays the document out at 125% of its width.
    await expect
      .poll(async () =>
        await previewFrame(page)
          .locator("html")
          .evaluate((element) => getComputedStyle(element).zoom),
      )
      .toBe("0.8");

    expectNoErrors(errors);
  });

  test("the customizer menus follow the menu color", async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await openCreate(page);
    await expect.poll(() => page.url(), { timeout: 30_000 }).toContain("preset=");

    // Solid (the default): the popover markup ships cn-menu-translucent, the page removes it.
    await openPicker(page, "style");
    await expect(page.locator("[data-slot='dropdown-menu-content']")).not.toHaveClass(/cn-menu-translucent/);
    await page.keyboard.press("Escape");
    await expect(page.locator("[data-slot='dropdown-menu-content']")).toHaveCount(0);

    await choose(page, "menuColor", "Translucent");

    await openPicker(page, "style");
    await expect(page.locator("[data-slot='dropdown-menu-content']")).toHaveClass(/cn-menu-translucent/);

    expectNoErrors(errors);
  });
});

