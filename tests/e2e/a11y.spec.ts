import AxeBuilder from "@axe-core/playwright";
import { expect, test, type Page } from "@playwright/test";
import { openDocs } from "./helpers";

const PAGES = [
  { slug: "button", slot: "button", root: "[data-slot='button']" },
  { slug: "badge", slot: "badge", root: "[data-slot='badge']" },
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

/** The attribute the tests stamp on the one element axe should scan. */
const TARGET = "[data-a11y-target]";

/** The shape of one axe page scan, taken from the builder so no extra axe-core import is needed. */
type AxeResults = Awaited<ReturnType<AxeBuilder["analyze"]>>;

/**
 * Marks the first match of `selector` as the scan root. The docs gallery renders many examples of
 * the same component, and scanning all of them would repeat the same nodes N times.
 */
async function markFirst(page: Page, selector: string): Promise<void> {
  await page.locator(selector).first().evaluate((element) => {
    element.setAttribute("data-a11y-target", "");
  });
}

/** Keeps the assertion message short enough to read in CI while naming the offending nodes. */
function summarize(violations: AxeResults["violations"]) {
  return violations.map((violation) => ({
    id: violation.id,
    impact: violation.impact,
    nodes: violation.nodes.slice(0, 3).map((node) => node.target.join(" ")),
  }));
}

for (const entry of PAGES) {
  test(`axe: ${entry.slug} has no serious or critical violations`, async ({ page }) => {
    await openDocs(page, entry.slug, entry.slot);
    await markFirst(page, entry.root);

    const results = await new AxeBuilder({ page }).include(TARGET).analyze();
    const blocking = summarize(
      results.violations.filter(
        (violation) => violation.impact === "serious" || violation.impact === "critical",
      ),
    );

    expect(blocking, `${entry.slug}: ${JSON.stringify(blocking, null, 2)}`).toEqual([]);
  });
}

/**
 * The destructive badge is the one component that cannot be checked by the per-page loop above:
 * the first badge on the badge page is the default variant, so the destructive fill would never be
 * scanned. It used to be a 10% red tint with `text-destructive` (~4.1:1); the solid fill plus the
 * `--destructive-foreground` token is the contract this test locks in.
 */
test("axe: the destructive badge clears AA contrast", async ({ page }) => {
  await openDocs(page, "badge", "badge");
  await markFirst(page, "[data-slot='badge'][data-variant='destructive']");

  // Narrowing to one rule is an opt-in, not a suppression: this test is *about* contrast, so every
  // other rule (and every other impact level) is covered by the per-page loop.
  const results = await new AxeBuilder({ page })
    .include(TARGET)
    .withRules(["color-contrast"])
    .analyze();
  const blocking = summarize(results.violations);

  expect(blocking, JSON.stringify(blocking, null, 2)).toEqual([]);
});

test("axe: an open dialog has no serious or critical violations", async ({ page }) => {
  await openDocs(page, "dialog", "dialog-trigger");
  await page.locator("[data-slot='dialog-trigger']").first().locator("button").first().click();
  await expect(page.locator("[data-slot='dialog-content']").first()).toBeVisible();

  const results = await new AxeBuilder({ page })
    .include("[data-slot='dialog-content']")
    .analyze();
  const blocking = summarize(
    results.violations.filter(
      (violation) => violation.impact === "serious" || violation.impact === "critical",
    ),
  );

  expect(blocking, JSON.stringify(blocking, null, 2)).toEqual([]);
});
