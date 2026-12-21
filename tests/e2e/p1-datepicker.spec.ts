import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * P1 date picker. The docs page is intentionally not registered in DocCatalog yet; these specs
 * assume `P1DatePickerDocs` is mounted at the `date-picker` slug and are ready to run unchanged
 * once the catalog entry points at it.
 */
test.describe("p1 date picker", () => {
  test("picking a day fills the input and closes the popover", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "date-picker", "date-picker");

    const body = firstPreviewBody(page);
    const input = body.locator("input[data-slot='date-picker-input']").first();

    await body.locator("[data-slot='date-picker-trigger']").first().click();
    const content = body.locator("[data-slot='date-picker-content']").first();
    await expect(content).toBeVisible();

    const day = content.locator("button[data-day]:not([disabled])").first();
    const label = await day.getAttribute("data-day");
    expect(label).not.toBeNull();
    await day.click();

    await expect(input).toHaveValue(label!);
    // Scope to the preview: the Inline Range example below renders a permanent
    // data-slot="date-picker-content" panel without a popover.
    await expect(body.locator("[data-slot='date-picker-content']")).toHaveCount(0);

    expect(errors).toEqual([]);
  });

  test("typing an ISO date and pressing Enter commits and reformats it", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "date-picker", "date-picker");

    const body = firstPreviewBody(page);
    const input = body.locator("input[data-slot='date-picker-input']").first();

    await input.fill("2026-12-24");
    await input.press("Enter");

    await expect(input).toHaveValue("12/24/2026");
    await expect(body).toContainText("2026-12-24 00:00:00");

    expect(errors).toEqual([]);
  });

  test("presets and natural-language input update the value", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "date-picker", "date-picker");

    const body = example(page, "Presets and Natural Language").locator(".docs-preview-body").first();
    const input = body.locator("input[data-slot='date-picker-input']").first();

    const tomorrow = await page.evaluate(() => {
      const date = new Date();
      date.setDate(date.getDate() + 1);
      const month = `${date.getMonth() + 1}`.padStart(2, "0");
      const day = `${date.getDate()}`.padStart(2, "0");
      return `${date.getFullYear()}-${month}-${day}`;
    });

    await body.locator("[data-slot='date-picker-preset']", { hasText: "Tomorrow" }).click();
    await expect(body).toContainText(`${tomorrow} 00:00:00`);

    await input.fill("today");
    await input.press("Enter");
    const today = await page.evaluate(() => {
      const date = new Date();
      const month = `${date.getMonth() + 1}`.padStart(2, "0");
      const day = `${date.getDate()}`.padStart(2, "0");
      return `${date.getFullYear()}-${month}-${day}`;
    });
    await expect(body).toContainText(`${today} 00:00:00`);

    await body.locator("[data-slot='date-picker-preset']", { hasText: "Clear" }).click();
    await expect(body).toContainText("Value: —");
    expect(errors).toEqual([]);
  });

  test("range selection publishes both ends in order", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "date-picker", "date-picker");

    const body = example(page, "Range").locator(".docs-preview-body").first();
    const input = body.locator("input[data-slot='date-picker-input']").first();

    await body.locator("[data-slot='date-picker-trigger']").first().click();
    const content = page.locator("[data-slot='date-picker-content']").first();
    await expect(content).toBeVisible();

    const days = content.locator("button[data-day]:not([disabled])");
    await days.filter({ hasText: /^12$/ }).first().click();
    await days.filter({ hasText: /^18$/ }).first().click();

    await expect(input).toHaveValue(/12.*18/);
    await expect(body).toContainText("2026-11-12 00:00:00");
    await expect(body).toContainText("2026-11-18 00:00:00");

    expect(errors).toEqual([]);
  });
});
