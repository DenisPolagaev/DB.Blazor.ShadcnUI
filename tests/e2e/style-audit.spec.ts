import { expect, test, type Page } from "@playwright/test";
import { openDocs } from "./helpers";

const PRESETS = ["nova", "luma", "lyra", "maia", "mira", "rhea", "sera", "vega"] as const;

const PAGES = [
  { slug: "button", slot: "button" },
  { slug: "input", slot: "input" },
  { slug: "field", slot: "field" },
  { slug: "dialog", slot: "dialog-trigger" },
  { slug: "data-table", slot: "data-table" },
  { slug: "select", slot: "select-trigger" },
  { slug: "number-field", slot: "number-field" },
  { slug: "chart", slot: "chart-root" },
  { slug: "spreadsheet", slot: "spreadsheet" },
  { slug: "ai", slot: "ai-tool" },
  { slug: "calendar", slot: "calendar" },
] as const;

async function setPreset(page: Page, preset: string): Promise<void> {
  await page.evaluate((name) => {
    const root = document.documentElement;
    for (const value of ["nova", "luma", "lyra", "maia", "mira", "rhea", "sera", "vega"]) {
      root.classList.remove(`style-${value}`);
    }
    root.classList.add(`style-${name}`);
  }, preset);
}

async function layoutMetrics(page: Page): Promise<{ overflow: number; tokens: string; zero: string[] }> {
  return page.evaluate(() => {
    const root = document.documentElement;
    const style = getComputedStyle(root);
    const zero: string[] = [];
    for (const element of document.querySelectorAll("[data-slot]")) {
      const computed = getComputedStyle(element);
      if (computed.display === "none" || computed.visibility === "hidden" || computed.position === "fixed") {
        continue;
      }
      if (element.classList.contains("sr-only")) {
        continue;
      }
      const rect = element.getBoundingClientRect();
      if (rect.width === 0 || rect.height === 0) {
        zero.push(element.getAttribute("data-slot") ?? element.tagName);
      }
    }

    return {
      overflow: root.scrollWidth - root.clientWidth,
      tokens: `${style.getPropertyValue("--background")}|${style.getPropertyValue("--primary")}|${style.getPropertyValue("--radius")}`,
      zero: [...new Set(zero)].slice(0, 8),
    };
  });
}

test.describe("style audit across presets", () => {
  for (const preset of PRESETS) {
    test(`preset ${preset} keeps the component pages in the viewport`, async ({ page }) => {
      for (const entry of PAGES) {
        await openDocs(page, entry.slug, entry.slot);
        await setPreset(page, preset);

        const metrics = await layoutMetrics(page);
        expect(metrics.tokens, `${preset} exposes its tokens`).not.toMatch(/^\|/);
        expect(metrics.overflow, `${preset}/${entry.slug} overflows horizontally (${metrics.zero.join(", ")})`).toBeLessThanOrEqual(1);

        // A zero-sized control means the preset lost its box (display:none, missing utility, ...).
        for (const slot of ["button", "input", "data-table", "number-field", "chart-root"]) {
          const element = page.locator(`[data-slot="${slot}"]`).first();
          if ((await element.count()) === 0) {
            continue;
          }
          const box = await element.boundingBox();
          expect(box?.width ?? 0, `${preset}/${entry.slug}: ${slot} has no width`).toBeGreaterThan(0);
          expect(box?.height ?? 0, `${preset}/${entry.slug}: ${slot} has no height`).toBeGreaterThan(0);
        }
      }
    });
  }
});

test("RTL moves the logical controls to the opposite side", async ({ page }) => {
  await openDocs(page, "input", "input");
  await page.evaluate(() => (document.documentElement.dir = "rtl"));

  const clearable = page.locator("[data-slot='input-clear']").first();
  if ((await clearable.count()) > 0) {
    const input = page.locator("[data-slot='input']").first();
    const clearBox = await clearable.boundingBox();
    const inputBox = await input.boundingBox();
    expect(clearBox).not.toBeNull();
    expect(inputBox).not.toBeNull();
    expect(clearBox!.x, "clear button sits on the inline end (left in RTL)").toBeLessThan(
      inputBox!.x + inputBox!.width / 2,
    );
  }

  await openDocs(page, "dialog", "dialog-trigger");
  await page.evaluate(() => (document.documentElement.dir = "rtl"));
  await page.locator("[data-slot='dialog-trigger']").first().locator("button").first().click();

  const panel = page.locator("[data-slot='dialog-content']").first();
  await expect(panel).toBeVisible();
  const panelBox = await panel.boundingBox();
  expect(panelBox).not.toBeNull();
  expect(panelBox!.x).toBeGreaterThanOrEqual(-1);
  expect(panelBox!.x + panelBox!.width).toBeLessThanOrEqual(1441);

  await openDocs(page, "data-table", "data-table");
  await page.evaluate(() => (document.documentElement.dir = "rtl"));
  const resizeHandle = page.locator("[data-slot='data-table-resize-handle']").first();
  await expect(resizeHandle).toHaveCount(1);
  const resizeInsets = await resizeHandle.evaluate((element) => {
    const style = getComputedStyle(element);
    return { left: style.left, right: style.right };
  });
  expect(resizeInsets.left, "resize handle sits on the inline end (left in RTL)").toBe("0px");

  await openDocs(page, "spreadsheet", "spreadsheet");
  await page.evaluate(() => (document.documentElement.dir = "rtl"));
  const sticky = page.locator("[data-slot='spreadsheet'] th.sticky").first();
  await expect(sticky).toHaveCount(1);
  const stickyInsets = await sticky.evaluate((element) => {
    const style = getComputedStyle(element);
    return { left: style.left, right: style.right };
  });
  expect(stickyInsets.right, "sticky row header sits on the inline start (right in RTL)").toBe("0px");
});

test("dark mode keeps readable tokens and the same layout", async ({ page }) => {
  await openDocs(page, "field", "field");
  await page.evaluate(() => document.documentElement.classList.add("dark"));

  const metrics = await layoutMetrics(page);
  expect(metrics.overflow).toBeLessThanOrEqual(1);
  const colors = await page.evaluate(() => {
    const style = getComputedStyle(document.documentElement);
    return {
      background: style.getPropertyValue("--background").trim(),
      foreground: style.getPropertyValue("--foreground").trim(),
    };
  });
  expect(colors.background).not.toBe("");
  expect(colors.foreground).not.toBe("");
  expect(colors.background).not.toBe(colors.foreground);
});
