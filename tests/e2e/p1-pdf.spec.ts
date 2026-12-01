import { expect, test } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * P1 #28 PdfDocument and the document primitives. The docs page is the integration point: the
 * invoice composite must render its line-item table and three summary rows from server markup,
 * and the print button must reach the browser's own `window.print()` through JS interop.
 */
test.describe("pdf document", () => {
  test("invoice renders the line-item table and summary totals", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "pdf-document", "pdf-document");

    const body = firstPreviewBody(page);
    const document = body.locator("[data-slot='pdf-document']").first();
    await expect(document).toBeVisible();
    await expect(document).toHaveAttribute("data-page-size", "a4");
    await expect(document.locator("[data-slot='pdf-page']").first()).toBeVisible();

    const invoice = body.locator("[data-slot='pdf-invoice']").first();
    await expect(invoice).toBeVisible();
    await expect(invoice.locator("[data-slot='pdf-header-title']")).toHaveText("Invoice");
    await expect(invoice.locator("[data-slot='pdf-header-subtitle']")).toHaveText("INV-2026-001");

    const table = invoice.locator("[data-slot='pdf-table']");
    await expect(table).toBeVisible();
    await expect(table.locator("thead th")).toHaveText(["Description", "Qty", "Rate", "Amount"]);
    await expect(table.locator("tbody tr")).toHaveCount(3);

    const totals = invoice.locator("[data-slot='pdf-total']");
    await expect(totals).toHaveCount(3);
    await expect(totals.nth(0).locator("dd")).toHaveText("$36,250.00");
    await expect(totals.nth(1).locator("dd")).toHaveText("$2,537.50");
    await expect(totals.nth(2)).toHaveAttribute("data-emphasized", "true");
    await expect(totals.nth(2).locator("dd")).toHaveText("$38,787.50");

    await expect(document.locator("[data-slot='pdf-footer-page']")).toHaveText("Page 1 of 1");

    expect(errors).toEqual([]);
  });

  test("print button invokes window.print", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "pdf-document", "pdf-document");

    // Replace the browser dialog with a counter: the component calls the global `print` function
    // through JS interop, so stubbing it is enough to prove the round trip without opening a
    // native modal that Playwright cannot dismiss.
    await page.evaluate(() => {
      const state = window as unknown as { __printCalls?: number };
      state.__printCalls = 0;
      window.print = () => {
        state.__printCalls = (state.__printCalls ?? 0) + 1;
      };
    });

    const printButton = page.locator("[data-testid='pdf-print']").first();
    await expect(printButton).toBeVisible();
    await printButton.click();

    await expect
      .poll(async () => page.evaluate(() => (window as unknown as { __printCalls?: number }).__printCalls ?? 0))
      .toBeGreaterThan(0);

    expect(errors).toEqual([]);
  });
});
