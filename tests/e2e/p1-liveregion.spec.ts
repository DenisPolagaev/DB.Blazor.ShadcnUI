import { expect, test } from "@playwright/test";
import { openDocs } from "./helpers";

/**
 * P1 #45 LiveRegion: the docs render the ARIA contract on a permanently mounted region, and an
 * imperative `Announce` from a button writes the message into that region.
 */
test.describe("live region", () => {
  test("renders the polite status attributes", async ({ page }) => {
    await openDocs(page, "live-region", "live-region");

    const region = page.locator("[data-slot='live-region']").first();
    await expect(region).toBeVisible();
    await expect(region).toHaveAttribute("aria-live", "polite");
    await expect(region).toHaveAttribute("role", "status");
    await expect(region).toHaveAttribute("aria-atomic", "false");
    await expect(region).toHaveAttribute("aria-relevant", "additions text");
  });

  test("a button announces a message into the region", async ({ page }) => {
    await openDocs(page, "live-region", "live-region");

    const region = page.locator("[data-slot='live-region']").first();
    await expect(region).toHaveText("");

    await page.locator("#live-region-announce").click();

    await expect(region).toHaveText("Your changes were saved.", { timeout: 10_000 });
  });
});
