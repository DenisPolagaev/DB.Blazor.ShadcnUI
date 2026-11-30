import { expect, test, type Page } from "@playwright/test";
import { openDocs, watchErrors } from "./helpers";

/**
 * The "Dialog Service" docs example: ShowAsync<TDialog, TResult> returns the typed value the dialog
 * closed with, ConfirmAsync returns a bool. The panel is the existing ResponsiveDialog, so the
 * overlay/Escape/exit-animation behaviour is the component's.
 */
test.describe("dialog service", () => {
  test.beforeEach(async ({ page }) => {
    await openDocs(page, "dialog", "dialog-trigger");
  });

  /** The docs example only carries its title on the sibling h3; the buttons are unique on the page. */
  const result = (page: Page) => page.locator("[data-slot='dialog-service-result']");
  const edit = (page: Page) => page.locator("[data-slot='dialog-service-edit']");
  const remove = (page: Page) => page.locator("[data-slot='dialog-service-delete']");

  test("edit dialog returns the typed value and fills the input from the parameters", async ({ page }) => {
    const errors = watchErrors(page);
    await expect(page.locator("h3.docs-example-title:text-is('Dialog Service')")).toBeVisible();

    await edit(page).click();

    const content = page.locator("[data-slot='dialog-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");
    await expect(content.locator("[data-slot='dialog-title']")).toHaveText("Edit customer");

    const input = content.locator("input[data-slot='input']");
    await expect(input).toHaveValue("Ada Lovelace");

    await input.fill("Grace Hopper");
    await content.locator("[data-slot='edit-customer-save']").click();

    await expect(result(page)).toHaveText("Saved: Grace Hopper");
    await expect(page.locator("[data-slot='dialog-content']")).toHaveCount(0, { timeout: 5_000 });
    expect(errors).toEqual([]);
  });

  test("delete confirmation returns true and uses the destructive variant", async ({ page }) => {
    await remove(page).click();

    const content = page.locator("[data-slot='dialog-content']").first();
    await expect(content).toBeVisible();
    await expect(content.locator("[data-slot='dialog-confirm']")).toHaveClass(/destructive/);

    await content.locator("[data-slot='dialog-confirm']").click();

    await expect(result(page)).toHaveText("Deleted");
    await expect(page.locator("[data-slot='dialog-content']")).toHaveCount(0, { timeout: 5_000 });
  });

  test("escape cancels the confirmation", async ({ page }) => {
    await remove(page).click();
    await expect(page.locator("[data-slot='dialog-content']")).toBeVisible();

    // The Escape listener is attached after the panel renders; the focus trap moving focus inside
    // the content is the signal that the binding is live.
    await expect
      .poll(() => page.evaluate(() => !!document.activeElement?.closest("[data-slot='dialog-content']")))
      .toBe(true);

    await page.keyboard.press("Escape");

    await expect(result(page)).toHaveText("Cancelled");
    await expect(page.locator("[data-slot='dialog-content']")).toHaveCount(0, { timeout: 5_000 });
  });
});
