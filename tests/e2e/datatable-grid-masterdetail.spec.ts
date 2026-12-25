import { expect, test, type Page } from "@playwright/test";
import { example, openDocs, watchErrors } from "./helpers";

function gridSection(page: Page, title: string) {
  return example(page, title);
}

test.describe("data table grid and master-detail", () => {
  test("split master-detail loads async details, switches rows and resizes", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "data-table", "data-table");

    const card = gridSection(page, "Master-Detail Split and Async Detail");
    const table = card.locator("[data-slot='data-table']");
    const panel = table.locator("[data-slot='data-table-detail-panel']");

    await expect(panel).toBeVisible();
    await expect(panel).toContainText("Select a row to view details.");

    const first = table.locator("tbody tr[data-row-key='m5gr84i9']");
    await first.click();
    await expect(panel.locator("[data-testid='split-detail']")).toContainText("ken99@example.com");
    await expect(first).toHaveAttribute("data-active-row", "true");

    const second = table.locator("tbody tr[data-row-key='3u1reuv4']");
    await second.click();
    await expect(panel.locator("[data-testid='split-detail']")).toContainText("Abe45@example.com");
    await expect(second).toHaveAttribute("data-active-row", "true");
    await expect(first).not.toHaveAttribute("data-active-row", "true");

    const widthBefore = await panel.evaluate((element) => element.getBoundingClientRect().width);
    await panel.locator("[data-slot='data-table-detail-resizer']").focus();
    await page.keyboard.press("ArrowLeft");
    await expect
      .poll(async () => panel.evaluate((element) => element.getBoundingClientRect().width))
      .toBeGreaterThan(widthBefore);

    await panel.locator("[data-slot='data-table-detail-close']").click();
    await expect(panel).toContainText("Select a row to view details.");
    await expect(second).not.toHaveAttribute("data-active-row", "true");

    // After closing, the expander reports collapsed; expanding it reopens the same panel.
    const expander = second.locator("button[aria-controls]");
    await expect(expander).toHaveAttribute("aria-expanded", "false");
    await expander.click();
    await expect(panel.locator("[data-testid='split-detail']")).toContainText("Abe45@example.com");
    await expect(expander).toHaveAttribute("aria-expanded", "true");
    await expect(expander).toHaveAttribute("aria-controls", await panel.getAttribute("id") ?? "");

    expect(errors).toEqual([]);
  });

  test("grid cell range, clipboard copy/paste, fill, undo/redo and row pinning", async ({ page, context }) => {
    const errors = watchErrors(page);
    await context.grantPermissions(["clipboard-read", "clipboard-write"]);
    await openDocs(page, "data-table", "data-table");

    const card = gridSection(page, "Grid: Range, Clipboard, Fill, Undo and Row Pinning");
    const demo = card.locator("[data-testid='grid-demo']");
    const table = demo.locator("[data-slot='data-table']");
    const row = (id: string) => table.locator(`tbody tr[data-row-key='${id}']`);
    const cell = (id: string, column: string) => row(id).locator(`td[data-column-id='${column}']`);
    const panel = table.locator("[data-slot='data-table-detail-panel']");

    await expect(row("m5gr84i9")).toBeVisible();
    await demo.scrollIntoViewIfNeeded();

    // 1. Drag a 2x2 range from email/row1 to amount/row2.
    const startBox = await cell("m5gr84i9", "email").boundingBox();
    const endBox = await cell("3u1reuv4", "amount").boundingBox();
    expect(startBox).not.toBeNull();
    expect(endBox).not.toBeNull();
    await page.mouse.move(startBox!.x + startBox!.width / 2, startBox!.y + startBox!.height / 2);
    await page.mouse.down();
    await page.mouse.move(endBox!.x + endBox!.width / 2, endBox!.y + endBox!.height / 2, { steps: 6 });
    await page.mouse.up();

    await expect(table.locator("td[data-range-selected='true']")).toHaveCount(4);
    await expect(cell("3u1reuv4", "amount")).toHaveAttribute("data-range-focus", "true");
    await expect(cell("3u1reuv4", "amount").locator("[data-slot='data-table-fill-handle']")).toBeVisible();

    // 2. Ctrl+C copies the range as TSV using the data-cell-value payload.
    const normalizedClipboard = async () =>
      (await page.evaluate(() => navigator.clipboard.readText())).replace(/\r\n/g, "\n");
    await page.keyboard.press("Control+c");
    await expect
      .poll(normalizedClipboard)
      .toBe("ken99@example.com\t316\nAbe45@example.com\t242");

    // The Copy button uses the same selection.
    await demo.getByTestId("grid-copy").click();
    await expect(demo.getByTestId("grid-status")).toContainText("Copied the selected cells.");
    await expect
      .poll(normalizedClipboard)
      .toBe("ken99@example.com\t316\nAbe45@example.com\t242");

    // 3. Paste a 2x2 block into email/amount of the third row.
    await cell("derv1ws0", "email").click();
    await page.evaluate(() =>
      navigator.clipboard.writeText("paste1@example.com\t555\npaste2@example.com\t666"),
    );
    await page.keyboard.press("Control+v");
    await expect(cell("derv1ws0", "email")).toContainText("paste1@example.com");
    await expect(cell("derv1ws0", "amount")).toContainText("555");
    await expect(cell("5kma53ae", "email")).toContainText("paste2@example.com");
    await expect(cell("5kma53ae", "amount")).toContainText("666");
    await expect(demo.getByTestId("grid-status")).toContainText("Pasted 4 cell(s)");

    // 4. Fill the email of the third row down to the fifth row with the fill handle.
    await cell("derv1ws0", "email").click();
    const handle = cell("derv1ws0", "email").locator("[data-slot='data-table-fill-handle']");
    await expect(handle).toBeVisible();
    const handleBox = await handle.boundingBox();
    await cell("bhqecj4p", "email").scrollIntoViewIfNeeded();
    const targetBox = await cell("bhqecj4p", "email").boundingBox();
    expect(handleBox).not.toBeNull();
    expect(targetBox).not.toBeNull();
    await page.mouse.move(handleBox!.x + handleBox!.width / 2, handleBox!.y + handleBox!.height / 2);
    await page.mouse.down();
    await page.mouse.move(
      targetBox!.x + targetBox!.width / 2,
      targetBox!.y + targetBox!.height / 2,
      { steps: 8 },
    );
    await page.mouse.up();
    await expect(cell("5kma53ae", "email")).toContainText("paste1@example.com");
    await expect(cell("bhqecj4p", "email")).toContainText("paste1@example.com");
    await expect(demo.getByTestId("grid-status")).toContainText("Filled 2 cell(s)");

    // 5. Double-click inline edit + undo/redo buttons.
    const editCell = cell("bhqecj4p", "email");
    await editCell.dblclick();
    const editor = editCell.locator("input[aria-label='Edit grid email']");
    await expect(editor).toBeVisible();
    await editor.fill("edited-grid@example.com");
    await editor.press("Enter");
    await expect(editCell).toContainText("edited-grid@example.com");

    await demo.getByTestId("grid-undo").click();
    await expect(editCell).toContainText("paste1@example.com");
    await demo.getByTestId("grid-redo").click();
    await expect(editCell).toContainText("edited-grid@example.com");

    // 6. Row pinning through the public PinRowAsync method.
    await demo.getByTestId("grid-pin-first").click();
    await expect(row("m5gr84i9")).toHaveAttribute("data-pinned-row", "top");
    await expect(demo.getByTestId("grid-status")).toContainText("Pinned rows");
    await expect(table.locator("tbody tr[data-pinned-row='top']")).toHaveCount(1);

    await demo.getByTestId("grid-unpin").click();
    await expect(table.locator("tbody tr[data-pinned-row]")).toHaveCount(0);

    // 7. Clicking a row in the grid opens the async split detail.
    await row("derv1ws0").click();
    await expect(panel.locator("[data-testid='split-detail']")).toContainText("derv1ws0");

    expect(errors).toEqual([]);
  });
});
