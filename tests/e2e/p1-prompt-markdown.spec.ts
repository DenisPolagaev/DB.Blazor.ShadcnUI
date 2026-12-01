import { expect, test, type Page } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * The docs shell renders an `<h3 class="docs-example-title">` followed by its `.docs-example`
 * card; pair the title with the adjacent card.
 */
function examplePreview(page: Page, title: string) {
  return page
    .locator(`h3.docs-example-title:text-is("${title}")`)
    .first()
    .locator("xpath=following-sibling::div[contains(@class,'docs-example')][1]");
}

test.describe("prompt input and markdown", () => {
  test("prompt input submits on enter and attaches a picked file", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "prompt-input", "prompt-input");

    const body = firstPreviewBody(page);
    const textarea = body.locator("[data-slot='prompt-input-textarea']").first();
    await expect(textarea).toBeVisible();

    await textarea.fill("Fix the build");
    await textarea.press("Enter");
    await expect(body).toContainText('Sent "Fix the build" with no files.');

    // The composer keeps its text (the consumer owns the value) and shows the counter.
    await expect(body.locator("[data-slot='prompt-input-counter']")).toHaveText("13/2000");

    const attachments = examplePreview(page, "Attachments");
    const fileInput = attachments.locator("input[type='file']").first();
    await fileInput.setInputFiles({
      name: "build.log",
      mimeType: "text/plain",
      buffer: Buffer.from("line one\nline two\n"),
    });

    await expect(attachments.locator("[data-slot='prompt-input-attachments']")).toContainText("build.log");
    await expect(attachments.locator("[data-slot='attachment']")).toHaveCount(1);

    await attachments.locator("[data-slot='attachment-action']").first().click();
    await expect(attachments.locator("[data-slot='attachment']")).toHaveCount(0);

    expect(errors).toEqual([]);
  });

  test("markdown renders a table, task list and code block with a copy button", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "markdown", "markdown");

    const gfm = examplePreview(page, "GFM");
    const table = gfm.locator("[data-slot='markdown-table']").first();
    await expect(table).toBeVisible();
    await expect(table.locator("thead th")).toHaveCount(3);
    await expect(table.locator("tbody tr")).toHaveCount(2);
    await expect(gfm.locator("input[type='checkbox']")).toHaveCount(3);
    await expect(gfm.locator("a[rel='noopener']")).toContainText("https://example.com/docs");

    const basic = examplePreview(page, "Basic");
    const code = basic.locator("[data-slot='markdown-code']").first();
    await expect(code).toBeVisible();
    await expect(code).toHaveAttribute("data-language", "cs");
    await expect(code.locator("[data-slot='code-block']")).toHaveCount(1);
    await expect(code.locator("[data-slot='code-block-copy-button']")).toHaveCount(1);
    await expect(code).toContainText("Markdown.ToHtml(source)");

    // Raw HTML is off by default: the inline text stays escaped.
    await expect(basic.locator("script")).toHaveCount(0);
    await expect(basic.locator("a[rel='noopener']").first()).toBeVisible();

    expect(errors).toEqual([]);
  });

  test("markdown streaming grows the answer and renders the final table", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "markdown", "markdown");

    const streaming = examplePreview(page, "Streaming");
    const button = streaming.getByRole("button", { name: "Stream answer" });
    const rendered = streaming.locator("[data-slot='markdown']").first();

    await button.click();

    await expect(rendered).toContainText("Here is the plan.", { timeout: 10_000 });
    await expect(rendered).toContainText("Coalesce renders while tokens arrive.");

    // The demo turns Streaming off for the last chunk, so the table appears with it.
    await expect(streaming.locator("[data-slot='markdown-table']")).toBeVisible({ timeout: 20_000 });
    await expect(button).toBeEnabled({ timeout: 20_000 });

    expect(errors).toEqual([]);
  });
});
