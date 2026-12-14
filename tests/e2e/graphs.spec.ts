import { expect, test, type Page } from "@playwright/test";
import { hrefSuffix, urlPattern, waitForBlazor, watchErrors } from "./helpers";

/**
 * The Graph docs section: text figures from mdxcn, and the chart gallery that moved from
 * `/charts/{type}` into the docs sidebar as the Charts group.
 */
const GRAPHS = [
  "spark",
  "heatmap",
  "waterfall",
  "funnel",
  "waffle",
  "slope",
  "uptime",
  "diff",
  "invoice",
  "bars",
  "stack",
  "compare",
  "matrix",
  "plot",
  "rank",
  "score",
  "kpi",
  "stat",
  "meter",
  "bullet",
  "cells",
  "check",
  "activity",
  "calendar",
  "timeline",
  "gantt",
  "tree",
  "flow",
  "table",
  "sheet",
  "spec",
  "board",
  "countdown",
  "timer",
] as const;

const CHART_TYPES = ["area", "bar", "line", "pie", "radar", "radial", "tooltip"] as const;

async function open(page: Page, path: string): Promise<void> {
  const response = await page.goto(path, { waitUntil: "domcontentloaded" });
  expect(response?.status(), path).toBeLessThan(400);
  await waitForBlazor(page);
}

test.describe("Graph docs section", () => {
  test("the sidebar groups Charts and Graph separately from Components", async ({ page }) => {
    await open(page, "/docs/graph/spark");

    const sidebar = page.locator(".docs-sidebar");

    for (const type of CHART_TYPES) {
      await expect(sidebar.locator("a" + hrefSuffix(`/docs/charts/${type}`))).toHaveCount(1);
    }

    const graphLabel = sidebar.locator(".docs-nav-label", { hasText: "Graph" });
    await expect(graphLabel).toHaveCount(1);
    const group = graphLabel.locator("xpath=following-sibling::ul[1]");
    await expect(group.locator("a")).toHaveCount(GRAPHS.length + 1);
    await expect(group.locator("a").first()).toHaveText("Overview");
    await expect(group.locator("a").first()).toHaveAttribute("href", urlPattern("/docs/graph"));
    for (let index = 0; index < GRAPHS.length; index++) {
      await expect(group.locator("a").nth(index + 1)).toHaveAttribute(
        "href",
        urlPattern(`/docs/graph/${GRAPHS[index]}`),
      );
    }

    // The gallery is no longer a top-level page.
    await expect(page.locator(".site-nav a" + hrefSuffix("/charts"))).toHaveCount(0);
  });

  test("the overview lists every graph and the docs page renders each one", async ({ page }) => {
    test.setTimeout(240_000);
    const errors = watchErrors(page);

    await open(page, "/docs/graph");
    await expect(page.locator("h1.charts-title")).toHaveText("Graph Overview");
    await expect(page.locator(".graph-overview-card")).toHaveCount(GRAPHS.length);
    await expect(page.locator(".graph-overview-card figure[data-slot='graph']")).toHaveCount(GRAPHS.length);

    for (const slug of GRAPHS) {
      await open(page, `/docs/graph/${slug}`);
      const article = page.locator(".docs-article");
      await expect(article.locator("h1"), slug).not.toHaveText("Not found");
      await expect(article.locator("figure[data-slot='graph']").first(), slug).toBeVisible();
      await expect(article.locator("figcaption").first(), slug).toContainText("[");
    }

    expect(errors).toEqual([]);
  });

  test("the chart gallery moved under docs and keeps its cards", async ({ page }) => {
    await open(page, "/docs/charts/area");

    await expect(page.locator("h1.charts-title")).toHaveText("Beautiful Charts & Graphs");
    await expect(page.locator(".charts-nav-link")).toHaveCount(CHART_TYPES.length);
    await expect(page.locator(".chart-card")).toHaveCount(10);
    await expect(page.locator(".docs-sidebar a" + hrefSuffix("/docs/charts/area"))).toHaveClass(/is-active/);
  });
});
