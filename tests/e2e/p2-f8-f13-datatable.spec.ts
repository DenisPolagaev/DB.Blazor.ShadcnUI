import { expect, test } from "@playwright/test";
import { example, openDocs } from "./helpers";

/**
 * F8/F13 on the Data Table docs page: the row form (save and create), the expand-all/child-row
 * tree, and the compact density plus the column picker counter and drag order.
 */
test.describe("data table row editing, child rows and density", () => {
  test.beforeEach(async ({ page }) => {
    await openDocs(page, "data-table", "data-table");
  });

  test("row edit saves the form values back into the table", async ({ page }) => {
    const section = example(page, "Row Edit and Create");
    const rows = section.locator("tbody [data-slot='table-row']");
    await expect(rows).toHaveCount(5);

    await section.locator("[data-slot='data-table-row-edit']").first().click();
    const form = section.locator("[data-slot='data-table-row-edit-form']");
    await expect(form).toBeVisible();

    await form.locator("input[data-row-edit-column='email']").fill("row-edit@example.com");
    await form.locator("input[data-row-edit-column='amount']").fill("321");
    await form.locator("[data-row-edit-action='save']").click();

    await expect(section.locator("[data-testid='row-edit-status']"))
      .toContainText("Saved row-edit@example.com");
    await expect(rows.first()).toContainText("row-edit@example.com");
    await expect(rows.first()).toContainText("321");
    await expect(form).toHaveCount(0);
  });

  test("add row opens a create form and appends the saved row", async ({ page }) => {
    const section = example(page, "Row Edit and Create");
    const rows = section.locator("tbody [data-slot='table-row']");
    await expect(rows).toHaveCount(5);

    await section.locator("[data-slot='data-table-add-row']").click();
    await expect(section.locator("[data-testid='row-edit-status']"))
      .toContainText("Create form opened");

    const form = section.locator("[data-slot='data-table-create-row']");
    await expect(form).toBeVisible();
    await form.locator("input[data-row-edit-column='email']").fill("created@example.com");
    await form.locator("input[data-row-edit-column='amount']").fill("42");
    await form.locator("[data-row-edit-action='save']").click();

    await expect(rows).toHaveCount(6);
    await expect(section.locator("[data-testid='row-edit-status']"))
      .toContainText("Saved created@example.com");
    await expect(rows.last()).toContainText("created@example.com");
  });

  test("expand all loads a child row for every parent and collapses again", async ({ page }) => {
    const section = example(page, "Expand All and Child Rows");
    const childRows = section.locator("[data-slot='data-table-child-row']");
    await expect(section.locator("tbody [data-slot='table-row']")).toHaveCount(4);

    await section.locator("[data-slot='data-table-expand-all']").click();
    await expect(childRows).toHaveCount(4);
    await expect(section.locator("[data-testid='child-status']")).toContainText("Loaded children of");
    await expect(section.locator("[data-slot='data-table-expand-all']"))
      .toContainText("Collapse all rows");

    await section.locator("[data-slot='data-table-expand-all']").click();
    await expect(childRows).toHaveCount(0);
    await expect(section.locator("[data-slot='data-table-expand-all']"))
      .toContainText("Expand all rows");
  });

  test("column picker counts the visible columns and reorders them by drag", async ({ page }) => {
    const section = example(page, "Density and Column Picker");
    await expect(section.locator("[data-slot='data-table']")).toHaveAttribute("data-density", "compact");

    const headerHeight = await section.locator("th[data-column-id='status']")
      .evaluate((element) => Number.parseFloat(getComputedStyle(element).height));
    expect(headerHeight).toBeLessThanOrEqual(32);

    const cellPadding = await section.locator("tbody [data-slot='table-row']").first()
      .locator("[data-slot='table-cell']").first()
      .evaluate((element) => Number.parseFloat(getComputedStyle(element).paddingTop));
    expect(cellPadding).toBeLessThanOrEqual(4);

    await section.locator("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").dispatchEvent("click");
    const counter = section.locator("[data-slot='data-table-column-picker-count']");
    await expect(counter).toHaveText("Showing 4 of 4");

    const source = section.locator("[data-column-picker-item='reference']");
    const target = section.locator("[data-column-picker-item='status']");
    await expect(source).toBeVisible();
    await source.dragTo(target);

    await expect(section.locator("th[data-column-id]").first())
      .toHaveAttribute("data-column-id", "reference");

    await section.locator("[data-column-picker-item='amount']").dispatchEvent("click");
    await expect(section.locator("th[data-column-id='amount']")).toHaveCount(0);

    // A checkbox item keeps the menu open (Radix behaviour), so the counter updates in place.
    await expect(counter).toHaveText("Showing 3 of 4");
  });
});
