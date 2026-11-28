import { expect, test, type Page } from "@playwright/test";
import { waitForBlazor, watchErrors } from "./helpers";

/**
 * Every component example is a Preview/Code card (`DocExample`): the page's `<h3>` titles and the
 * cards line up, and every card's Code tab shows the example's Razor source, highlighted by shiki.
 *
 * The spec drives every card on every component page — 475 examples — so a missing code entry or a
 * broken toggle fails at its exact page.
 */
const componentSlugs = [
  "aspect-ratio", "accordion", "alert", "alert-dialog", "attachment", "avatar", "badge",
  "breadcrumb", "bubble", "button-group", "button", "calendar", "card", "carousel", "chart",
  "code-block", "collapsible", "checkbox", "command", "combobox", "context-menu", "data-table",
  "date-picker", "dialog", "direction", "dropdown-menu", "drawer", "empty", "field", "hover-card",
  "input-otp", "input-group", "input", "item", "kbd", "label", "marker", "menubar",
  "message-scroller", "message", "native-select", "navigation-menu", "pagination", "popover",
  "progress", "questionnaire", "radio-group", "resizable", "scroll-area", "select", "separator",
  "sheet", "sidebar", "skeleton", "slider", "sonner", "spinner", "switch", "table", "tabs",
  "textarea", "toast", "toggle", "toggle-group", "tooltip", "trace", "typography",
];

async function openPage(page: Page, slug: string): Promise<void> {
  const response = await page.goto(`/docs/components/${slug}`, { waitUntil: "domcontentloaded" });
  expect(response?.status(), slug).toBeLessThan(400);
  await expect(page.locator(".docs-article h1.docs-title")).toBeVisible({ timeout: 20_000 });
  await waitForBlazor(page);
}

test.describe("component example cards", () => {
  for (const slug of componentSlugs) {
    test(`${slug}: every example toggles to its highlighted code`, async ({ page }) => {
      test.setTimeout(300_000);
      const errors = watchErrors(page);
      await openPage(page, slug);

      const cards = page.locator(".docs-example");
      const cardCount = await cards.count();
      const titleCount = await page.locator("h3.docs-example-title").count();
      expect(cardCount, `${slug}: example cards vs titles`).toBe(titleCount);

      for (let index = 0; index < cardCount; index++) {
        const card = cards.nth(index);
        const label = `${slug} example #${index + 1}`;

        const toolbar = card.locator(":scope > .docs-example-toolbar");
        await toolbar.getByRole("tab", { name: "Code" }).click();
        const pre = card.locator(":scope > [data-slot='code-block'] pre[data-slot='code-block-content']");
        await expect(pre, label).toBeVisible();
        await expect(pre, label).toHaveAttribute("data-highlighted", "true", { timeout: 20_000 });
        await expect(pre.locator(".cn-code-block-token"), label).not.toHaveCount(0);
        expect((await pre.innerText()).trim().length, `${label} has source`).toBeGreaterThan(0);
        await expect(card.locator(":scope > [data-slot='code-block'] [data-slot='code-block-copy-button']"), label).toBeVisible();

        await toolbar.getByRole("tab", { name: "Preview" }).click();
        await expect(card.locator(":scope > .docs-preview"), label).toBeVisible();
      }

      expect(errors, `runtime errors on ${slug}`).toEqual([]);
    });
  }
});
