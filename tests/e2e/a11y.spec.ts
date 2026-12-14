import AxeBuilder from "@axe-core/playwright";
import { expect, test } from "@playwright/test";
import { openDocs } from "./helpers";

const PAGES = [
  { slug: "button", slot: "button", root: "[data-slot='button']" },
  { slug: "input", slot: "input", root: "[data-slot='input']" },
  { slug: "field", slot: "field", root: "[data-slot='field']" },
  { slug: "select", slot: "select-trigger", root: "[data-slot='select-trigger']" },
  { slug: "combobox", slot: "input-group", root: "[data-slot='input-group']" },
  { slug: "data-table", slot: "data-table", root: "[data-slot='data-table']" },
  { slug: "number-field", slot: "number-field", root: "[data-slot='number-field']" },
  { slug: "calendar", slot: "calendar", root: "[data-slot='calendar']" },
  { slug: "chart", slot: "chart-root", root: "[data-slot='chart-root']" },
  { slug: "ai", slot: "ai-tool", root: "[data-slot='ai-tool']" },
  { slug: "spreadsheet", slot: "spreadsheet", root: "[data-slot='spreadsheet']" },
  { slug: "tabs", slot: "tabs", root: "[data-slot='tabs']" },
] as const;

for (const entry of PAGES) {
  test(`axe: ${entry.slug} has no serious or critical violations`, async ({ page }) => {
    await openDocs(page, entry.slug, entry.slot);

    // The docs gallery renders many examples of the same component; scan the first one only.
    await page.locator(entry.root).first().evaluate((element) => {
      element.setAttribute("data-a11y-target", "");
    });
    // Color contrast is a design-token concern owned by the presets (and the dedicated
    // `style-nova-wcag` preset); the structural ARIA/name checks stay on for every component.
    const results = await new AxeBuilder({ page })
      .include("[data-a11y-target]")
      .disableRules(["color-contrast"])
      .analyze();
    const blocking = results.violations
      .filter((violation) => violation.impact === "serious" || violation.impact === "critical")
      .map((violation) => ({
        id: violation.id,
        impact: violation.impact,
        nodes: violation.nodes.slice(0, 3).map((node) => node.target.join(" ")),
      }));

    expect(blocking, `${entry.slug}: ${JSON.stringify(blocking, null, 2)}`).toEqual([]);
  });
}

test("axe: an open dialog has no serious or critical violations", async ({ page }) => {
  await openDocs(page, "dialog", "dialog-trigger");
  await page.locator("[data-slot='dialog-trigger']").first().locator("button").first().click();
  await expect(page.locator("[data-slot='dialog-content']").first()).toBeVisible();

  const results = await new AxeBuilder({ page })
    .include("[data-slot='dialog-content']")
    .analyze();
  const blocking = results.violations
    .filter((violation) => violation.impact === "serious" || violation.impact === "critical")
    .map((violation) => ({
      id: violation.id,
      impact: violation.impact,
      nodes: violation.nodes.slice(0, 3).map((node) => node.target.join(" ")),
    }));

  expect(blocking, JSON.stringify(blocking, null, 2)).toEqual([]);
});
