import { expect, test, type Page } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * The docs shell renders an `<h3 class="docs-example-title">` followed by its `.docs-example`
 * card; the helper pairs the title with the card.
 */
function examplePreview(page: Page, title: string) {
  return page
    .locator(`h3.docs-example-title:text-is("${title}")`)
    .first()
    .locator("xpath=following-sibling::div[contains(@class,'docs-example')][1]");
}

test.describe("number field and rating", () => {
  test("number field accepts typing and the steppers", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "number-field", "number-field");

    const field = firstPreviewBody(page).locator("[data-slot='number-field']").first();
    const input = field.locator("input");

    await expect(input).toHaveAttribute("inputmode", "decimal");
    await input.fill("42");
    await expect(input).toHaveValue("42");

    await field.locator("[data-slot='number-field-increment']").click();
    await expect(input).toHaveValue("43");

    await field.locator("[data-slot='number-field-decrement']").click();
    await expect(input).toHaveValue("42");

    await expect(field.locator("[data-slot='number-field-decrement']")).toHaveAttribute("aria-label", "Decrease");
    await expect(field.locator("[data-slot='number-field-increment']")).toHaveAttribute("aria-label", "Increase");
    expect(errors).toEqual([]);
  });

  test("number field keyboard steps and commits to its bounds", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "number-field", "number-field");

    const field = firstPreviewBody(page).locator("[data-slot='number-field']").first();
    const input = field.locator("input");

    await input.fill("10");
    await input.focus();
    await page.keyboard.press("Shift+ArrowUp");
    await expect(input).toHaveValue("20");

    await page.keyboard.press("ArrowDown");
    await expect(input).toHaveValue("19");

    await page.keyboard.press("End");
    await expect(input).toHaveValue("100");
    await expect(field.locator("[data-slot='number-field-increment']")).toBeDisabled();

    await page.keyboard.press("Home");
    await expect(input).toHaveValue("0");
    await expect(field.locator("[data-slot='number-field-decrement']")).toBeDisabled();
    expect(errors).toEqual([]);
  });

  test("rating commits a click and steps with the keyboard", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "rating", "rating");

    const rating = firstPreviewBody(page).locator("[data-slot='rating']").first();
    const stars = rating.locator("[data-slot='rating-item']");
    await expect(stars).toHaveCount(5);
    await expect(rating).toHaveAttribute("role", "radiogroup");

    // The right half of the fourth star is exactly four. Move the pointer off the stars: the
    // hover preview otherwise keeps painting the last hovered value over the committed one.
    await stars.nth(3).click({ position: { x: 18, y: 10 } });
    await page.mouse.move(5, 5);
    // The aria-valuenow of the old radiogroup is gone (range attributes are not valid on a
    // radiogroup); the checked radios are the exposed value.
    await expect(rating).not.toHaveAttribute("aria-valuenow", /.*/);
    await expect(rating.locator("[data-slot='rating-item'][aria-checked='true']")).toHaveCount(4);

    // Focus stays on the star, so the keyboard keeps stepping the committed value.
    await page.keyboard.press("ArrowLeft");
    await expect(rating.locator("[data-slot='rating-item'][aria-checked='true']")).toHaveCount(3);

    await page.keyboard.press("End");
    await expect(rating.locator("[data-slot='rating-item'][aria-checked='true']")).toHaveCount(5);

    await page.keyboard.press("Home");
    await expect(rating.locator("[data-slot='rating-item'][aria-checked='true']")).toHaveCount(0);

    // The half-step example commits 3.5 from the left half of the fourth star.
    const half = examplePreview(page, "Half Precision").locator("[data-slot='rating']").first();
    const halfStars = half.locator("[data-slot='rating-item']");
    await halfStars.nth(3).click({ position: { x: 3, y: 10 } });
    await page.mouse.move(5, 5);
    await expect(half.locator("[data-slot='rating-item'][data-state='partial']")).toHaveCount(1);
    await expect(half.locator("[data-slot='rating-item'][aria-checked='true']")).toHaveCount(3);

    expect(errors).toEqual([]);
  });
});
