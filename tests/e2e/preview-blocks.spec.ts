import { expect, test } from "@playwright/test";
import { watchErrors } from "./helpers";

/**
 * The three internal preview blocks from `registry/bases/radix/blocks` — the theme-gallery
 * compositions. They are full-page blocks like the other `/blocks/{slug}` pages.
 */
const PREVIEWS = ["preview", "preview-02", "preview-03"] as const;

test.describe("preview blocks", () => {
  for (const slug of PREVIEWS) {
    test(`${slug} renders its full composition`, async ({ page }) => {
      test.setTimeout(120_000);
      const errors = watchErrors(page);

      const response = await page.goto(`/blocks/${slug}`, { waitUntil: "domcontentloaded" });
      expect(response?.status()).toBeLessThan(400);

      const standalone = page.locator(".blocks-standalone");
      await expect(standalone).toBeVisible({ timeout: 20_000 });
      await expect(standalone.getByText("Porting in progress")).toHaveCount(0);
      await expect(standalone).not.toHaveText("");
      // Blocks own the viewport, like upstream's /view route.
      await expect(page.locator(".site-header")).toBeHidden();

      expect(errors).toEqual([]);
    });
  }
});
