import { expect, test, type Page } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

function exampleBody(page: Page, title: string) {
  return page
    .locator("h3.docs-example-title", { hasText: title })
    .first()
    .locator("xpath=following-sibling::div[contains(@class,'docs-preview')][1]");
}

/** The demo serves a real shiki bridge; some tests need the no-highlighter contract. */
async function blockHighlighter(page: Page): Promise<void> {
  // Fulfil with an empty module instead of aborting: no provider is registered and the page
  // does not log a failed request (which `watchErrors` would report).
  await page.route("**/dp-shiki-highlighter.js", (route) =>
    route.fulfill({ status: 200, contentType: "text/javascript", body: "" }),
  );
}

test.describe("code block", () => {
  test("renders plain text when no highlighter is connected", async ({ page }) => {
    const errors = watchErrors(page);
    await blockHighlighter(page);
    await openDocs(page, "code-block", "code-block");

    await expect(firstPreviewBody(page).locator("pre[data-slot='code-block-content']")).toBeVisible();
    await expect(firstPreviewBody(page).locator("[data-slot='code-block-code']")).toContainText("pnpm build");

    const lineNumbers = exampleBody(page, "Line Numbers").locator("pre");
    await expect(lineNumbers).toHaveAttribute("data-numbered", "true");
    await expect(lineNumbers).not.toHaveAttribute("data-highlighted", "true");
    expect(errors).toEqual([]);
  });

  test("uses the connected highlighter bridge and keeps line numbers", async ({ page }) => {
    await blockHighlighter(page);
    await page.addInitScript(() => {
      (window as unknown as { DPShadcnCodeBlockHighlighter: unknown }).DPShadcnCodeBlockHighlighter =
        async (code: string) => ({
          lines: code.split("\n").map((line) => `<span class="cn-code-block-token">${line}</span>`),
        });
    });

    await openDocs(page, "code-block", "code-block");
    const pre = exampleBody(page, "Line Numbers").locator("pre");
    await expect(pre).toHaveAttribute("data-highlighted", "true");
    await expect(pre.locator(".cn-code-block-token")).not.toHaveCount(0);
    await expect(pre.locator("[data-slot='code-block-line']")).not.toHaveCount(0);
  });

  test("picks up a highlighter connected after the first render", async ({ page }) => {
    await blockHighlighter(page);
    await openDocs(page, "code-block", "code-block");
    const pre = exampleBody(page, "Line Numbers").locator("pre");
    await expect(pre).not.toHaveAttribute("data-highlighted", "true");

    await page.evaluate(() => {
      (window as unknown as { DPShadcnCodeBlockHighlighter: unknown }).DPShadcnCodeBlockHighlighter =
        async (code: string) => ({
          lines: code.split("\n").map((line) => `<span class="cn-code-block-token">${line}</span>`),
        });
      window.dispatchEvent(new Event("dp-shadcn-highlighter-ready"));
    });

    await expect(pre).toHaveAttribute("data-highlighted", "true");
  });

  test("the demo ships a working shiki bridge for the Code and Usage panels", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "button", "button");

    // Usage is a real CodeBlock with a language header and a copy action.
    const usage = page.locator(".docs-article [data-slot='code-block'].docs-code-usage").first();
    await expect(usage.locator("[data-slot='code-block-title']")).toHaveText("razor");
    await expect(usage.locator("[data-slot='code-block-copy-button']")).toBeVisible();
    const usagePre = usage.locator("pre[data-slot='code-block-content']");
    await expect(usagePre).toHaveAttribute("data-highlighted", "true", { timeout: 20_000 });
    await expect(usagePre.locator(".cn-code-block-token")).not.toHaveCount(0);
    // Shiki paints token colours through the CSS variables the docs stylesheet consumes.
    await expect(usagePre.locator(".cn-code-block-token").first()).toHaveAttribute("style", /--shiki-light:/);

    // The Code tab of the preview card is the same block, capped like upstream.
    await page.locator(".docs-tab", { hasText: "Code" }).first().click();
    const code = page.locator(".docs-preview [data-slot='code-block'].docs-code-card").first();
    await expect(code).toBeVisible();
    await expect(code.locator("pre")).toHaveAttribute("data-highlighted", "true", { timeout: 20_000 });
    await expect(code.locator(".cn-code-block-token")).not.toHaveCount(0);

    // The AI component pages use the same shell, so their code is highlighted too.
    await openDocs(page, "attachment", "attachment");
    const aiUsage = page.locator(".docs-article [data-slot='code-block'].docs-code-usage").first();
    await expect(aiUsage.locator("pre")).toHaveAttribute("data-highlighted", "true", { timeout: 20_000 });

    expect(errors).toEqual([]);
  });

  test("the docs page documents the optional highlighter", async ({ page }) => {
    await openDocs(page, "code-block", "code-block");
    const note = page.locator(".docs-note");
    await expect(note).toBeVisible();
    await expect(note).toContainText("Highlighting is opt-in");
    await expect(note).toContainText("window.DPShadcnCodeBlockHighlighter");
    await expect(note).toContainText("dp-shiki-highlighter.js");
  });

  test("every AI component page highlights its Code and Usage panels", async ({ page }) => {
    const slugs = ["attachment", "bubble", "marker", "message", "message-scroller", "questionnaire", "trace"];
    for (const slug of slugs) {
      await openDocs(page, slug, slug);

      const usage = page.locator(".docs-article [data-slot='code-block'].docs-code-usage").first();
      await expect(usage.locator("[data-slot='code-block-title']"), slug).toHaveText("razor");
      await expect(usage.locator("pre"), slug).toHaveAttribute("data-highlighted", "true", { timeout: 20_000 });
      await expect(usage.locator(".cn-code-block-token"), slug).not.toHaveCount(0);

      await page.locator(".docs-tab", { hasText: "Code" }).first().click();
      const code = page.locator(".docs-preview [data-slot='code-block'].docs-code-card").first();
      await expect(code.locator("pre"), slug).toHaveAttribute("data-highlighted", "true", { timeout: 20_000 });
    }
  });

  test("header, copy button and copied state", async ({ page }) => {
    await page.addInitScript(() => {
      Object.defineProperty(navigator, "clipboard", {
        configurable: true,
        value: {
          writeText: async (text: string) => {
            (window as unknown as { __copied: string }).__copied = text;
          },
        },
      });
    });

    await openDocs(page, "code-block", "code-block");
    const header = exampleBody(page, "Header");
    const copy = header.locator("[data-slot='code-block-copy-button']");
    await expect(copy).toHaveAttribute("aria-label", "Copy");

    await copy.click();
    await expect(copy).toHaveAttribute("data-copied", "true");
    await expect(copy).toHaveAttribute("aria-label", "Copied");
    expect(await page.evaluate(() => (window as unknown as { __copied?: string }).__copied))
      .toContain("pnpm add ai");

    await expect(copy).not.toHaveAttribute("data-copied", "true", { timeout: 4_000 });
    await expect(copy).toHaveAttribute("aria-label", "Copy");
  });

  test("diff, wrap, actions, show more, tabs and RTL", async ({ page }) => {
    await openDocs(page, "code-block", "code-block");

    const diff = exampleBody(page, "Diff");
    await expect(diff.locator("[data-slot='code-block-line'][data-variant='removed']")).toHaveCount(1);
    await expect(diff.locator("[data-slot='code-block-line'][data-variant='added']")).toHaveCount(1);

    const actions = exampleBody(page, "Actions");
    const content = actions.locator("pre");
    await expect(content).not.toHaveAttribute("data-wrap", "true");
    await actions.getByRole("button", { name: "Wrap lines" }).click();
    await expect(content).toHaveAttribute("data-wrap", "true");
    await expect(content).toHaveClass(/data-wrap:whitespace-pre-wrap/);

    const showMore = exampleBody(page, "Show More");
    const panel = showMore.locator("pre");
    await expect(panel).toHaveClass(/max-h-64/);
    await showMore.getByRole("button", { name: "Show more" }).click();
    await expect(showMore.getByRole("button", { name: "Show less" })).toHaveAttribute("aria-expanded", "true");
    await expect(panel).not.toHaveClass(/max-h-64/);

    const tabs = exampleBody(page, "Tabs");
    await expect(tabs.locator("[data-slot='tabs-trigger']").first()).toHaveAttribute("data-state", "active");
    await tabs.locator("[data-slot='tabs-trigger']").nth(1).click();
    await expect(tabs.locator("[data-slot='tabs-content'][data-state='active'] pre")).toContainText("useChat");

    const rtl = exampleBody(page, "RTL");
    await expect(rtl.locator("[dir='rtl']")).toBeVisible();
    await expect(rtl.locator("pre[dir='ltr']")).toBeVisible();
  });

  test("start line uses the upstream counter reset", async ({ page }) => {
    await openDocs(page, "code-block", "code-block");
    const pre = exampleBody(page, "Start Line").locator("pre");
    await expect(pre).toHaveAttribute("data-numbered", "true");
    await expect(pre).toHaveCSS("counter-reset", "line 994");
  });
});
