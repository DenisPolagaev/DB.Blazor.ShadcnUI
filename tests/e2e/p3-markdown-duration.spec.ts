import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * P3 #47 MarkdownEditor and #49 DurationPicker. The docs pages are the integration points: the
 * Markdown toolbar must edit the real textarea selection and the preview must follow it, while the
 * duration field must commit typed text and step through its inline panel.
 */
test.describe("markdown editor", () => {
  test("typing updates the split preview and the preview switch hides the source", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "markdown-editor", "markdown-editor");

    const editor = firstPreviewBody(page).locator("[data-slot='markdown-editor']").first();
    const source = editor.locator("textarea[data-slot='markdown-editor-input']");
    const preview = editor.locator("[data-slot='markdown-editor-preview']");

    await source.fill("# Live title\n\nBody **bold**.");
    await expect(preview.locator("h1")).toHaveText("Live title");
    await expect(preview.locator("strong")).toHaveText("bold");

    await editor.locator("[data-command='view-preview']").click();
    await expect(editor.locator("textarea[data-slot='markdown-editor-input']")).toHaveCount(0);
    await expect(preview.locator("h1")).toHaveText("Live title");

    expect(errors).toEqual([]);
  });

  test("the bold command wraps the selection and keeps the preview in sync", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "markdown-editor", "markdown-editor");

    const editor = firstPreviewBody(page).locator("[data-slot='markdown-editor']").first();
    const source = editor.locator("textarea[data-slot='markdown-editor-input']");

    await source.fill("Hello editor");
    await expect(editor.locator("[data-slot='markdown-editor-preview']")).toContainText("Hello editor");
    await source.press("Control+A");
    await editor.locator("[data-command='bold']").click();

    await expect(source).toHaveValue("**Hello editor**");
    await expect(editor.locator("[data-slot='markdown-editor-preview'] strong")).toHaveText("Hello editor");

    // The command is one native edit, so the browser's own undo restores the previous source.
    await source.press("Control+Z");
    await expect(source).toHaveValue("Hello editor");
    await expect(editor.locator("[data-slot='markdown-editor-preview'] strong")).toHaveCount(0);

    expect(errors).toEqual([]);
  });

  test("the table command inserts a Markdown table visible in the preview", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "markdown-editor", "markdown-editor");

    const editor = firstPreviewBody(page).locator("[data-slot='markdown-editor']").first();
    const source = editor.locator("textarea[data-slot='markdown-editor-input']");

    await source.fill("Intro");
    await editor.locator("[data-command='table']").click();

    const preview = editor.locator("[data-slot='markdown-editor-preview']");
    await expect(preview.locator("table")).toBeVisible();
    await expect(preview.locator("thead th")).toHaveCount(3);
    await expect(preview.locator("tbody tr")).toHaveCount(3);

    expect(errors).toEqual([]);
  });
});

test.describe("duration picker", () => {
  test("typing a duration commits on Enter and formats the value", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "duration-picker", "duration-picker");

    const body = firstPreviewBody(page);
    const input = body.locator("input[data-slot='duration-picker-input']").first();

    await input.fill("1.02:30:45");
    await input.press("Enter");

    await expect(input).toHaveValue("1.02:30:45");
    await expect(body).toContainText("Value: 1.02:30:45");

    expect(errors).toEqual([]);
  });

  test("the inline panel spins a unit and reports the new value", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "duration-picker", "duration-picker");

    const body = example(page, "Inline").locator(".docs-preview-body").first();
    await body
      .locator("[data-slot='duration-picker-spin'][data-unit='minutes'][data-direction='up']")
      .click();

    await expect(body).toContainText("Value: 0.00:46:00");
    await expect(
      body.locator("[data-slot='duration-picker-field-input'][data-unit='minutes']"),
    ).toHaveValue("46");

    expect(errors).toEqual([]);
  });
});
