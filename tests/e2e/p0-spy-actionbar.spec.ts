import { expect, test } from "@playwright/test";
import { firstPreviewBody, openDocs } from "./helpers";

/**
 * P0 #11 ScrollSpy and #12 ActionBar: the observer follows the scroll container, a link jumps to
 * its section, a real text selection opens the floating toolbar and Escape dismisses it.
 */
test.describe("scroll spy and action bar", () => {
  test("scrolling the container moves the active scroll-spy link", async ({ page }) => {
    await openDocs(page, "scroll-spy", "scroll-spy");
    const body = firstPreviewBody(page);
    const active = body.locator("[data-slot='scroll-spy-item'][data-state='active']");

    const viewport = body.locator("#scroll-spy-preview");
    await expect(viewport).toBeVisible();
    // Scroll the container to the end so the last section crosses the reading line. A plain
    // `scrollIntoViewIfNeeded` may stop with the previous section still at the top, which would make
    // the assertion depend on the exact example heights.
    await viewport.evaluate((element) => {
      element.scrollTop = element.scrollHeight;
      element.dispatchEvent(new Event("scroll"));
    });

    // At the maximum scroll the final section rests against the bottom edge and cannot cross the
    // reading line (there is no trailing spacer), but it is still the section the reader reached:
    // the spy must not stop one item short.
    await expect(active.first()).toContainText("API Reference", { timeout: 10_000 });
    await expect(active.first()).toHaveAttribute("aria-current", "location");

    // Scrolling away from the bottom resumes line-based tracking (the bottom rule must not stick).
    await viewport.evaluate((element) => {
      element.scrollTop = 0;
      element.dispatchEvent(new Event("scroll"));
    });
    await expect(active.first()).toContainText("Introduction", { timeout: 10_000 });
  });

  test("clicking a scroll-spy link jumps to its section", async ({ page }) => {
    await openDocs(page, "scroll-spy", "scroll-spy");
    const body = firstPreviewBody(page);
    const viewport = body.locator("#scroll-spy-preview");
    const link = body.locator("[data-slot='scroll-spy-item']", { hasText: "API Reference" });

    await link.click();

    await expect(link).toHaveAttribute("data-state", "active");
    // The programmatic scroll clamps at the bottom for the last link; after the settle-time reveal
    // the highlight must stay on the clicked section instead of falling back to its predecessor.
    await page.waitForTimeout(1_200);
    await expect(link).toHaveAttribute("data-state", "active");
    await expect
      .poll(async () => viewport.evaluate((element) => (element as HTMLElement).scrollTop))
      .toBeGreaterThan(100);
  });

  test("selecting text opens the action bar with the selected text", async ({ page }) => {
    await openDocs(page, "action-bar", "action-bar-demo-text");
    const text = page.locator("[data-slot='action-bar-demo-text']").first();

    await text.evaluate((element) => {
      const range = document.createRange();
      range.selectNodeContents(element);
      const selection = window.getSelection();
      selection?.removeAllRanges();
      selection?.addRange(range);
      document.dispatchEvent(new Event("selectionchange"));
    });

    const bar = page.locator("[data-slot='action-bar']").first();
    await expect(bar).toBeVisible({ timeout: 10_000 });
    await expect(bar).toHaveAttribute("data-state", "open");
    await expect(bar.locator("[data-slot='action-bar-selection']")).toContainText("Select any part");
  });

  test("escape dismisses the action bar", async ({ page }) => {
    await openDocs(page, "action-bar", "action-bar-demo-text");
    const text = page.locator("[data-slot='action-bar-demo-text']").first();

    await text.evaluate((element) => {
      const range = document.createRange();
      range.selectNodeContents(element);
      const selection = window.getSelection();
      selection?.removeAllRanges();
      selection?.addRange(range);
      document.dispatchEvent(new Event("selectionchange"));
    });

    const bar = page.locator("[data-slot='action-bar']").first();
    await expect(bar).toBeVisible({ timeout: 10_000 });

    await page.keyboard.press("Escape");

    await expect(bar).toHaveAttribute("data-state", "closed", { timeout: 5_000 });
    await expect(bar).toBeHidden();
  });
});
