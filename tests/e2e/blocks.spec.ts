import { expect, test, type Page } from "@playwright/test";
import { hrefSuffix, waitForBlazor, watchErrors } from "./helpers";

const GROUPS = [
  { slug: "sidebar", name: "Sidebar", count: 16 },
  { slug: "login", name: "Login", count: 5 },
  { slug: "signup", name: "Signup", count: 5 },
  { slug: "dashboard", name: "Dashboard", count: 1 },
  { slug: "marketing-hero", name: "Hero & CTA", count: 7 },
  { slug: "marketing-features", name: "Features & Stats", count: 13 },
  { slug: "marketing-pricing", name: "Pricing, FAQ & Testimonials", count: 5 },
  { slug: "marketing-shell", name: "Header, Footer & Content", count: 5 },
  { slug: "metrics", name: "Metrics", count: 15 },
  { slug: "forms", name: "Forms", count: 5 },
  { slug: "onboarding", name: "Onboarding", count: 7 },
  { slug: "theme-previews", name: "Theme Previews", count: 3 },
] as const;

const TOTAL_BLOCKS = GROUPS.reduce((total, group) => total + group.count, 0);

async function openBlocks(page: Page, path: string): Promise<void> {
  const response = await page.goto(path, { waitUntil: "domcontentloaded" });
  expect(response?.status(), path).toBeLessThan(400);
  await expect(page.locator(".blocks-page > h1, .blocks-standalone")).toBeVisible({ timeout: 20_000 });
  await waitForBlazor(page);
}

test.describe("blocks section", () => {
  test("the index groups every block and renders it with the example viewer", async ({ page }) => {
    const errors = watchErrors(page);
    await openBlocks(page, "/blocks");

    await expect(page.locator(".site-nav a" + hrefSuffix("/blocks"))).toHaveText("Blocks");
    await expect(page.locator(".blocks-page > h1")).toHaveText("Blocks");
    await expect(page.locator(".blocks-index .blocks-group")).toHaveCount(12);
    await expect(page.locator(".blocks-index .block-viewer")).toHaveCount(TOTAL_BLOCKS);
    await expect(page.locator(".blocks-index h2.docs-h2", { hasText: "Sidebar" })).toBeVisible();

    // Each entry is the upstream viewer, not a bare page: preview and code tabs over a live iframe.
    const viewer = page.locator("#sidebar-01.block-viewer");
    await expect(viewer).toHaveCount(1);
    await expect(viewer.getByRole("tab", { name: "Preview" })).toHaveAttribute("aria-selected", "true");
    await expect(viewer.getByRole("tab", { name: "Code" })).toHaveAttribute("aria-selected", "false");
    await expect(viewer.locator("iframe")).toHaveAttribute("src", /(?:^|\/)blocks\/sidebar-01/);
    await expect(viewer.locator(".block-viewer-command")).toContainText("npx shadcn add sidebar-01");

    // The left navigation opens a page per group, the way the docs navigation opens components.
    await expect(page.locator(".docs-sidebar")).toBeVisible();
    for (const group of GROUPS) {
      await expect(page.locator(".docs-sidebar a" + hrefSuffix(`/blocks/${group.slug}`))).toHaveCount(1);
    }

    expect(errors).toEqual([]);
  });

  test("the left navigation opens a group page with all its examples", async ({ page }) => {
    const errors = watchErrors(page);
    await openBlocks(page, "/blocks");

    await page.locator(".docs-sidebar a" + hrefSuffix("/blocks/login")).click();
    await expect(page).toHaveURL(/\/blocks\/login$/);
    await expect(page.locator(".blocks-page > h1")).toHaveText("Login");
    await expect(page.locator(".blocks-page .block-viewer")).toHaveCount(5);
    await expect(page.locator("#login-01.block-viewer")).toBeVisible();
    await expect(page.locator(".docs-sidebar a" + hrefSuffix("/blocks/login"))).toHaveClass(/is-active/);
    expect(errors).toEqual([]);
  });

  test("the blocks index filters the examples by search", async ({ page }) => {
    const errors = watchErrors(page);
    await openBlocks(page, "/blocks");

    const viewers = page.locator(".blocks-index .block-viewer");

    // The blocks page hydrates after the markup arrives; poll until the input is wired rather than
    // assuming the first `fill` lands after the renderer attached its listeners.
    await expect
      .poll(
        async () => {
          await page.locator("#blocks-search").fill("login");
          return viewers.count();
        },
        { timeout: 20_000 },
      )
      .toBe(5);

    await expect(page.locator("#login-01.block-viewer")).toHaveCount(1);
    await expect(page.locator(".blocks-index .docs-group-count").first()).toHaveText("5");

    // Keep filling until the renderer has committed the query: a fill that lands while the previous
    // render is in flight can be overwritten by the bound value.
    await expect
      .poll(
        async () => {
          await page.locator("#blocks-search").fill("zzz");
          return viewers.count();
        },
        { timeout: 20_000 },
      )
      .toBe(0);
    await expect(page.locator(".blocks-index .docs-empty")).toBeVisible();

    await expect
      .poll(
        async () => {
          await page.locator("#blocks-search").fill("");
          return viewers.count();
        },
        { timeout: 20_000 },
      )
      .toBe(TOTAL_BLOCKS);
    expect(errors).toEqual([]);
  });

  test("each group page lists its blocks and every block opens full page", async ({ page }) => {
    test.setTimeout(180_000);
    const errors = watchErrors(page);

    for (const group of GROUPS) {
      await openBlocks(page, `/blocks/${group.slug}`);
      await expect(page.locator(".blocks-page > h1")).toHaveText(group.name);
      await expect(page.locator(".block-viewer"), group.slug).toHaveCount(group.count);
      const srcs = await page.locator(".block-viewer iframe").evaluateAll((frames) =>
        frames.map((frame) => frame.getAttribute("src") ?? ""),
      );
      expect(srcs.every((src) => /(?:^|\/)blocks\//.test(src))).toBe(true);
    }

    for (const slug of ["sidebar-01", "sidebar-07", "login-01", "signup-01", "dashboard-01", "hero-01", "metrics-09", "form-layout-01", "onboarding-01"]) {
      await openBlocks(page, `/blocks/${slug}`);
      const standalone = page.locator(".blocks-standalone");
      await expect(standalone, slug).toBeVisible();
      await expect(standalone.getByText("Porting in progress"), slug).toHaveCount(0);
      await expect(page.locator(".site-header"), slug).toBeHidden();
    }

    expect(errors).toEqual([]);
  });

  test("previews load lazily as they approach the viewport", async ({ page }) => {
    const errors = watchErrors(page);
    await openBlocks(page, "/blocks");

    const frames = page.locator(".blocks-index iframe");
    await expect
      .poll(async () => frames.count(), { timeout: 20_000 })
      .toBeGreaterThan(0);
    const initial = await frames.count();
    expect(initial, "the gallery must not boot all 87 Blazor apps at once").toBeLessThan(10);
    await expect(page.locator("#sidebar-01 .block-viewer-iframe")).toHaveCount(1);

    await page.evaluate(() => window.scrollTo(0, 4200));
    await expect.poll(async () => page.locator("#sidebar-05 .block-viewer-iframe").count(), { timeout: 20_000 })
      .toBe(1);
    await expect.poll(async () => page.locator("#sidebar-01 .block-viewer-iframe").count(), { timeout: 20_000 })
      .toBe(0);
    expect(errors).toEqual([]);
  });

  test("the marketing, metrics, form and onboarding blocks render their content", async ({ page }) => {
    const errors = watchErrors(page);

    const cases = [
      { slug: "hero-01", text: "This is the start of something new" },
      { slug: "metrics-09", text: "Requests" },
      { slug: "form-layout-01", text: "Register to workspace" },
      { slug: "onboarding-01", text: "Get started with Acme" },
    ];

    for (const entry of cases) {
      await openBlocks(page, `/blocks/${entry.slug}`);
      const block = page.locator(".blocks-standalone");
      await expect(block.getByText(entry.text, { exact: false }).first(), entry.slug).toBeVisible({ timeout: 20_000 });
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
