import { expect, test, type Page } from "@playwright/test";
import { waitForBlazor, watchErrors } from "./helpers";

const CATEGORIES = [
  { slug: "sidebar", name: "Sidebar", count: 16 },
  { slug: "login", name: "Login", count: 5 },
  { slug: "signup", name: "Signup", count: 5 },
] as const;

const FEATURED = ["dashboard-01", "sidebar-07", "sidebar-03", "login-03", "login-04"] as const;

async function openBlocks(page: Page, path: string): Promise<void> {
  const response = await page.goto(path, { waitUntil: "domcontentloaded" });
  expect(response?.status(), path).toBeLessThan(400);
  await expect(page.locator(".blocks-page > h1, .blocks-standalone")).toBeVisible({ timeout: 20_000 });
  await waitForBlazor(page);
}

test.describe("blocks section", () => {
  test("the header links to the blocks index and the featured blocks use the upstream viewer", async ({ page }) => {
    const errors = watchErrors(page);
    await openBlocks(page, "/blocks");

    await expect(page.locator(".site-nav a[href='/blocks']")).toHaveText("Blocks");
    await expect(page.locator(".blocks-page > h1")).toHaveText("Blocks");
    await expect(page.locator(".block-viewer")).toHaveCount(FEATURED.length);

    for (const slug of FEATURED) {
      const viewer = page.locator(`#${slug}.block-viewer`);
      await expect(viewer).toHaveCount(1);
      await expect(viewer.getByRole("tab", { name: "Preview" })).toHaveAttribute("aria-selected", "true");
      await expect(viewer.getByRole("tab", { name: "Code" })).toHaveAttribute("aria-selected", "false");
      await expect(viewer.locator("iframe")).toHaveAttribute("src", new RegExp(`/blocks/${slug}`));
      await expect(viewer.locator(".block-viewer-command")).toContainText(`npx shadcn add ${slug}`);
      await expect(viewer.locator(".block-viewer-icon[target='_blank']")).toHaveAttribute("href", `/blocks/${slug}`);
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
      await expect(page.locator(".block-viewer"), category.slug).toHaveCount(category.count);
      const srcs = await page.locator(".block-viewer iframe").evaluateAll((frames) =>
        frames.map((frame) => frame.getAttribute("src") ?? ""),
      );
      expect(srcs.every((src) => src.startsWith(`/blocks/${category.slug}-`))).toBe(true);
    }

    for (const slug of ["sidebar-01", "sidebar-07", "login-01", "signup-01", "dashboard-01"]) {
      await openBlocks(page, `/blocks/${slug}`);
      const standalone = page.locator(".blocks-standalone");
      await expect(standalone, slug).toBeVisible();
      await expect(standalone.getByText("Porting in progress"), slug).toHaveCount(0);
      await expect(page.locator(".site-header"), slug).toBeHidden();
    }

    expect(errors).toEqual([]);
  });

  test("the preview is live, resizable and switches to the file code view", async ({ page }) => {
    test.setTimeout(180_000);
    const errors = watchErrors(page);

    // A live iframe: typing into the login form inside the block works.
    await openBlocks(page, "/blocks/login");
    const viewer = page.locator("#login-01.block-viewer");
    const frame = page.frameLocator("#login-01.block-viewer iframe");
    await expect(frame.locator("[data-slot='card']")).toBeVisible({ timeout: 20_000 });
    const email = frame.locator("input[type='email']");
    await expect(email).toBeVisible();
    // The iframe boots its own Blazor runtime; wait for it, then retry the fill in case the first
    // one raced the hydration re-render.
    await expect
      .poll(() => email.evaluate(() => !!(window as unknown as { Blazor?: { _internal?: unknown } }).Blazor?._internal), {
        timeout: 20_000,
      })
      .toBe(true);
    for (let attempt = 0; attempt < 20; attempt++) {
      await email.fill("ada@example.com");
      if ((await email.inputValue()) === "ada@example.com") break;
      await page.waitForTimeout(150);
    }
    await expect(email).toHaveValue("ada@example.com");

    // Device widths mirror upstream's 100% / 60% / 30% panels.
    await viewer.getByRole("button", { name: "Tablet" }).click();
    await expect(viewer.locator(".block-viewer-frame")).toHaveAttribute("style", /width:60%/);
    await viewer.getByRole("button", { name: "Mobile" }).click();
    await expect(viewer.locator(".block-viewer-frame")).toHaveAttribute("style", /width:30%/);

    // Refresh recreates the iframe (the upstream iframe key).
    const firstSrc = await viewer.locator("iframe").getAttribute("src");
    await viewer.getByRole("button", { name: "Refresh Preview" }).click();
    await expect
      .poll(async () => viewer.locator("iframe").getAttribute("src"))
      .not.toBe(firstSrc);

    // The Code tab shows the ported files and their highlighted source.
    await viewer.getByRole("tab", { name: "Code" }).click();
    await expect(viewer.locator(".block-viewer-file")).not.toHaveCount(0);
    await expect(viewer.locator(".block-viewer-file").first()).toHaveClass(/is-active/);
    const pre = viewer.locator("pre[data-slot='code-block-content']");
    await expect(pre).toBeVisible();
    await expect(pre).toHaveAttribute("data-highlighted", "true", { timeout: 20_000 });
    expect((await pre.innerText()).length).toBeGreaterThan(0);

    // Switching files swaps the source.
    const fileCount = await viewer.locator(".block-viewer-file").count();
    if (fileCount > 1) {
      const before = await pre.innerText();
      await viewer.locator(".block-viewer-file").nth(1).click();
      await expect.poll(async () => pre.innerText()).not.toBe(before);
    }

    await viewer.getByRole("tab", { name: "Preview" }).click();
    await expect(viewer.locator("iframe")).toBeVisible();

    expect(errors).toEqual([]);
  });
});
