import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * The browser half of the Calendar/Chart gap closure: DayPicker's keyboard and dropdown caption
 * behaviour, the modifier pipeline's rendered attributes, and Recharts' ResponsiveContainer /
 * tooltip / sector behaviour on the real docs pages.
 */
test.describe("calendar and chart gaps", () => {
  test("calendar day selection, roving keyboard focus and dropdown caption", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "calendar", "calendar");

    const calendar = firstPreviewBody(page).locator("[data-slot='calendar']").first();
    await expect(calendar).toBeVisible();
    await expect(calendar).toHaveAttribute("data-mode", "single");

    const days = calendar.locator("button[data-day]");
    await expect(days.first()).toBeVisible();
    await days.nth(10).click();
    await expect(calendar.locator("button[data-selected-single='true']")).toHaveCount(1);

    // The roving tab stop follows the arrow keys through the rendered grid.
    const focused = calendar.locator("button[data-day][tabindex='0']");
    await expect(focused).toHaveCount(1);
    const before = await focused.getAttribute("data-day");
    await focused.focus();
    await page.keyboard.press("ArrowRight");
    await expect
      .poll(async () => calendar.locator("button[data-day][tabindex='0']").getAttribute("data-day"))
      .not.toBe(before);

    const dropdownExample = example(page, "Month and Year Dropdown");
    await expect(dropdownExample).toBeVisible();
    const selects = dropdownExample.locator("select");
    await expect(selects).toHaveCount(2);
    await expect(dropdownExample.locator(".cn-calendar-caption-label").first()).toHaveText("Jun");

    await selects.first().selectOption("3");
    await expect(dropdownExample.locator(".cn-calendar-caption-label").first()).toHaveText("Apr");
    // April 2025 starts on Tuesday, so the grid opens on 30 March in every culture.
    await expect(dropdownExample.locator("button[data-day]").first()).toHaveAttribute("data-day", /30/);

    await selects.nth(1).selectOption("2026");
    await expect(dropdownExample.locator(".cn-calendar-caption-label").nth(1)).toHaveText("2026");

    // Week numbers are ISO-8601 and Monday-first in this demo.
    const weekExample = example(page, "Week Numbers");
    await expect(weekExample.locator("td.rdp-week_number").first()).toHaveText("1");
    await expect(weekExample.locator("td.rdp-week_number")).toHaveCount(5);

    expect(errors).toEqual([]);
  });

  test("calendar range preview and disabled days", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "calendar", "calendar");

    const rangeExample = example(page, "Range");
    const days = rangeExample.locator("button[data-day]");
    await days.nth(10).click();
    await expect(rangeExample.locator("button[data-range-start='true']")).toHaveCount(1);

    // Hovering a later day previews the middle of the pending range.
    await days.nth(16).hover();
    await expect(rangeExample.locator("button[data-range-middle='true']").first()).toBeVisible();

    const disabledExample = example(page, "Disabled Days");
    const disabled = disabledExample.locator("button[aria-disabled='true']").first();
    await expect(disabled).toBeVisible();
    await expect(disabled).toHaveAttribute("disabled", "");

    expect(errors).toEqual([]);
  });

  test("chart follows its container box and keeps the tooltip overlay inside it", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "chart", "chart");

    const body = firstPreviewBody(page);
    const container = body.locator("[data-slot='chart']").first();
    const svg = container.locator("svg[data-slot='chart-svg']");
    await expect(container).toBeVisible();
    await expect(svg).toBeVisible();

    // The container's style block still defines the config contract.
    await expect(container.locator("style")).toContainText("--color-desktop");

    const initialViewBox = await svg.getAttribute("viewBox");
    expect(initialViewBox).toBeTruthy();

    await page.setViewportSize({ width: 1080, height: 900 });
    await expect
      .poll(async () => svg.getAttribute("viewBox"), { timeout: 10_000 })
      .not.toBe(initialViewBox);

    const containerBox = await container.boundingBox();
    const svgBox = await svg.boundingBox();
    expect(containerBox).not.toBeNull();
    expect(svgBox).not.toBeNull();
    expect(Math.abs(svgBox!.width - containerBox!.width)).toBeLessThanOrEqual(2);

    // Hovering the third band renders the HTML tooltip over that band.
    await svg.locator("rect[data-slot='chart-hover']").nth(2).hover();
    const tooltip = container.locator("[data-slot='chart-tooltip']").first();
    await expect(tooltip).toBeVisible();
    await expect(tooltip).toContainText("March");
    await expect(tooltip).toContainText("Desktop");

    const tooltipBox = await tooltip.boundingBox();
    expect(tooltipBox).not.toBeNull();
    expect(tooltipBox!.x).toBeGreaterThanOrEqual(containerBox!.x - 1);
    expect(tooltipBox!.x + tooltipBox!.width).toBeLessThanOrEqual(
      containerBox!.x + containerBox!.width + 1,
    );

    const legend = container.locator("[data-slot='chart-legend-content']").first();
    await expect(legend).toBeVisible();
    await expect(container.locator("[data-slot='chart-legend-item']")).toHaveCount(2);

    expect(errors).toEqual([]);
  });

  test("pie sectors hover and scale with the chart box", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "chart", "chart");

    const pieExample = example(page, "Pie");
    const container = pieExample.locator("[data-slot='chart']").first();
    const sectors = container.locator("path[data-slot='chart-pie-sector']");
    await expect(sectors).toHaveCount(5);

    await sectors.first().hover();
    await expect(sectors.first()).toHaveAttribute("data-active", "true");

    const tooltip = container.locator("[data-slot='chart-tooltip']").first();
    await expect(tooltip).toBeVisible();
    await expect(tooltip).toContainText("Chrome");
    await expect(tooltip).not.toContainText("Safari");

    // The pie box is square and scales with the container, not a fixed pixel size.
    const svg = container.locator("svg[data-slot='chart-pie-svg']");
    const pieBox = await svg.boundingBox();
    expect(pieBox).not.toBeNull();
    expect(pieBox!.width).toBeGreaterThan(100);
    expect(Math.abs(pieBox!.width - pieBox!.height)).toBeLessThanOrEqual(2);

    expect(errors).toEqual([]);
  });
});
