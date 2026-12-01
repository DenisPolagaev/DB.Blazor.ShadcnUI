import { expect, test } from "@playwright/test";
import { example, openDocs } from "./helpers";

/**
 * F6/F7 on the Data Table docs page: the operator popover (including a numeric comparison), the
 * two-condition AND/OR advanced filter, and the single DataTableState object saved and restored
 * through the docs UI.
 */
test.describe("data table filter operators and state", () => {
  test.beforeEach(async ({ page }) => {
    await openDocs(page, "data-table", "data-table");
  });

  test("operator filter narrows the rows to the matching email", async ({ page }) => {
    const section = example(page, "Filter Operators and Advanced Mode");
    const rows = section.locator("tbody [data-slot='table-row']");

    await expect(rows).toHaveCount(10);

    await section.locator("button[data-advanced-filter='email']").click();
    await section.locator("select[data-filter-operator='email'][data-filter-condition='0']")
      .selectOption("StartsWith");
    await section.locator("input[data-filter-value='email'][data-filter-condition='0']").fill("ken");

    await expect(rows).toHaveCount(1);
    await expect(section.locator("tbody")).toContainText("ken99@example.com");
  });

  test("advanced filter joins two numeric conditions with AND and OR", async ({ page }) => {
    const section = example(page, "Filter Operators and Advanced Mode");
    const rows = section.locator("tbody [data-slot='table-row']");

    await section.locator("button[data-advanced-filter='amount']").click();
    await section.locator("select[data-filter-operator='amount'][data-filter-condition='0']")
      .selectOption("GreaterThan");
    await section.locator("input[data-filter-value='amount'][data-filter-condition='0']").fill("300");
    await section.locator("select[data-filter-operator='amount'][data-filter-condition='1']")
      .selectOption("LessThan");
    await section.locator("input[data-filter-value='amount'][data-filter-condition='1']").fill("700");

    // 316, 604 and 452 are the only amounts strictly between 300 and 700.
    await expect(rows).toHaveCount(3);

    await section.locator("select[data-filter-logical='amount']").selectOption("Or");

    // Everything is either above 300 or below 700.
    await expect(rows).toHaveCount(10);
  });

  test("state survives a page change and a restore through the docs UI", async ({ page }) => {
    const section = example(page, "State Persistence");
    const pagination = section.locator("[data-slot='data-table-pagination']");
    const status = section.locator("[data-testid='state-status']");

    await expect(pagination).toContainText("Page 1 of 4");

    await section.getByRole("button", { name: "Go to next page" }).click();
    await expect(pagination).toContainText("Page 2 of 4");

    await section.getByTestId("state-save").click();
    await expect(status).toContainText("Saved page 2");

    await section.getByRole("button", { name: "Go to next page" }).click();
    await expect(pagination).toContainText("Page 3 of 4");

    await section.getByTestId("state-restore").click();
    await expect(pagination).toContainText("Page 2 of 4");
    await expect(status).toContainText("Restored page 2");
  });
});
