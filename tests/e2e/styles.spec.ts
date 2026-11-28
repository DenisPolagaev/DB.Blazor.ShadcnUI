import { expect, test, type Page } from "@playwright/test";
import { openDocs } from "./helpers";

const STYLES = ["nova", "luma", "lyra", "maia", "mira", "rhea", "sera", "vega"] as const;

async function thumbMetrics(page: Page) {
  return page.evaluate(() => {
    const thumb = document.querySelector(".docs-preview [data-slot='slider-thumb']")!;
    const computed = getComputedStyle(thumb);
    return { width: computed.width, height: computed.height, radius: computed.borderRadius };
  });
}

test.describe("style presets", () => {
  test("every shipped preset is in the bundle and restyles the components", async ({ page }) => {
    await openDocs(page, "slider", "slider");

    const css = await (await page.request.get("/docs.css")).text();
    for (const style of STYLES) {
      expect(css, `stylesheet has .style-${style}`).toContain(`.style-${style}`);
    }

    const metrics: Record<string, { width: string; height: string }> = {};
    for (const style of STYLES) {
      await page.evaluate((name) => {
        const root = document.documentElement;
        for (const value of ["nova", "luma", "lyra", "maia", "mira", "rhea", "sera", "vega"]) {
          root.classList.remove(`style-${value}`);
        }
        root.classList.add(`style-${name}`);
      }, style);
      metrics[style] = await thumbMetrics(page);
      expect(metrics[style].width, `${style} styles the slider`).not.toBe("");
    }

    // The presets genuinely differ (luma's pill thumb and vega's square thumb are distinct).
    expect(metrics.luma).toMatchObject({ width: "24px", height: "16px" });
    expect(metrics.vega).toMatchObject({ width: "16px", height: "16px" });
    expect(metrics.nova).toMatchObject({ width: "12px", height: "12px" });
    expect(new Set(STYLES.map((style) => metrics[style].width)).size).toBeGreaterThan(1);
  });

  test("the header switcher changes the preset and remembers it", async ({ page }) => {
    await openDocs(page, "button", "button");

    const select = page.locator("select.site-style-select");
    await expect(select).toHaveValue("nova");
    await expect(select.locator("option")).toHaveCount(STYLES.length);

    await select.selectOption("luma");
    await expect(page.locator("html")).toHaveClass(/style-luma/);
    await expect(page.locator("html")).not.toHaveClass(/style-nova/);

    await page.reload({ waitUntil: "domcontentloaded" });
    await expect(page.locator("html")).toHaveClass(/style-luma/);
  });
});
