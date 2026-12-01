import { expect, test } from "@playwright/test";
import { openDocs, watchErrors } from "./helpers";

/**
 * P3 #35: ElevenLabs' TranscriptViewer. The preview binds CurrentTime to the docs page, so a row
 * click proves both the seek callback and the active-row highlight; the long example proves the
 * Message Scroller auto-scroll without Playwright scrolling the target first (dispatchEvent).
 */
test.describe("P3 transcript viewer", () => {
  test("clicking a row seeks and moves the active highlight", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "transcript-viewer", "transcript-viewer");

    const viewer = page.locator(".docs-preview [data-slot='transcript-viewer']").first();
    const rows = viewer.locator("[data-slot='transcript-segment']");
    await expect(rows).toHaveCount(4);

    await rows.nth(2).click();
    await expect(viewer).toHaveAttribute("data-active-index", "2");
    await expect(rows.nth(2)).toHaveAttribute("data-active", "true");
    await expect(page.locator("#transcript-preview-time")).toHaveText("0:09");

    expect(errors).toEqual([]);
  });

  test("read-only rows do not seek and the long transcript auto-scrolls", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "transcript-viewer", "transcript-viewer");

    const readOnly = page.locator("[data-slot='transcript-viewer']").nth(2);
    const readOnlyRow = readOnly.locator("[data-slot='transcript-segment']").first();
    await expect(readOnlyRow).not.toHaveAttribute("role", "button");
    await expect(readOnlyRow).not.toHaveAttribute("tabindex", "0");
    await readOnlyRow.click();
    await expect(readOnly).toHaveAttribute("data-active-index", "3");
    await expect(page.locator("#transcript-preview-time")).toHaveText("0:16");

    const long = page.locator("[data-slot='transcript-viewer']").nth(3);
    const viewport = long.locator("[data-slot='message-scroller-viewport']");
    await viewport.evaluate((element) => {
      element.scrollTop = 0;
    });

    const last = long.locator("[data-slot='transcript-segment']").last();
    await last.dispatchEvent("click");
    await expect(long).toHaveAttribute("data-active-index", "7");

    await expect
      .poll(() => viewport.evaluate((element) => element.scrollTop), { timeout: 5_000 })
      .toBeGreaterThan(0);

    const rowIsVisible = () => long.evaluate((root) => {
      const scroller = root.querySelector("[data-slot='message-scroller-viewport']");
      const rows = root.querySelectorAll("[data-slot='transcript-segment']");
      const row = rows[rows.length - 1];
      if (!scroller || !row) {
        return false;
      }

      const viewportRect = scroller.getBoundingClientRect();
      const rowRect = row.getBoundingClientRect();
      return rowRect.top < viewportRect.bottom && rowRect.bottom > viewportRect.top;
    });

    await expect.poll(rowIsVisible, { timeout: 5_000 }).toBe(true);

    expect(errors).toEqual([]);
  });
});
