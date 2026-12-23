import { expect, test } from "@playwright/test";
import { firstPreviewBody, openDocs } from "./helpers";

/**
 * The Data Table gaps that the demo's first preview exposes on top of the plain table:
 * the toolbar filter, the shadcn column-header sort menu, the column-visibility menu and the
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

  test("column header menu chooses Asc and Desc for one column", async ({ page }) => {
    const table = firstPreviewBody(page).locator("[data-slot='data-table']").first();
    const heads = table.locator("[data-slot='table-head']");
    const emailHead = heads.filter({ hasText: "Email" });
    const amountHead = heads.filter({ hasText: "Amount" });
    const menuItems = table.locator(
      "[data-slot='dropdown-menu-content'] [data-slot='dropdown-menu-item']",
    );

    await emailHead.locator("[data-slot='dropdown-menu-trigger']").click();
    await menuItems.filter({ hasText: "Asc" }).click();
    await expect(emailHead).toHaveAttribute("aria-sort", "ascending");

    // Choosing Desc on another column replaces the previous sort, like shadcn's
    // DataTableColumnHeader (no shift-click multi-sort).
    await amountHead.locator("[data-slot='dropdown-menu-trigger']").click();
    await menuItems.filter({ hasText: "Desc" }).click();
    await expect(emailHead).not.toHaveAttribute("aria-sort", "ascending");
    await expect(amountHead).toHaveAttribute("aria-sort", "descending");
  });

  test("view menu pins columns to the start and end", async ({ page }) => {
    const table = firstPreviewBody(page).locator("[data-slot='data-table']").first();
    const viewTrigger = table.locator("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").first();
    const submenuItem = (text: string) => page.locator(
      "[data-slot='dropdown-menu-sub-content'] [data-slot='dropdown-menu-item']",
      { hasText: text },
    );

    await viewTrigger.click();
    await page.locator("[data-slot='dropdown-menu-sub-trigger']", { hasText: "Pin to start" }).hover();
    await expect(submenuItem("Email")).toBeVisible();
    await submenuItem("Email").click();

    await expect(table.locator("th[data-column-id]").first()).toHaveAttribute("data-column-id", "email");
    await expect(table.locator("th[data-column-id='email']")).toHaveAttribute("data-pinned", "start");

    await viewTrigger.click();
    await page.locator("[data-slot='dropdown-menu-sub-trigger']", { hasText: "Pin to end" }).hover();
    await expect(submenuItem("Amount")).toBeVisible();
    await submenuItem("Amount").click();

    await expect(table.locator("th[data-column-id]").last()).toHaveAttribute("data-column-id", "amount");
    await expect(table.locator("th[data-column-id='amount']")).toHaveAttribute("data-pinned", "end");
  });

  test("autosize column stays at the measured natural width when repeated", async ({ page }) => {
    const table = firstPreviewBody(page).locator("[data-slot='data-table']").first();
    const emailHead = table.locator("th[data-column-id='email']");
    const widths: number[] = [];

    for (let attempt = 0; attempt < 4; attempt += 1) {
      await emailHead.locator("[data-slot='dropdown-menu-trigger']").click();
      await page.locator(
        "[data-slot='dropdown-menu-content']:visible [data-slot='dropdown-menu-item']",
        { hasText: "Autosize column" },
      ).click();
      await expect(emailHead).toHaveAttribute("style", /width:/);
      widths.push(await emailHead.evaluate((element) => element.getBoundingClientRect().width));
    }

    expect(new Set(widths).size).toBe(1);
  });

  test("select-all selects only the current page", async ({ page }) => {
    const table = firstPreviewBody(page).locator("[data-slot='data-table']").first();
    const pagination = table.locator("[data-slot='data-table-pagination']");

    await expect(pagination).toContainText("0 of 10 row(s) selected.");
    await table.locator("button[aria-label='Select all']").click();
    // The first preview has 5 rows per page, so the header selects those 5 rows only.
    await expect(pagination).toContainText("5 of 10 row(s) selected.");

    await table.locator("button[aria-label='Go to next page']").click();
    await expect(table.locator("button[aria-label='Select all']")).toHaveAttribute("aria-checked", "false");
    await expect(pagination).toContainText("Page 2 of 2");
    await expect(pagination).toContainText("5 of 10 row(s) selected.");

    await table.locator("button[aria-label='Select all']").click();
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

    await table.locator("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").click();
    await expect(checkboxItems).toHaveCount(3);

    await checkboxItems.filter({ hasText: "Email" }).click();
    await expect(table.locator("[data-slot='table-head']").filter({ hasText: "Email" })).toHaveCount(0);
    await expect(firstRowCells).toHaveCount(before - 1);
  });
});
