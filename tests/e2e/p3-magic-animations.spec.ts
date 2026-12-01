import { expect, test, type Page } from "@playwright/test";
import { computedStyle, firstPreviewBody, openDocs, watchErrors } from "./helpers";

/** The n-th example card, matched by the `h3` title that precedes it in the docs shell. */
function examplePreview(page: Page, title: string) {
  return page
    .locator(`h3.docs-example-title:text-is("${title}")`)
    .first()
    .locator("xpath=following-sibling::div[contains(@class,'docs-example')][1]");
}

test.describe("magic ui animations", () => {
  test("marquee repeats its content and honours reverse, vertical and fade", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "marquee", "marquee");

    const root = firstPreviewBody(page).locator("[data-slot='marquee']").first();
    await expect(root).toHaveAttribute("role", "region");
    await expect(root).toHaveAttribute("aria-label", "Customer logos");
    await expect(root).toHaveAttribute("data-orientation", "horizontal");
    await expect(root).toHaveAttribute("data-reverse", "false");

    const tracks = root.locator("[data-slot='marquee-track']");
    await expect(tracks).toHaveCount(2);
    await expect(tracks.nth(1)).toHaveAttribute("aria-hidden", "true");
    await expect(tracks.first()).toHaveCSS("animation-name", "cn-marquee");
    await expect(tracks.first()).toHaveCSS("animation-duration", "24s");
    await expect(tracks.first()).toHaveCSS("animation-timing-function", "linear");

    const reverse = examplePreview(page, "Reverse and Pause on Hover").locator("[data-slot='marquee']").first();
    await expect(reverse).toHaveAttribute("data-reverse", "true");
    await expect(reverse).toHaveAttribute("data-pause-on-hover", "true");

    const vertical = examplePreview(page, "Vertical").locator("[data-slot='marquee']").first();
    await expect(vertical).toHaveAttribute("data-orientation", "vertical");
    await expect(vertical.locator("[data-slot='marquee-track']").first()).toHaveCSS(
      "animation-name",
      "cn-marquee-vertical",
    );

    const fade = examplePreview(page, "Fade").locator("[data-slot='marquee']").first();
    await expect(fade).toHaveAttribute("style", /mask-image: linear-gradient\(to right/);

    await page.emulateMedia({ reducedMotion: "reduce" });
    await expect(root.locator("[data-slot='marquee-track']").first()).toHaveCSS("animation-name", "none");

    expect(errors).toEqual([]);
  });

  test("number ticker animates to the accessible final value", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "number-ticker", "number-ticker");

    const tickers = firstPreviewBody(page).locator("[data-slot='number-ticker']");
    const revenue = tickers.nth(0);
    await expect(revenue).toHaveAttribute("aria-label", "$128,450");
    await expect(revenue).toHaveAttribute("data-value", "128450");
    await expect(revenue.locator("[data-slot='number-ticker-value']")).toHaveText("128,450", {
      timeout: 15_000,
    });
    await expect(revenue).toHaveAttribute("data-state", "done", { timeout: 15_000 });

    const adoption = tickers.nth(1);
    await expect(adoption).toHaveAttribute("aria-label", "86.4%");
    await expect(adoption.locator("[data-slot='number-ticker-value']")).toHaveText("86.4", {
      timeout: 15_000,
    });

    const decimals = examplePreview(page, "Decimal Places").locator("[data-slot='number-ticker']").first();
    await decimals.scrollIntoViewIfNeeded();
    await expect(decimals).toHaveAttribute("aria-label", "1,234.57");
    await expect(decimals.locator("[data-slot='number-ticker-value']")).toHaveText("1,234.57", {
      timeout: 15_000,
    });

    const down = examplePreview(page, "Count Down").locator("[data-slot='number-ticker']").first();
    await down.scrollIntoViewIfNeeded();
    await expect(down).toHaveAttribute("data-value", "0");
    await expect(down.locator("[data-slot='number-ticker-value']")).toHaveText("0", { timeout: 15_000 });

    expect(errors).toEqual([]);
  });

  test("confetti fires a burst and reports completion", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "confetti", "confetti");

    const root = firstPreviewBody(page).locator("[data-slot='confetti']").first();
    const canvas = root.locator("canvas[data-slot='confetti-canvas']");
    await expect(canvas).toBeVisible();
    await expect(root).toHaveAttribute("data-completed-runs", "0");

    await firstPreviewBody(page).getByRole("button", { name: "Celebrate" }).click();
    await expect(canvas).toHaveAttribute("data-state", "firing");

    await expect
      .poll(async () => canvas.evaluate((element: HTMLCanvasElement) => element.toDataURL().length), {
        timeout: 5_000,
      })
      .toBeGreaterThan(2_000);

    await expect(root).toHaveAttribute("data-completed-runs", "1", { timeout: 20_000 });
    await expect(canvas).toHaveAttribute("data-state", "idle");
    await expect(firstPreviewBody(page)).toContainText("Bursts completed: 1");

    const shapes = examplePreview(page, "Shapes").locator("[data-slot='confetti']").first();
    await examplePreview(page, "Shapes").getByRole("button", { name: "Fire stars" }).click();
    await expect(shapes).toHaveAttribute("data-completed-runs", "1", { timeout: 20_000 });

    expect(errors).toEqual([]);
  });

  test("background patterns render grid, dots, retro, meteors and a pointer grid", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "background-pattern", "background-pattern");

    const grid = firstPreviewBody(page).locator("[data-slot='background-pattern']").first();
    await expect(grid).toHaveAttribute("data-pattern", "grid");
    await expect(grid.locator("[data-slot='background-pattern-layer']")).toHaveAttribute("aria-hidden", "true");
    await expect(grid.locator("[data-slot='background-pattern-layer']")).toHaveAttribute("style", /mask-image/);
    expect(await computedStyle(page, "[data-slot='background-pattern-grid']", "background-image")).toContain(
      "linear-gradient",
    );
    await expect(firstPreviewBody(page)).toContainText("Build faster");

    const dots = examplePreview(page, "Dots").locator("[data-slot='background-pattern']").first();
    await expect(dots).toHaveAttribute("data-pattern", "dots");
    expect(await computedStyle(page, "[data-slot='background-pattern-dots']", "background-image")).toContain(
      "radial-gradient",
    );

    const retro = examplePreview(page, "Retro Grid").locator("[data-slot='background-pattern']").first();
    await expect(retro).toHaveAttribute("data-pattern", "retro-grid");
    await expect(retro.locator(".cn-bg-retro-grid")).toHaveCSS("animation-name", "cn-bg-retro");
    await expect(retro.locator(".cn-bg-retro-tilt")).toHaveAttribute("style", /--dp-bg-tilt: 65deg/);
    await expect(retro.locator(".cn-bg-retro-tilt")).toHaveCSS("transform", /matrix/);

    const meteors = examplePreview(page, "Meteors").locator("[data-slot='background-pattern']").first();
    await expect(meteors.locator(".cn-bg-meteor")).toHaveCount(24);
    await expect(meteors.locator(".cn-bg-meteor").first()).toHaveCSS("animation-name", "cn-bg-meteor");

    const interactive = examplePreview(page, "Interactive Grid").locator("[data-slot='background-pattern']").first();
    const squares = interactive.locator("[data-grid-index]");
    await expect(squares).toHaveCount(160);
    await interactive.scrollIntoViewIfNeeded();

    const box = await interactive.locator("svg[data-slot='background-pattern-interactive']").boundingBox();
    expect(box).not.toBeNull();
    await page.mouse.move(box!.x + box!.width * 0.2, box!.y + box!.height * 0.3);
    await expect(interactive.locator("[data-grid-index][data-active='true']")).toHaveCount(1);

    await page.mouse.move(box!.x - 40, box!.y - 40);
    await expect(interactive.locator("[data-grid-index][data-active='true']")).toHaveCount(0);

    expect(errors).toEqual([]);
  });
});
