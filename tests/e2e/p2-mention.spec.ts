import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, press, watchErrors } from "./helpers";

/**
 * Mention: the textarea detects the trigger at a word boundary, filters the suggestions and
 * inserts the picked label without losing the compose flow.
 */
test.describe("mention", () => {
  test("filters on @ and inserts the picked user", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "mention", "mention");

    const mention = firstPreviewBody(page).locator("[data-slot='mention']");
    const input = mention.locator("[data-slot='mention-input']");
    await expect(input).toHaveAttribute("role", "combobox");

    await input.fill("@");
    await expect(mention.locator("[data-slot='mention-content']")).toBeVisible();
    await expect(mention.locator("[data-slot='mention-item']")).toHaveCount(5);

    await input.fill("@oli");
    const items = mention.locator("[data-slot='mention-item']");
    await expect(items).toHaveCount(1);
    await expect(items.first()).toContainText("Olivia Martin");
    await expect(items.first()).toContainText("olivia@email.com");

    await items.first().click();
    await expect(input).toHaveValue("@Olivia Martin ");
    await expect(page.locator("#mention-state")).toHaveText("@Olivia Martin ");
    await expect(mention.locator("[data-slot='mention-content']")).toHaveCount(0);
    await expect(input).toBeFocused();

    expect(errors).toEqual([]);
  });

  test("supports a custom trigger, keyboard selection and an async provider", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "mention", "mention");

    const commandCard = example(page, "Custom trigger and filter");
    const commandInput = commandCard.locator("[data-slot='mention-input']");
    await commandInput.fill("/re");

    const items = commandCard.locator("[data-slot='mention-item']");
    await expect(items).toHaveCount(2);
    await expect(items.first()).toHaveAttribute("data-label", "restart");
    await expect(items.nth(1)).toHaveAttribute("data-label", "reload");

    await press(page, "Enter");
    await expect(commandInput).toHaveValue("/restart ");
    await expect(page.locator("#mention-command-state")).toHaveText("/restart ");

    const asyncCard = example(page, "Async provider");
    const asyncInput = asyncCard.locator("[data-slot='mention-input']");
    await asyncInput.fill("@emm");

    await expect(asyncCard.locator("[data-slot='mention-item']")).toHaveCount(1, { timeout: 10_000 });
    await expect(asyncCard.locator("[data-slot='mention-item-label']")).toHaveText("Emma Wilson");

    await press(page, "Enter");
    await expect(asyncInput).toHaveValue("@Emma Wilson ");

    expect(errors).toEqual([]);
  });
});
