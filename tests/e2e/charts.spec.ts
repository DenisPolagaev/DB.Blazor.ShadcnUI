import { expect, test, type Page } from "@playwright/test";
import { waitForBlazor, watchErrors } from "./helpers";

/**
 * The upstream chart gallery (`app/(app)/charts`), now the docs Charts group: seven type tabs, the
 * per-type cards in `charts.tsx` order, and a Preview/Code card for every example.
 */
const TYPES = [
  { slug: "area", name: "Area Charts", count: 10 },
  { slug: "bar", name: "Bar Charts", count: 10 },
  { slug: "line", name: "Line Charts", count: 10 },
  { slug: "pie", name: "Pie Charts", count: 11 },
  { slug: "radar", name: "Radar Charts", count: 14 },
  { slug: "radial", name: "Radial Charts", count: 6 },
  { slug: "tooltip", name: "Tooltips", count: 9 },
] as const;

async function openCharts(page: Page, path: string): Promise<void> {
  const response = await page.goto(path, { waitUntil: "domcontentloaded" });
  expect(response?.status(), path).toBeLessThan(400);
  await expect(page.locator("h1.charts-title")).toBeVisible({ timeout: 20_000 });
  await waitForBlazor(page);
}

test.describe("chart gallery", () => {
  test("every type tab lists its charts in the upstream order", async ({ page }) => {
    test.setTimeout(240_000);
    const errors = watchErrors(page);

    for (const type of TYPES) {
      await openCharts(page, `/docs/charts/${type.slug}`);
      await expect(page.locator("h1.charts-title")).toHaveText("Beautiful Charts & Graphs");
      await expect(page.locator(".charts-nav-link")).toHaveCount(TYPES.length);
      await expect(page.locator(".charts-nav-link.is-active")).toHaveText(type.name);
      await expect(page.locator(".chart-card"), type.slug).toHaveCount(type.count);
      await expect(page.getByText("Porting in progress"), type.slug).toHaveCount(0);
    }

    expect(errors).toEqual([]);
  });

  test("the blue chart palette is scoped to the gallery", async ({ page }) => {
    await openCharts(page, "/docs/charts/area");

    const rootToken = await page.evaluate(() =>
      getComputedStyle(document.documentElement).getPropertyValue("--chart-1").trim(),
    );
    const galleryToken = await page.locator(".charts-page").evaluate(el =>
      getComputedStyle(el).getPropertyValue("--chart-1").trim(),
    );
    expect(galleryToken).not.toBe(rootToken);

    // The component docs render charts with the library's neutral preset, not the gallery blue.
    await page.goto("/docs/components/chart", { waitUntil: "domcontentloaded" });
    await waitForBlazor(page);
    const docsRoot = await page.evaluate(() =>
      getComputedStyle(document.documentElement).getPropertyValue("--chart-1").trim(),
    );
    expect(docsRoot).toBe(rootToken);
    const docsChart = await page.locator("[data-chart]").first().evaluate(el =>
      getComputedStyle(el).getPropertyValue("--chart-1").trim(),
    );
    expect(docsChart).toBe(rootToken);
  });

  test("a chart draws nothing until the pointer or focus reaches it", async ({ page }) => {
    await openCharts(page, "/docs/charts/tooltip");

    // Every example on this page sets Recharts' `defaultIndex`: the tooltip, the cursor and the
    // active mark are hover/focus state, so a page of charts is quiet at rest.
    const charts = page.locator("[data-chart]");
    await expect(charts).toHaveCount(9);
    await expect(page.locator("[data-slot='chart-tooltip']")).toHaveCount(0);
    await expect(page.locator("[data-slot='chart-cursor']")).toHaveCount(0);

    // Entering the chart shows the default category; leaving it hides the box again.
    const chart = charts.first();
    const box = (await chart.boundingBox())!;
    await page.mouse.move(box.x + box.width / 2, box.y + box.height - 14);
    await expect(page.locator("[data-slot='chart-tooltip']")).toHaveCount(1);
    await expect(page.locator("[data-slot='chart-tooltip']")).toBeVisible();

    await page.mouse.move(3, 3);
    await expect(page.locator("[data-slot='chart-tooltip']")).toHaveCount(0);
  });

  test("each chart card toggles to its Razor source", async ({ page }) => {
    test.setTimeout(600_000);

    for (const type of TYPES) {
      await openCharts(page, `/docs/charts/${type.slug}`);
      const cards = page.locator(".chart-card");
      const count = await cards.count();
      expect(count, type.slug).toBe(type.count);

      for (let index = 0; index < count; index++) {
        const card = cards.nth(index);
        const toolbar = card.locator(":scope > .chart-card-toolbar");
        const label = `${type.slug} card #${index + 1}`;
        const pre = card.locator(":scope > [data-slot='code-block'] pre[data-slot='code-block-content']");

        // The first click can land before the circuit attaches its handlers; retry until the card
        // actually switches to Code.
        for (let attempt = 0; attempt < 40 && (await pre.count()) === 0; attempt++) {
          await toolbar.getByRole("tab", { name: "Code" }).click().catch(() => undefined);
          await page.waitForTimeout(100);
        }

        await expect(pre, label).toBeVisible();
        await expect(pre, label).toHaveAttribute("data-highlighted", "true", { timeout: 20_000 });
        expect((await pre.innerText()).trim().length, label).toBeGreaterThan(0);

        await toolbar.getByRole("tab", { name: "Preview" }).click();
        await expect(card.locator(":scope > .chart-card-preview"), label).toBeVisible();
      }
    }
  });
});
