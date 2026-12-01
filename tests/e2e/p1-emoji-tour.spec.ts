import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * P1 #17 EmojiPicker and #16 Tour. The docs pages are the integration point: the picker must open
 * its popover, filter the grid from a real keystroke and commit the chosen glyph, while the tour
 * card must follow the step buttons and close on Escape, skip or completion.
 */
test.describe("emoji picker and tour", () => {
  test("emoji picker searches and selects a glyph", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "emoji-picker", "emoji-picker");

    const preview = firstPreviewBody(page);
    await preview.locator("[data-slot='emoji-picker-trigger']").first().click();

    const content = page.locator("[data-slot='emoji-picker-content']").first();
    await expect(content).toBeVisible();

    await page.locator("[data-slot='emoji-picker-search']").first().fill("grinning face");
    const item = page.locator("[data-slot='emoji-picker-item'][data-name='grinning face']").first();
    await expect(item).toBeVisible();
    await item.click();

    await expect(preview.locator("[data-slot='emoji-picker-trigger']").first()).toContainText("😀");
    await expect(preview.getByText("Selected: 😀")).toBeVisible();
    await expect(page.locator("[data-slot='emoji-picker-content']")).toHaveCount(0);

    expect(errors).toEqual([]);
  });

  test("emoji picker applies a skin tone", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "emoji-picker", "emoji-picker");

    const toned = example(page, "Skin tones");
    await toned.locator("[data-slot='emoji-picker-trigger']").first().click();

    await page.locator("[data-slot='emoji-picker-search']").first().fill("thumbs up");
    await page.locator("[data-slot='emoji-picker-item'][data-name='thumbs up']").first().click();

    await expect(toned.locator("[data-slot='emoji-picker-trigger']").first()).toContainText("👍🏿");
    await expect(toned.getByText("Selected: 👍🏿")).toBeVisible();

    expect(errors).toEqual([]);
  });

  test("tour moves forward and back", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "tour", "button");

    const preview = firstPreviewBody(page);
    await preview.getByRole("button", { name: "Start tour", exact: true }).click();

    const card = page.locator("[data-slot='tour-card']").first();
    await expect(card).toBeVisible();
    await expect(page.locator("[data-slot='tour-overlay']").first()).toBeVisible();
    await expect(card.locator("[data-slot='tour-title']")).toHaveText("Save your work");
    await expect(card.locator("[data-slot='tour-progress']")).toHaveText("Step 1 of 2");

    await card.locator("[data-slot='tour-next']").click();
    await expect(card.locator("[data-slot='tour-title']")).toHaveText("Watch the status");

    await card.locator("[data-slot='tour-previous']").click();
    await expect(card.locator("[data-slot='tour-title']")).toHaveText("Save your work");

    expect(errors).toEqual([]);
  });

  test("tour closes on escape and skip", async ({ page }) => {
    await openDocs(page, "tour", "button");

    const preview = firstPreviewBody(page);
    const start = preview.getByRole("button", { name: "Start tour", exact: true });

    await start.click();
    await expect(page.locator("[data-slot='tour-card']").first()).toBeVisible();
    await page.keyboard.press("Escape");
    await expect(page.locator("[data-slot='tour-card']")).toHaveCount(0);
    await expect(preview.getByText("Tour skipped")).toBeVisible();

    await start.click();
    await expect(page.locator("[data-slot='tour-card']").first()).toBeVisible();
    await page.locator("[data-slot='tour-skip']").first().click();
    await expect(page.locator("[data-slot='tour-card']")).toHaveCount(0);
  });
});
