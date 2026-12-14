import { expect, test, type Page } from "@playwright/test";
import { hrefSuffix, urlPattern, watchErrors } from "./helpers";

const AI_ELEMENTS = [
  "chain-of-thought",
  "chat",
  "checkpoint",
  "confirmation",
  "context",
  "file-tree",
  "inline-citation",
  "message",
  "model-selector",
  "plan",
  "prompt-input",
  "queue",
  "reasoning",
  "sources",
  "stack-trace",
  "subagent",
  "suggestion",
  "task",
  "terminal",
  "test-results",
  "tool",
] as const;

async function openAiElement(page: Page, slug?: string): Promise<void> {
  const url = slug ? `/docs/ai-elements/${slug}` : "/docs/ai-elements";
  const response = await page.goto(url, { waitUntil: "domcontentloaded" });
  expect(response?.status(), url).toBeLessThan(400);
  await expect(page.locator(".docs-article h1")).toBeVisible({ timeout: 20_000 });
  await expect
    .poll(() => page.evaluate(() => !!(window as unknown as { Blazor?: { _internal?: unknown } }).Blazor?._internal))
    .toBe(true);
}

test.describe("AI Elements docs section", () => {
  test("the sidebar separates AI Elements like upstream", async ({ page }) => {
    await openAiElement(page, "reasoning");

    const sidebar = page.locator(".docs-sidebar");
    const sections = sidebar.locator(".docs-nav-list").first();
    await expect(sections.locator("a", { hasText: "AI Elements" })).toHaveAttribute("href", urlPattern("/docs/ai-elements"));

    // The group label precedes the list with Introduction + the 21 patterns, in upstream order.
    const groupLabel = sidebar.locator(".docs-nav-label", { hasText: "AI Elements" });
    await expect(groupLabel).toHaveCount(1);
    const group = groupLabel.locator("xpath=following-sibling::ul[1]");
    await expect(group.locator("a")).toHaveCount(AI_ELEMENTS.length + 1);
    await expect(group.locator("a").first()).toHaveText("Introduction");
    await expect(group.locator("a").first()).toHaveAttribute("href", urlPattern("/docs/ai-elements"));
    for (let index = 0; index < AI_ELEMENTS.length; index++) {
      await expect(group.locator("a").nth(index + 1)).toHaveAttribute(
        "href",
        urlPattern(`/docs/ai-elements/${AI_ELEMENTS[index]}`),
      );
    }

    // The Components group keeps the registry families, AI components included.
    const componentsLabel = sidebar.locator(".docs-nav-label", { hasText: "Components" });
    await expect(componentsLabel).toHaveCount(1);
    // The groups are separate lists under their own labels; the AI Elements list must not hold
    // component families that belong to the Components section.
    await expect(sidebar.locator("a" + hrefSuffix("/docs/components/attachment"))).toHaveCount(1);
    await expect(sidebar.locator("a" + hrefSuffix("/docs/components/trace"))).toHaveCount(1);
    await expect(group.locator("a" + hrefSuffix("/docs/components/attachment"))).toHaveCount(0);
  });

  test("the section index lists every pattern", async ({ page }) => {
    await openAiElement(page);

    await expect(page.locator(".docs-article h1")).toHaveText("AI Elements");
    await expect(page.locator(".docs-card-grid .docs-card")).toHaveCount(AI_ELEMENTS.length);
    for (const slug of AI_ELEMENTS) {
      await expect(page.locator(`.docs-card${hrefSuffix(`/docs/ai-elements/${slug}`)}`)).toHaveCount(1);
    }
    await expect(page.locator("#migrating-from-ai-sdk-elements")).toBeVisible();
    await expect(page.locator(".docs-table")).toHaveCount(2);
  });

  test("every pattern page renders its content and highlights its code", async ({ page }) => {
    test.setTimeout(240_000);
    const errors = watchErrors(page);

    for (const slug of AI_ELEMENTS) {
      await openAiElement(page, slug);
      const article = page.locator(".docs-article");
      await expect(article.locator("h1"), slug).not.toHaveText("Not found");

      const usage = article.locator("[data-slot='code-block'].docs-code-usage").first();
      await expect(usage, slug).toBeVisible();
      await expect
        .poll(
          () => usage.locator("pre[data-slot='code-block-content']").getAttribute("data-highlighted"),
          { timeout: 20_000, message: `${slug} usage code should be highlighted` },
        )
        .toBe("true");
      await expect(usage.locator(".cn-code-block-token"), slug).not.toHaveCount(0);
    }

    expect(errors).toEqual([]);
  });
});
