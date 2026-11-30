import { expect, test, type Page } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * The docs shell renders each example as an `<h3 class="docs-example-title">` followed by its
 * `.docs-example` Preview/Code card; the helper pairs the title with the card.
 */
function examplePreview(page: Page, title: string) {
  return page
    .locator(`h3.docs-example-title:text-is("${title}")`)
    .first()
    .locator("xpath=following-sibling::div[contains(@class,'docs-example')][1]");
}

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

    // The "Single" example is the direct calendar with the dropdown caption.
    const dropdownExample = examplePreview(page, "Single");
    const dropdownCalendar = dropdownExample.locator("[data-slot='calendar']").first();
    await expect(dropdownCalendar).toBeVisible();
    const selects = dropdownCalendar.locator("select");
    await expect(selects).toHaveCount(2);

    // The caption label and the selected option share formatMonthDropdown's text.
    const april = (await selects.first().locator("option").nth(3).textContent())?.trim();
    expect(april).toBeTruthy();
    await selects.first().selectOption("3");
    await expect(dropdownCalendar.locator(".cn-calendar-caption-label").first()).toHaveText(april!);

    await selects.nth(1).selectOption("2027");
    await expect(dropdownCalendar.locator(".cn-calendar-caption-label").nth(1)).toHaveText("2027");

    // Week numbers are ISO-8601 and consecutive down the rendered month.
    const weekExample = examplePreview(page, "Week Numbers");
    const weekCells = weekExample.locator("td.rdp-week_number");
    await expect(weekExample.locator("[data-slot='calendar']").first()).toHaveAttribute(
      "data-week-numbers",
      "true",
    );
    await expect(weekCells.first()).toHaveText(/^\d{1,2}$/);
    const weekNumbers = (await weekCells.allTextContents()).map((text) => Number(text.trim()));
    expect(weekNumbers.length).toBeGreaterThanOrEqual(4);
    for (let index = 1; index < weekNumbers.length; index++) {
      expect(weekNumbers[index]).toBe(weekNumbers[index - 1] + 1);
    }

    expect(errors).toEqual([]);
  });

  test("calendar range preview and disabled days", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "calendar", "calendar");

    const rangeExample = examplePreview(page, "Range");
    const rangeCalendar = rangeExample.locator("[data-slot='calendar']").first();
    const days = rangeCalendar.locator("button[data-day]");
    await expect(days.first()).toBeVisible();
    await days.nth(10).click();
    await expect(rangeCalendar.locator("button[data-range-start='true']")).toHaveCount(1);

    // Hovering a later day previews the middle of the pending range.
    await days.nth(16).hover();
    await expect(rangeCalendar.locator("button[data-range-middle='true']").first()).toBeVisible();

    const bookedExample = examplePreview(page, "Booked Dates");
    const bookedCalendar = bookedExample.locator("[data-slot='calendar']").first();
    const disabled = bookedCalendar.locator("button[aria-disabled='true']").first();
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

    // The ChartStyle contract: --color-desktop resolves to the configured --chart-1 token.
    const colors = await container.evaluate((element) => {
      const style = getComputedStyle(element);
      return {
        desktop: style.getPropertyValue("--color-desktop").trim(),
        chart1: style.getPropertyValue("--chart-1").trim(),
      };
    });
    expect(colors.desktop).toBeTruthy();
    expect(colors.desktop).toBe(colors.chart1);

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

    // Hovering the third band renders the HTML tooltip over that band. Recharts anchors the
    // category axis at the band and the value axis at the pointer, offset by 10 px and flipped
    // when the box would leave the plot.
    const band = svg.locator("rect[data-slot='chart-hover']").nth(2);
    const bandBox = await band.boundingBox();
    expect(bandBox).not.toBeNull();
    const pointer = {
      x: bandBox!.x + bandBox!.width / 2,
      y: bandBox!.y + bandBox!.height * 0.75,
    };
    await page.mouse.move(pointer.x, pointer.y);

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

    // The band is centered under the pointer (no flip on the third of six categories).
    expect(Math.abs(tooltipBox!.x - (pointer.x + 10))).toBeLessThanOrEqual(2);
    const below = Math.abs(tooltipBox!.y - (pointer.y + 10));
    const above = Math.abs(tooltipBox!.y + tooltipBox!.height - (pointer.y - 10));
    expect(Math.min(below, above)).toBeLessThanOrEqual(2);

    const legend = container.locator("[data-slot='chart-legend-content']").first();
    await expect(legend).toBeVisible();
    await expect(container.locator("[data-slot='chart-legend-item']")).toHaveCount(2);

    expect(errors).toEqual([]);
  });

  test("pie sectors hover and scale with the chart box", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "chart", "chart");

    const pieExample = examplePreview(page, "Pie Chart");
    const container = pieExample.locator("[data-slot='chart']").first();
    const sectors = container.locator("path[data-slot='chart-pie-sector']");
    await expect(sectors).toHaveCount(5);

    // The sector's bounding box also covers neighbouring slices; hover a point that actually hits
    // this path (a real pointer move, so the component's mouseover runs).
    await sectors.first().scrollIntoViewIfNeeded();
    const point = await sectors.first().evaluate((element) => {
      const rect = element.getBoundingClientRect();
      for (let y = rect.top + 4; y < rect.bottom - 4; y += 4) {
        for (let x = rect.left + 4; x < rect.right - 4; x += 4) {
          if (document.elementFromPoint(x, y) === element) return { x, y };
        }
      }
      return null;
    });
    expect(point).not.toBeNull();
    await page.mouse.move(point!.x, point!.y);
    await expect(sectors.first()).toHaveAttribute("data-active", "true");

    const tooltip = container.locator("[data-slot='chart-tooltip']").first();
    await expect(tooltip).toBeVisible();
    await expect(tooltip).toContainText("Chrome");
    await expect(tooltip).not.toContainText("Safari");

    // The doughnut's centre label is rendered inside the same SVG.
    await expect(container.locator("[data-slot='chart-pie-label']")).toContainText("1,125");

    // The pie box is square and scales with the container, not a fixed pixel size.
    const svg = container.locator("svg[data-slot='chart-pie-svg']");
    const pieBox = await svg.boundingBox();
    expect(pieBox).not.toBeNull();
    expect(pieBox!.width).toBeGreaterThan(100);
    expect(Math.abs(pieBox!.width - pieBox!.height)).toBeLessThanOrEqual(2);

    expect(errors).toEqual([]);
  });
});
