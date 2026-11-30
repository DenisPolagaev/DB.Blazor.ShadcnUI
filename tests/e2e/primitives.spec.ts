import { expect, test } from "@playwright/test";
import { firstPreviewBody, openDocs } from "./helpers";

/** Static primitives plus the feedback skeletons — markup, variants and the motion utilities. */
test.describe("primitives", () => {
  test("button renders the variant and size data attributes", async ({ page }) => {
    await openDocs(page, "button", "button");
    const body = firstPreviewBody(page);

    await expect(page.locator("[data-slot='button'][data-variant='secondary']").first()).toBeVisible();
    await expect(page.locator("[data-slot='button'][data-size='lg']").first()).toBeVisible();
    await expect(page.locator("[data-slot='button'][data-size='icon']").first()).toBeVisible();

    const primary = firstPreviewBody(page).locator("[data-slot='button']").first();
    const background = await primary.evaluate((element) => getComputedStyle(element).backgroundColor);
    expect(background).not.toBe("rgba(0, 0, 0, 0)");
  });

  test("badge, alert and card render their slots", async ({ page }) => {
    await openDocs(page, "badge", "badge");
    await expect(firstPreviewBody(page).locator("[data-slot='badge']").first()).toBeVisible();

    await openDocs(page, "alert", "alert");
    await expect(firstPreviewBody(page).locator("[data-slot='alert']").first()).toHaveAttribute("role", "alert");
    await expect(firstPreviewBody(page).locator("[data-slot='alert-title']").first()).toBeVisible();

    await openDocs(page, "card", "card");
    const card = firstPreviewBody(page).locator("[data-slot='card']").first();
    await expect(card).toBeVisible();
    await expect(card.locator("[data-slot='card-header']")).toBeVisible();
    await expect(card.locator("[data-slot='card-title']")).toBeVisible();
  });

  test("avatar shows the image or the fallback", async ({ page }) => {
    await openDocs(page, "avatar", "avatar");
    const avatar = firstPreviewBody(page).locator("[data-slot='avatar']").first();
    await expect(avatar).toBeVisible();
    expect(
      (await avatar.locator("[data-slot='avatar-image']").count()) +
        (await avatar.locator("[data-slot='avatar-fallback']").count()),
    ).toBeGreaterThan(0);
  });

  test("separator, progress and aspect ratio render their measures", async ({ page }) => {
    await openDocs(page, "separator", "separator");
    const separator = firstPreviewBody(page).locator("[data-slot='separator']").first();
    await expect(separator).toHaveAttribute("role", "none");

    await openDocs(page, "progress", "progress");
    const progress = firstPreviewBody(page).locator("[data-slot='progress']").first();
    await expect(progress).toHaveAttribute("aria-valuemin", "0");
    await expect(progress).toHaveAttribute("aria-valuemax", "100");
    const indicator = progress.locator("[data-slot='progress-indicator']");
    const transform = await indicator.evaluate((element) => (element as HTMLElement).style.transform);
    expect(transform).toContain("translateX");

    await openDocs(page, "aspect-ratio", "aspect-ratio");
    const ratio = firstPreviewBody(page).locator("[data-slot='aspect-ratio']").first();
    const aspect = await ratio.evaluate((element) => getComputedStyle(element).aspectRatio);
    expect(aspect).not.toBe("auto");
  });

  test("skeleton pulses and spinner rotates", async ({ page }) => {
    await openDocs(page, "skeleton", "skeleton");
    const skeletonAnimation = await firstPreviewBody(page)
      .locator("[data-slot='skeleton']")
      .first()
      .evaluate((element) => getComputedStyle(element).animationName);
    expect(skeletonAnimation).not.toBe("none");

    await openDocs(page, "spinner", "spinner");
    const spinnerAnimation = await firstPreviewBody(page)
      .locator("[data-slot='spinner']")
      .first()
      .evaluate((element) => getComputedStyle(element).animationName);
    expect(spinnerAnimation).not.toBe("none");
    await expect(firstPreviewBody(page).locator("[data-slot='spinner']").first()).toHaveAttribute("role", "status");
  });

  test("kbd and label keep their semantic elements", async ({ page }) => {
    await openDocs(page, "kbd", "kbd");
    await expect(firstPreviewBody(page).locator("kbd[data-slot='kbd']").first()).toBeVisible();

    await openDocs(page, "label", "label");
    const label = firstPreviewBody(page).locator("label[data-slot='label']").first();
    await expect(label).toBeVisible();
    await expect(label).toHaveAttribute("for", /.+/);
  });

  test("item, empty and button group compose their slots", async ({ page }) => {
    await openDocs(page, "item", "item");
    await expect(firstPreviewBody(page).locator("[data-slot='item']").first()).toBeVisible();

    await openDocs(page, "empty", "empty");
    await expect(firstPreviewBody(page).locator("[data-slot='empty']").first()).toBeVisible();

    await openDocs(page, "button-group", "button-group");
    const group = firstPreviewBody(page).locator("[data-slot='button-group']").first();
    await expect(group).toHaveAttribute("role", "group");
    await expect(group.locator("[data-slot='button']").first()).toBeVisible();
  });

  test("typography page composes the upstream utility classes", async ({ page }) => {
    const response = await page.goto("/docs/components/typography", { waitUntil: "domcontentloaded" });
    expect(response?.status()).toBeLessThan(400);
    const h1 = page.locator("h1").filter({ hasText: "Taxing Laughter" }).first();
    await expect(h1).toBeVisible();
    await expect(h1).toHaveClass(/text-4xl/);
    await expect(h1).toHaveClass(/font-extrabold/);
  });

  test("kbd group and avatar group count render on their pages", async ({ page }) => {
    await openDocs(page, "kbd", "kbd");
    await expect(page.locator("[data-slot='kbd-group']").first()).toBeVisible();

    await openDocs(page, "avatar", "avatar");
    await expect(page.locator("[data-slot='avatar-group']").first()).toBeVisible();
  });
});

/**
 * The reduced-motion guard stops decoration, but a spinner is the only sign that work is still
 * running: freezing it reads as a broken control. The spinner keeps turning (slower), while
 * pulse/shimmer and the enter/exit animations stay suppressed.
 */
test.describe("reduced motion", () => {
  test.use({ reducedMotion: "reduce" });

  test("the spinner keeps turning while decorative motion stops", async ({ page }) => {
    await openDocs(page, "spinner", "spinner");
    const spinner = firstPreviewBody(page).locator("[data-slot='spinner']").first();

    const before = await spinner.evaluate((element) => getComputedStyle(element).transform);
    await page.waitForTimeout(250);
    const after = await spinner.evaluate((element) => getComputedStyle(element).transform);
    expect(after).not.toBe(before);

    const spinnerStyle = await spinner.evaluate((element) => {
      const style = getComputedStyle(element);
      return { duration: style.animationDuration, iterations: style.animationIterationCount };
    });
    expect(Number.parseFloat(spinnerStyle.duration)).toBeGreaterThan(0.1);
    expect(spinnerStyle.iterations).toBe("infinite");

    await openDocs(page, "skeleton", "skeleton");
    const skeleton = firstPreviewBody(page).locator("[data-slot='skeleton']").first();
    expect(await skeleton.evaluate((element) => getComputedStyle(element).animationIterationCount)).toBe("1");
  });
});
