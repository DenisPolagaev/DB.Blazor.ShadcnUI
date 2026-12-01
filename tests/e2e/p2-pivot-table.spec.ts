import { expect, test } from "@playwright/test";
import { example, openDocs, watchErrors } from "./helpers";

/**
 * The Pivot Table docs page: distinct row/column keys become a nested header tree, the measure is
 * aggregated in every cell, and the row groups expand, collapse and total without any JavaScript.
 */
test.describe("pivot table", () => {
  test("groups rows and columns and aggregates the measure", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "pivot-table", "pivot-table");
    const section = example(page, "Regional sales");
    const root = section.locator("[data-slot='pivot-table']");

    await expect(root).toBeVisible();
    await expect(root.locator("table")).toHaveAttribute("aria-label", "Sales by region and year");
    await expect(root.locator("th[data-slot='pivot-column-header'][data-level='0']")).toHaveText([
      "2024",
      "2025",
    ]);
    await expect(root.locator("tbody tr[data-slot='pivot-row']")).toHaveCount(2);

    const north = root.locator("tr[data-row-path='North']");
    await expect(north.locator("td[data-slot='pivot-cell'][data-column-path='2024']")).toHaveText("1,500");
    await expect(north.locator("td[data-slot='pivot-cell'][data-column-path='2025']")).toHaveText("800");
    await expect(north.locator("td[data-slot='pivot-total'][data-total='row']")).toHaveText("2,300");

    await expect(root.locator("td[data-total='column'][data-column-path='2024']")).toHaveText("2,000");
    await expect(root.locator("td[data-total='grand']")).toHaveText("3,700");

    expect(errors).toEqual([]);
  });

  test("expands and collapses a nested row group", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "pivot-table", "pivot-table");
    const root = example(page, "Nested rows").locator("[data-slot='pivot-table']");
    const rows = root.locator("tbody tr[data-slot='pivot-row']");

    await expect(rows).toHaveCount(2);
    const north = root.locator("tr[data-row-path='North']");
    const expander = north.locator("button[data-slot='pivot-expander']");
    await expect(expander).toHaveAttribute("aria-expanded", "false");

    await expander.click();
    await expect(root.locator("tr[data-row-path='North|Software']")).toBeVisible();
    await expect(rows).toHaveCount(4);
    await expect(root.locator("tr[data-row-path='North'] button[data-slot='pivot-expander']"))
      .toHaveAttribute("aria-expanded", "true");
    await expect(root.locator("tr[data-row-path='North|Software'] td[data-measure='amount'][data-column-path='2024']"))
      .toHaveText("1,200");
    await expect(root.locator("tr[data-row-path='North|Software'] td[data-total='row'][data-measure='amount']"))
      .toHaveText("2,000");

    await root.locator("tr[data-row-path='North'] button[data-slot='pivot-expander']").click();
    await expect(rows).toHaveCount(2);

    expect(errors).toEqual([]);
  });

  test("renders the custom cell template and the compact density", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "pivot-table", "pivot-table");
    const root = example(page, "Custom cells").locator("[data-slot='pivot-table']");

    await expect(root).toHaveAttribute("data-density", "compact");
    const cells = root.locator("[data-testid='pivot-amount']");
    await expect(cells.first()).toBeVisible();
    await expect(
      root.locator("tr[data-row-path='North'] td[data-column-path='2024'] [data-testid='pivot-amount']"),
    ).toHaveText("$1,500");
    await expect(
      root.locator("td[data-total='grand'] [data-testid='pivot-amount']"),
    ).toHaveText("$3,700");

    expect(errors).toEqual([]);
  });
});
