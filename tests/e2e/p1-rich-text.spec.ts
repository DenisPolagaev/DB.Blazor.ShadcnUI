import { expect, test } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * P1 #15 RichTextEditor. The docs page is the integration point: the contenteditable engine in
 * `dp-editor.js` must apply a toolbar command to the live selection, switch between the WYSIWYG and
 * HTML views without losing the value, and insert a real table through the manual table commands.
 */
test.describe("rich text editor", () => {
  test("typing then the bold command marks the selection", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "rich-text-editor", "rich-text-editor");

    const editor = firstPreviewBody(page).locator("[data-slot='rich-text-editor']").first();
    const content = editor.locator("[data-slot='rich-text-content']").first();
    await expect(content).toBeVisible();

    await content.click();
    await page.keyboard.type("Hello editor");
    await expect(content).toContainText("Hello editor");

    await page.keyboard.press("Control+A");
    await editor.locator("[data-command='bold']").click();

    await expect(content.locator("strong, b")).toHaveCount(1);
    await expect(content.locator("strong, b")).toContainText("Hello editor");
    await expect(editor.locator("[data-command='bold']")).toHaveAttribute("aria-pressed", "true");

    expect(errors).toEqual([]);
  });

  test("the HTML source view shows the markup and applies an edit", async ({ page }) => {
    await openDocs(page, "rich-text-editor", "rich-text-editor");

    const editor = firstPreviewBody(page).locator("[data-slot='rich-text-editor']").first();
    const content = editor.locator("[data-slot='rich-text-content']").first();
    await content.click();
    await page.keyboard.type("Source text");

    await editor.locator("[data-command='toggle-source']").click();

    const source = editor.locator("[data-slot='rich-text-source']").first();
    await expect(source).toBeVisible();
    await expect(source).toHaveValue(/Source text/);
    await expect(editor).toHaveAttribute("data-mode", "source");

    await source.fill("<p>From source</p>");
    await editor.locator("[data-command='source-apply']").click();

    await expect(editor.locator("[data-slot='rich-text-content']")).toBeVisible();
    await expect(editor).toHaveAttribute("data-mode", "wysiwyg");
    await expect(editor.locator("[data-slot='rich-text-content']")).toContainText("From source");
  });

  test("the table command inserts an editable three by three table", async ({ page }) => {
    await openDocs(page, "rich-text-editor", "rich-text-editor");

    const editor = firstPreviewBody(page).locator("[data-slot='rich-text-editor']").first();
    const content = editor.locator("[data-slot='rich-text-content']").first();
    await content.click();
    await page.keyboard.type("Before the table");

    await expect(editor.locator("[data-command='insert-table']")).toBeVisible();
    await editor.locator("[data-command='insert-table']").click();

    const table = content.locator("table").first();
    await expect(table).toBeVisible();
    await expect(table.locator("th")).toHaveCount(3);
    await expect(table.locator("tbody td")).toHaveCount(9);
  });
});
