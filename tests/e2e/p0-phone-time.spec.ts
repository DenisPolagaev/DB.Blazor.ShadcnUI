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

  test("scrolling the country list does not move the open panel", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "phone-input", "phone-input");

    // The first example uses the full catalog, so the list overflows its panel.
    const body = firstPreviewBody(page);
    await body.locator("[data-slot='select-trigger']").first().click();

    const content = body.locator("[data-slot='select-content'][data-state='open']").first();
    await expect(content).toBeVisible();

    const before = await content.boundingBox();
    expect(before).not.toBeNull();

    // A real wheel/trackpad scroll of the list reports a `scroll` event that reaches the window in
    // the capture phase; the placement must ignore it, otherwise the item-aligned panel follows the
    // scrolled row and drags itself away from the trigger.
    await content.evaluate((panel) => {
      const scroller = [panel, ...Array.from(panel.querySelectorAll<HTMLElement>("*"))].find(
        (element) => element.scrollHeight > element.clientHeight + 1,
      );
      scroller?.scrollBy({ top: 240 });
    });
    await page.waitForTimeout(300);

    const after = await content.boundingBox();
    expect(after).not.toBeNull();
    expect(Math.abs(after!.y - before!.y)).toBeLessThan(1);
    expect(Math.abs(after!.x - before!.x)).toBeLessThan(1);
    expect(Math.abs(after!.height - before!.height)).toBeLessThan(1);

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
