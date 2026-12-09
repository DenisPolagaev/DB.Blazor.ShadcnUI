import { expect, test } from "@playwright/test";
import { firstPreviewBody, openDocs } from "./helpers";

/**
 * The Data Table gaps that the demo's first preview exposes on top of the plain table:
 * the toolbar filter, multi-column sorting (shift-click), the column-visibility menu and the
 * pagination/selection footer. Faceted filters, pinning, grouping, expansion and drag reordering
 * are parameter-gated (the tasks example does not render them by default), so their contract is
 * pinned by the bUnit suite in `tests/DB.Blazor.ShadcnUI.Tests/DataTableTests.cs`.
 */
test.describe("data table gaps", () => {
  test.beforeEach(async ({ page }) => {
    await openDocs(page, "data-table", "data-table");
  });

  test("toolbar filter narrows the rows and resets the page", async ({ page }) => {
    const table = firstPreviewBody(page).locator("[data-slot='data-table']").first();
    const bodyRows = table.locator("[data-slot='table-body'] [data-slot='table-row']");
    const pagination = table.locator("[data-slot='data-table-pagination']");

    await expect(bodyRows).toHaveCount(5);
    await expect(pagination).toContainText("Page 1 of 2");

    await table.locator("button[aria-label='Go to next page']").click();
    await expect(pagination).toContainText("Page 2 of 2");

    await table.locator("input[data-slot='input']").first().fill("carmella");
    await expect(bodyRows).toHaveCount(1);
    await expect(table).toContainText("carmella@example.com");
    await expect(pagination).toContainText("Page 1 of 1");
  });

  test("shift-click keeps the previous sort as a secondary descriptor", async ({ page }) => {
    const table = firstPreviewBody(page).locator("[data-slot='data-table']").first();
    const heads = table.locator("[data-slot='table-head']");
    const emailHead = heads.filter({ hasText: "Email" });
    const amountHead = heads.filter({ hasText: "Amount" });

    await table.locator("button[aria-label='Sort by Email']").click();
    await expect(emailHead).toHaveAttribute("aria-sort", "ascending");

    await table.locator("button[aria-label='Sort by Amount']").click({ modifiers: ["Shift"] });
    await expect(emailHead).toHaveAttribute("aria-sort", "ascending");
    await expect(amountHead).toHaveAttribute("aria-sort", "ascending");

    // A plain click replaces the sorted state instead of appending to it; it also cycles the
    // clicked column (asc -> desc), which is the only descriptor left afterwards.
    await table.locator("button[aria-label='Sort by Amount']").click();
    await expect(emailHead).not.toHaveAttribute("aria-sort", "ascending");
    await expect(amountHead).toHaveAttribute("aria-sort", "descending");
  });

  test("select-all reports the filtered total and stays checked across pages", async ({ page }) => {
    const table = firstPreviewBody(page).locator("[data-slot='data-table']").first();
    const pagination = table.locator("[data-slot='data-table-pagination']");

    await expect(pagination).toContainText("0 of 10 row(s) selected.");
    await table.locator("button[aria-label='Select all']").click();
    // The header checkbox selects the whole filtered result, not only the page.
    await expect(pagination).toContainText("10 of 10 row(s) selected.");

    await table.locator("button[aria-label='Go to next page']").click();
    await expect(table.locator("button[aria-label='Select all']")).toHaveAttribute("aria-checked", "true");
    await expect(pagination).toContainText("Page 2 of 2");
    await expect(pagination).toContainText("10 of 10 row(s) selected.");
  });

  test("view options toggle the hideable columns", async ({ page }) => {
    const table = firstPreviewBody(page).locator("[data-slot='data-table']").first();
    const checkboxItems = page.locator("[data-slot='dropdown-menu-checkbox-item']");
    const firstRowCells = table.locator("[data-slot='table-body'] [data-slot='table-row']").first()
      .locator("[data-slot='table-cell']");
    // The table renders its rows after the circuit is up; wait for the first row before measuring.
    await expect(firstRowCells.first()).toBeVisible();
    const before = await firstRowCells.count();

    await table.locator("[data-slot='dropdown-menu-trigger']").first().click();
    await expect(checkboxItems).toHaveCount(3);

    await checkboxItems.filter({ hasText: "email" }).click();
    await expect(table.locator("[data-slot='table-head']").filter({ hasText: "Email" })).toHaveCount(0);
    await expect(firstRowCells).toHaveCount(before - 1);
  });
});
