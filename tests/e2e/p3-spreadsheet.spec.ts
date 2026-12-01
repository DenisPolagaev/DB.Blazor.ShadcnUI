import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

test.describe("spreadsheet", () => {
  test("renders the grid, headers, formula bar and examples", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "spreadsheet", "spreadsheet");

    const root = firstPreviewBody(page).locator("[data-slot='spreadsheet']").first();
    await expect(root).toHaveAttribute("aria-label", "Quarterly budget");
    await expect(root.locator("[data-slot='spreadsheet-column-header']")).toHaveCount(6);
    await expect(root.locator("[data-slot='spreadsheet-row-header']")).toHaveCount(12);
    await expect(root.locator("[data-reference='A1']")).toContainText("Item");
    await expect(root.locator("[data-reference='B2']")).toContainText("1200");
    await expect(root.locator("[data-reference='B5']")).toContainText("4,500");
    await expect(root.locator("[data-slot='spreadsheet-formula-input']")).toHaveValue("=SUM(B2:B4)");
    await expect(root.locator("[data-slot='spreadsheet-toolbar']")).toBeVisible();

    await expect(page.locator("h3.docs-example-title", { hasText: "Basic" })).toBeVisible();
    await expect(page.locator("h3.docs-example-title", { hasText: "Formulas" })).toBeVisible();
    await expect(page.locator("h3.docs-example-title", { hasText: "Import & Export" })).toBeVisible();

    expect(errors).toEqual([]);
  });

  test("edits a cell and recalculates a dependent formula", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "spreadsheet", "spreadsheet");

    const formulas = example(page, "Formulas").locator("[data-slot='spreadsheet']").first();
    await expect(formulas.locator("[data-reference='C2']")).toContainText("200");

    await formulas.locator("[data-reference='A2']").dblclick();
    const editor = formulas.locator("[data-slot='spreadsheet-cell-editor']");
    await expect(editor).toBeVisible();
    await editor.fill("2000");
    await page.keyboard.press("Enter");

    await expect(formulas.locator("[data-reference='C2']")).toContainText("400");
    await expect(formulas.locator("[data-reference='A2']")).toContainText("2000");

    expect(errors).toEqual([]);
  });

  test("exports CSV and imports a sample sheet", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "spreadsheet", "spreadsheet");

    const importExport = example(page, "Import & Export");
    const sheet = importExport.locator("[data-slot='spreadsheet']").first();
    const output = importExport.locator("[data-slot='spreadsheet-export-output']");

    await importExport.locator("[data-slot='spreadsheet-export-csv']").click();
    await expect(output).toContainText("Region,Total,Active");
    await expect(output).toContainText("North,120,TRUE");

    await importExport.locator("[data-slot='spreadsheet-import-csv']").click();
    await expect(sheet.locator("[data-reference='A2']")).toContainText("East");
    await expect(sheet.locator("[data-reference='C2']")).toContainText("TRUE");
    await expect(output).toContainText("Imported the sample CSV");

    expect(errors).toEqual([]);
  });
});
