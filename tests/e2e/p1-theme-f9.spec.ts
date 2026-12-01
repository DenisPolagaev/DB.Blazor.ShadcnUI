import { expect, test } from "@playwright/test";
import { openDocs } from "./helpers";

/**
 * P1 F9 ThemeService: the docs page renders a provider with live controls. Each control goes
 * through ShadcnThemeService, which writes the `dp-theme` cookie/localStorage and applies the
 * preset class, `dark` class and `data-contrast` attribute to <html> via dp-theme.js.
 */
test.describe("theme service", () => {
  test("switches the preset class on <html>", async ({ page }) => {
    await openDocs(page, "theme-service", "theme-provider");

    const root = page.locator("html");
    await expect(root).toHaveClass(/style-nova/);

    await page.locator("#theme-preset-vega").click();

    await expect(root).toHaveClass(/style-vega/);
    await expect(root).not.toHaveClass(/style-nova/);
  });

  test("dark mode survives a reload", async ({ page }) => {
    await openDocs(page, "theme-service", "theme-provider");

    const root = page.locator("html");
    await page.locator("#theme-toggle").click();
    await expect(root).toHaveClass(/dark/);

    await page.reload({ waitUntil: "domcontentloaded" });
    await expect(page.locator("[data-slot='theme-provider']").first()).toBeVisible({ timeout: 20_000 });
    await expect(root).toHaveClass(/dark/);
  });

  test("writes the WCAG contrast attribute", async ({ page }) => {
    await openDocs(page, "theme-service", "theme-provider");

    const root = page.locator("html");
    await expect(root).not.toHaveAttribute("data-contrast", /.*/);

    await page.locator("#theme-contrast-wcag").click();

    await expect(root).toHaveAttribute("data-contrast", "wcag");
  });
});
