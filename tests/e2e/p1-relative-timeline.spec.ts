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

test.describe("relative time and timeline", () => {
  test("relative time renders a semantic time with a tooltip", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "relative-time", "relative-time");

    const stamp = firstPreviewBody(page).locator("[data-slot='relative-time']").first();
    await expect(stamp).toHaveJSProperty("tagName", "TIME");

    // The canonical preview is 8 minutes in the past.
    await expect(stamp).toContainText("minutes ago");
    await expect(stamp).toHaveAttribute("datetime", /^\d{4}-\d{2}-\d{2}T/);
    await expect(stamp).toHaveAttribute("title", /\d/);
    await expect(stamp).toHaveAttribute("aria-label", "Published");

    const future = firstPreviewBody(page).locator("[data-slot='relative-time']").nth(1);
    await expect(future).toContainText("in ");

    const short = examplePreview(page, "Styles")
      .locator("[data-slot='relative-time']")
      .nth(1);
    await expect(short).toContainText("min. ago");

    expect(errors).toEqual([]);
  });

  test("relative time ticks while it is mounted", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "relative-time", "relative-time");

    const stamp = examplePreview(page, "Auto Update")
      .locator("[data-slot='relative-time']")
      .first();

    const initial = (await stamp.textContent())?.trim() ?? "";
    expect(initial).toMatch(/seconds ago/);

    // UpdateInterval is one second in the example; wait for the phrase to advance.
    await expect
      .poll(async () => (await stamp.textContent())?.trim() ?? initial, { timeout: 10_000 })
      .not.toBe(initial);

    expect(errors).toEqual([]);
  });

  test("timeline renders items, states and both orientations", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "timeline", "timeline");

    const root = firstPreviewBody(page).locator("[data-slot='timeline']").first();
    await expect(root).toHaveAttribute("role", "list");
    await expect(root).toHaveAttribute("data-orientation", "vertical");

    const items = root.locator("[data-slot='timeline-item']");
    await expect(items).toHaveCount(4);
    await expect(items.nth(2)).toHaveAttribute("data-state", "active");
    await expect(items.nth(3)).toHaveAttribute("data-state", "default");
    await expect(root.locator("[data-slot='timeline-connector']")).toHaveCount(3);
    await expect(root.locator("time[data-slot='timeline-time']").first()).toHaveAttribute(
      "datetime",
      /^\d{4}-\d{2}-\d{2}T/,
    );

    const states = examplePreview(page, "States").locator("[data-slot='timeline-item']");
    await expect(states.nth(0)).toHaveAttribute("data-state", "muted");
    await expect(states.nth(1)).toHaveAttribute("data-state", "active");
    await expect(states.nth(2)).toHaveAttribute("data-state", "completed");
    await expect(states.nth(3)).toHaveAttribute("data-state", "error");
    await expect(states.nth(2).locator("[data-slot='timeline-marker'] svg")).toHaveCount(1);
    await expect(states.nth(3).locator("[data-slot='timeline-marker'] svg")).toHaveCount(1);

    const alternating = examplePreview(page, "Alternating").locator("[data-slot='timeline']").first();
    await expect(alternating).toHaveAttribute("data-alternating", "true");
    await expect(alternating.locator("[data-slot='timeline-item']").nth(1)).toHaveAttribute(
      "data-side",
      "end",
    );

    const horizontal = examplePreview(page, "Horizontal").locator("[data-slot='timeline']").first();
    await expect(horizontal).toHaveAttribute("data-orientation", "horizontal");
    await expect(horizontal.locator("[data-slot='timeline-connector']").first()).toHaveClass(/h-px/);

    expect(errors).toEqual([]);
  });
});
