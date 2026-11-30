import { expect, test } from "@playwright/test";
import { example, openDocs } from "./helpers";

/**
 * F4/F5 on the Data Table docs page: the aggregate footer (which spans every filtered row, not
 * just the visible page), the per-group footer and the consumer-owned CSV download.
 */
test.describe("data table footer and export", () => {
  test.beforeEach(async ({ page }) => {
    await openDocs(page, "data-table", "data-table");
  });

  test("footer totals cover every filtered row while the page shows five", async ({ page }) => {
    const section = example(page, "Footer Aggregates");
    const footer = section.locator("[data-slot='data-table-footer']");

    await expect(section.locator("tbody [data-slot='table-row']")).toHaveCount(5);
    await expect(footer).toBeVisible();
    await expect(footer.locator("[data-slot='data-table-footer-cell'][data-aggregate='count']"))
      .toContainText("10");
    await expect(footer.locator("[data-slot='data-table-footer-cell'][data-aggregate='sum']"))
      .toContainText("4,541");
  });

  test("group footer scopes the sum to each group", async ({ page }) => {
    const section = example(page, "Group Footer");
    const groupFooters = section.locator("[data-slot='data-table-group-footer']");

    await expect(groupFooters).toHaveCount(4);
    await expect(
      section.locator("[data-slot='data-table-group-footer'][data-group='success'] [data-aggregate='sum']"),
    ).toContainText("1,799");
    await expect(
      section.locator("[data-slot='data-table-group-footer'][data-group='pending'] [data-aggregate='sum']"),
    ).toContainText("128");
  });

  test("export button returns CSV content and a download link", async ({ page }) => {
    const section = example(page, "Export CSV and Excel");

    await section.getByRole("button", { name: "Export CSV" }).click();

    const preview = section.locator("[data-testid='csv-preview']");
    await expect(preview).toContainText("Status,Email,Amount");
    await expect(preview).toContainText("ken99@example.com");
    await expect(section.locator("[data-testid='export-status']")).toContainText("CSV: 10 rows");

    const link = section.locator("a[download='payments.csv']");
    await expect(link).toHaveAttribute("href", /^data:text\/csv/);

    const downloadPromise = page.waitForEvent("download");
    await link.click();
    const download = await downloadPromise;
    expect(download.suggestedFilename()).toBe("payments.csv");
  });
});
