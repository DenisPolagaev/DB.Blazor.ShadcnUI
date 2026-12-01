import { expect, test } from "@playwright/test";
import { example, openDocs, watchErrors } from "./helpers";

/**
 * The autocomplete extensions on the real Combobox docs page: debounced server search and a
 * custom client-side match.
 */
test.describe("combobox autocomplete", () => {
  test("server search loads and selects a debounced result", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "combobox", "input-group");

    const body = example(page, "Server Search").locator(".docs-preview-body").first();
    const input = body.locator("input[role='combobox']").first();
    await input.fill("sve");

    await expect(body.locator("[data-slot='combobox-item']", { hasText: "SvelteKit" })).toBeVisible({
      timeout: 10_000,
    });
    await body.locator("[data-slot='combobox-item']", { hasText: "SvelteKit" }).click();
    await expect(input).toHaveValue("SvelteKit");

    expect(errors).toEqual([]);
  });

  test("custom filter keeps only matching items", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "combobox", "input-group");

    const body = example(page, "Custom Filter").locator(".docs-preview-body").first();
    const input = body.locator("input[role='combobox']").first();
    await input.fill("Nu");

    await expect(body.locator("[data-slot='combobox-item']")).toHaveCount(1);
    await expect(body.locator("[data-slot='combobox-item']").first()).toContainText("Nuxt.js");

    expect(errors).toEqual([]);
  });
});
