import { expect, test } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * The browser half of the P0 Stepper/ColorPicker pair: step activation by click and by keyboard on
 * the real docs page, and the color picker's hex commit plus preset swatches inside its popover.
 */
test.describe("P0 stepper and color picker", () => {
  test("stepper clicks activate a step and update the completed trail", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "stepper", "stepper");

    const stepper = firstPreviewBody(page).locator("[data-slot='stepper']").first();
    await expect(stepper).toBeVisible();
    const triggers = stepper.locator("[data-slot='stepper-trigger']");
    await expect(triggers).toHaveCount(3);

    await triggers.nth(1).click();
    await expect(triggers.nth(1)).toHaveAttribute("data-state", "active");
    await expect(triggers.nth(1)).toHaveAttribute("aria-current", "step");
    await expect(triggers.nth(0)).toHaveAttribute("data-state", "completed");

    await triggers.nth(2).click();
    await expect(triggers.nth(2)).toHaveAttribute("data-state", "active");
    await expect(triggers.nth(1)).toHaveAttribute("data-state", "completed");

    expect(errors).toEqual([]);
  });

  test("stepper arrow keys move the active step", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "stepper", "stepper");

    const stepper = firstPreviewBody(page).locator("[data-slot='stepper']").first();
    const triggers = stepper.locator("[data-slot='stepper-trigger']");
    await triggers.nth(0).focus();
    await page.keyboard.press("ArrowRight");

    await expect(triggers.nth(1)).toHaveAttribute("data-state", "active");
    await expect(triggers.nth(1)).toHaveAttribute("tabindex", "0");

    await page.keyboard.press("Home");
    await expect(triggers.nth(0)).toHaveAttribute("data-state", "active");

    expect(errors).toEqual([]);
  });

  test("color picker commits a hex value and applies a preset swatch", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "color-picker", "color-picker");

    const picker = firstPreviewBody(page).locator("[data-slot='color-picker']").first();
    await expect(picker).toBeVisible();
    await picker.locator("[data-slot='color-picker-trigger']").click();

    const content = page.locator("[data-slot='color-picker-content']").first();
    await expect(content).toBeVisible();

    const hex = content.locator("[data-slot='color-picker-input']").first();
    await hex.fill("#00ff00");
    await hex.press("Enter");
    await expect(picker.locator("[data-slot='color-picker-value']").first()).toHaveText("#00ff00");

    await content.locator("[data-slot='color-picker-swatch'][data-value='#3b82f6']").click();
    await expect(picker.locator("[data-slot='color-picker-value']").first()).toHaveText("#3b82f6");

    expect(errors).toEqual([]);
  });
});
