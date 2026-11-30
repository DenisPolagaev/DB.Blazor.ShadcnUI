import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * P0 phone/time inputs. The docs pages are intentionally not registered in DocCatalog yet; these
 * specs assume the P0 docs pages are mounted at their own slug and are ready to run unchanged once
 * the catalog entry points at them.
 */
test.describe("p0 phone and time inputs", () => {
  test("phone typing formats the national number and emits E.164", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "phone-input", "phone-input");

    const body = firstPreviewBody(page);
    const input = body.locator("input[data-slot='phone-input-control']").first();

    await input.fill("4155552671");
    await expect(input).toHaveValue("(415) 555-2671");
    await expect(body).toContainText("+14155552671");

    expect(errors).toEqual([]);
  });

  test("phone country selection switches the dial code", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "phone-input", "phone-input");

    const body = example(page, "With Country List").locator(".docs-preview-body").first();
    await body.locator("[data-slot='select-trigger']").first().click();
    await body
      .locator("[data-slot='select-item']")
      .filter({ hasText: "United Kingdom" })
      .first()
      .click();

    await expect(body.locator("[data-slot='select-trigger']").first()).toContainText("+44");
    await expect(body).toContainText("Country: GB");

    expect(errors).toEqual([]);
  });

  test("time typing commits on Enter and formats the value", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "time-picker", "time-picker");

    const body = firstPreviewBody(page);
    const input = body.locator("input[data-slot='time-picker-input']").first();

    await input.fill("9:30");
    await input.press("Enter");

    await expect(input).toHaveValue("09:30");
    await expect(body).toContainText("09:30:00");

    expect(errors).toEqual([]);
  });

  test("time popover selects an hour column option", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "time-picker", "time-picker");

    const body = example(page, "Basic").locator(".docs-preview-body").first();
    const input = body.locator("input[data-slot='time-picker-input']").first();

    await body.locator("[data-slot='time-picker-trigger']").first().click();
    const content = page.locator("[data-slot='time-picker-content']").first();
    await expect(content).toBeVisible();

    await content
      .locator("[data-slot='time-picker-column'][data-type='hour'] [data-slot='time-picker-option'][data-value='14']")
      .click();

    await expect(input).toHaveValue("14:00");
    await expect(body).toContainText("14:00:00");

    expect(errors).toEqual([]);
  });
});
