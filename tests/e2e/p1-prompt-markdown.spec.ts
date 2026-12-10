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

  test("prompt input keeps the latest max height when it grows", async ({ page }) => {
    await openDocs(page, "prompt-input", "prompt-input");

    const textarea = firstPreviewBody(page).locator("[data-slot='prompt-input-textarea']").first();
    await expect(textarea).toBeVisible();

    const result = await page.evaluate(async (input) => {
      const { promptInputBind, promptInputResize } = await import(
        "/_content/DB.Blazor.ShadcnUI/dp-prompt-input.js"
      );

      // Rebinding the live element updates its current limit; the next input event must use it too.
      promptInputBind(input, 240);
      promptInputResize(input, 40);
      input.value = "A long prompt that wraps. ".repeat(100);
      input.dispatchEvent(new Event("input", { bubbles: true }));

      return { height: Number.parseFloat(input.style.height), overflow: input.style.overflowY };
    }, await textarea.elementHandle());

    expect(result.height).toBeLessThanOrEqual(40);
    expect(result.overflow).toBe("auto");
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

  test("a stale highlighter result cannot replace newer code", async ({ page }) => {
    await openDocs(page, "markdown", "markdown");

    const text = await page.evaluate(async () => {
      const { bindCodeBlockContent } = await import(
        "/_content/DB.Blazor.ShadcnUI/dp-code-block.js"
      );
      const original = Object.getOwnPropertyDescriptor(window, "DPShadcnCodeBlockHighlighter");
      const pending = new Map();
      let markStarted;
      const bothStarted = new Promise((resolve) => {
        markStarted = resolve;
      });

      Object.defineProperty(window, "DPShadcnCodeBlockHighlighter", {
        configurable: true,
        value: (code) => new Promise((resolve) => {
          pending.set(code, resolve);
          if (pending.size === 2) {
            markStarted();
          }
        }),
      });

      const pre = document.createElement("pre");
      const line = document.createElement("span");
      line.setAttribute("data-slot", "code-block-line-content");
      pre.append(line);
      document.body.append(pre);

      try {
        const older = bindCodeBlockContent(pre, "older", "text");
        const newer = bindCodeBlockContent(pre, "newer", "text");
        await bothStarted;
        pending.get("newer")({ lines: ["newer"] });
        await newer;
        pending.get("older")({ lines: ["older"] });
        await older;
        return line.textContent;
      } finally {
        pre.remove();
        if (original) {
          Object.defineProperty(window, "DPShadcnCodeBlockHighlighter", original);
        } else {
          delete window.DPShadcnCodeBlockHighlighter;
        }
      }
    });

    expect(text).toBe("newer");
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
