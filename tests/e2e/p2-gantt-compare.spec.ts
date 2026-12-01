import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

test.describe("gantt and compare slider", () => {
  test("gantt renders the month task list, bars and dependency arrows", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "gantt", "gantt");

    const root = firstPreviewBody(page).locator("[data-slot='gantt']").first();
    await expect(root).toHaveAttribute("data-view", "month");
    await expect(root.locator("[data-slot='gantt-title']")).toContainText("December 2026");
    await expect(root.locator("[data-slot='gantt-task']")).toHaveCount(6);
    await expect(root.locator("[data-slot='gantt-group-row']")).toHaveCount(2);
    await expect(root.locator("[data-slot='gantt-bar']")).toHaveCount(6);
    await expect(root.locator("[data-slot='gantt-dependency']")).toHaveCount(5);
    await expect(root.locator("[data-slot='gantt-bar'][data-task-id='launch']")).toHaveAttribute(
      "data-milestone",
      "true",
    );
    await expect(root.locator("[data-slot='gantt-bar'][data-task-id='research']")).toContainText(
      "Research",
    );

    expect(errors).toEqual([]);
  });

  test("gantt switches between the week and day scales", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "gantt", "gantt");

    const root = firstPreviewBody(page).locator("[data-slot='gantt']").first();
    await root.locator("[data-slot='gantt-view-option'][data-view='week']").click();
    await expect(root).toHaveAttribute("data-view", "week");
    await expect(root.locator("[data-slot='gantt-header-unit']")).toHaveCount(7);
    await expect(root.locator("[data-slot='gantt-bar']")).toHaveCount(3);

    await root.locator("[data-slot='gantt-view-option'][data-view='day']").click();
    await expect(root).toHaveAttribute("data-view", "day");
    await expect(root.locator("[data-slot='gantt-header-unit']")).toHaveCount(24);
    await expect(root.locator("[data-slot='gantt-header-unit'][data-hour='00']")).toBeVisible();

    expect(errors).toEqual([]);
  });

  test("gantt drags a bar by one day and reports the final range", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "gantt", "gantt");

    const week = example(page, "Week").locator("[data-slot='gantt']").first();
    const bar = week.locator("[data-slot='gantt-bar'][data-task-id='review']");
    await expect(bar).toHaveAttribute("data-start", "2026-12-15");
    await expect(bar).toHaveAttribute("data-end", "2026-12-17");

    const track = week.locator("[data-slot='gantt-track']").first();
    await bar.scrollIntoViewIfNeeded();
    const trackBox = await track.boundingBox();
    const barBox = await bar.boundingBox();
    expect(trackBox).not.toBeNull();
    expect(barBox).not.toBeNull();

    const dayWidth = trackBox!.width / 7;
    const centerX = barBox!.x + barBox!.width / 2;
    const centerY = barBox!.y + barBox!.height / 2;
    await page.mouse.move(centerX, centerY);
    await page.mouse.down();
    await page.mouse.move(centerX + dayWidth, centerY, { steps: 8 });
    await page.mouse.up();

    await expect(bar).toHaveAttribute("data-start", "2026-12-16");
    await expect(bar).toHaveAttribute("data-end", "2026-12-18");
    expect(errors).toEqual([]);
  });

  test("compare slider uses the keyboard and clips the before layer", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "compare-slider", "compare-slider");

    const root = firstPreviewBody(page).locator("[data-slot='compare-slider']").first();
    await expect(root).toHaveAttribute("aria-valuenow", "50");
    await expect(root.locator("[data-slot='compare-slider-label'][data-side='before']")).toHaveText(
      "Before",
    );

    await root.focus();
    await page.keyboard.press("End");
    await expect(root).toHaveAttribute("aria-valuenow", "100");
    // At the end the before layer covers the whole box and the after layer is fully clipped.
    await expect(root.locator("[data-slot='compare-slider-before']")).toHaveAttribute(
      "style",
      /clip-path: inset\(0 0% 0 0\)/,
    );
    await expect(root.locator("[data-slot='compare-slider-after']")).toHaveAttribute(
      "style",
      /clip-path: inset\(0 0 0 100%\)/,
    );

    await page.keyboard.press("Home");
    await expect(root).toHaveAttribute("aria-valuenow", "0");
    await expect(root.locator("[data-slot='compare-slider-before']")).toHaveAttribute(
      "style",
      /clip-path: inset\(0 100% 0 0\)/,
    );

    expect(errors).toEqual([]);
  });

  test("vertical compare slider moves the handle upward with the arrow keys", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "compare-slider", "compare-slider");

    const vertical = example(page, "Vertical").locator("[data-slot='compare-slider']").first();
    await expect(vertical).toHaveAttribute("data-orientation", "vertical");
    await expect(vertical).toHaveAttribute("aria-valuenow", "50");

    await vertical.focus();
    await page.keyboard.press("ArrowUp");
    await expect(vertical).toHaveAttribute("aria-valuenow", "45");
    await expect(vertical.locator("[data-slot='compare-slider-handle']")).toHaveAttribute(
      "style",
      /top: 45%/,
    );
    await expect(vertical.locator("[data-slot='compare-slider-before']")).toHaveAttribute(
      "style",
      /clip-path: inset\(0 0 55% 0\)/,
    );

    expect(errors).toEqual([]);
  });
});
