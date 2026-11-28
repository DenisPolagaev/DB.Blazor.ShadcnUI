import { expect, test, type Page } from "@playwright/test";
import { watchErrors } from "./helpers";

const CATEGORIES = [
  { slug: "sidebar", name: "Sidebar", count: 16 },
  { slug: "login", name: "Login", count: 5 },
  { slug: "signup", name: "Signup", count: 5 },
] as const;

const FEATURED = ["dashboard-01", "sidebar-07", "sidebar-03", "login-03", "login-04"] as const;

async function openBlocks(page: Page, path: string): Promise<void> {
  const response = await page.goto(path, { waitUntil: "domcontentloaded" });
  expect(response?.status(), path).toBeLessThan(400);
  await expect
    .poll(() => page.evaluate(() => !!(window as unknown as { Blazor?: { _internal?: unknown } }).Blazor?._internal), {
      timeout: 20_000,
    })
    .toBe(true);
}

test.describe("blocks section", () => {
  test("the header links to the blocks index and the featured blocks render", async ({ page }) => {
    const errors = watchErrors(page);
    await openBlocks(page, "/blocks");

    await expect(page.locator(".site-nav a[href='/blocks']")).toHaveText("Blocks");
    await expect(page.locator(".blocks-page > h1")).toHaveText("Blocks");
    await expect(page.locator(".block-entry")).toHaveCount(FEATURED.length);
    for (const slug of FEATURED) {
      await expect(page.locator(`.block-entry#${slug}`)).toHaveCount(1);
    }

    for (const category of CATEGORIES) {
      await expect(page.locator(`.blocks-browse a[href='/blocks/${category.slug}']`)).toHaveCount(1);
    }
    expect(errors).toEqual([]);
  });

  test("each category lists its blocks and every block opens full page", async ({ page }) => {
    test.setTimeout(180_000);
    const errors = watchErrors(page);

    for (const category of CATEGORIES) {
      await openBlocks(page, `/blocks/${category.slug}`);
      await expect(page.locator(".blocks-page > h1")).toHaveText(category.name);
      await expect(page.locator(".block-entry"), category.slug).toHaveCount(category.count);
      const hrefs = await page.locator(".block-entry .block-entry-link").evaluateAll((links) =>
        links.map((link) => link.getAttribute("href") ?? ""),
      );
      expect(hrefs.every((href) => href.startsWith(`/blocks/${category.slug}-`))).toBe(true);
    }

    // A few blocks open with their own full-page layout and no placeholder text.
    for (const slug of ["sidebar-01", "sidebar-07", "login-01", "signup-01", "dashboard-01"]) {
      await openBlocks(page, `/blocks/${slug}`);
      const standalone = page.locator(".blocks-standalone");
      await expect(standalone, slug).toBeVisible();
      await expect(standalone.getByText("Porting in progress"), slug).toHaveCount(0);
      await expect(standalone, slug).not.toHaveText("");
      // The block owns the viewport, like the upstream /view route.
      await expect(page.locator(".site-header"), slug).toBeHidden();
    }

    expect(errors).toEqual([]);
  });
});
