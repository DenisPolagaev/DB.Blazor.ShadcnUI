import { expect, test } from "@playwright/test";
import { openDocs, watchErrors } from "./helpers";

/**
 * P3 #34: Kibo's ContributionGraph. The graph is pure markup, so the browser test covers the
 * 53-week grid, the hover/focus readout, the legend and the reduced-motion switch.
 */
test.describe("P3 contribution graph", () => {
  test("renders 53 weeks and a hover/focus readout", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "contribution-graph", "contribution-graph");

    const graph = page.locator("[data-slot='contribution-graph']").first();
    const blocks = graph.locator("[data-slot='contribution-graph-block']");
    await expect(blocks).toHaveCount(53 * 7);
    await expect(graph.locator("[data-slot='contribution-graph-total']")).toContainText("activities in");

    const block = graph.locator("[data-slot='contribution-graph-block'][data-in-range='true']").nth(10);
    const label = await block.getAttribute("aria-label");
    expect(label).toBeTruthy();

    await block.hover();
    await expect(graph.locator("[data-slot='contribution-graph-tooltip']")).toContainText(label!.split(":")[0]);

    await block.focus();
    await expect(block).toBeFocused();
    await expect(graph.locator("[data-slot='contribution-graph-tooltip']")).toContainText(label!.split(":")[0]);

    expect(errors).toEqual([]);
  });

  test("draws labels, the legend, a color ramp and honours reduced motion", async ({ page }) => {
    const errors = watchErrors(page);
    await page.emulateMedia({ reducedMotion: "reduce" });
    await openDocs(page, "contribution-graph", "contribution-graph");

    const graph = page.locator("[data-slot='contribution-graph']").first();
    await expect(graph.locator("[data-slot='contribution-graph-months']")).toBeVisible();
    await expect(graph.locator("[data-slot='contribution-graph-legend-block']")).toHaveCount(5);
    await expect(graph.locator("[data-slot='contribution-graph-legend']")).toContainText("Less");
    await expect(graph.locator("[data-slot='contribution-graph-legend']")).toContainText("More");

    const firstBlock = graph.locator("[data-slot='contribution-graph-block']").first();
    const animation = await firstBlock.evaluate((element) => getComputedStyle(element).animationName);
    expect(animation).toBe("none");

    const green = page.locator("[data-slot='contribution-graph']").nth(1);
    await expect(green).toHaveAttribute("data-color-scheme", "green");
    const swatch = green.locator("[data-slot='contribution-graph-block'][data-level='4']").first();
    await expect(swatch).toHaveAttribute("style", /#216e39/);

    expect(errors).toEqual([]);
  });
});
