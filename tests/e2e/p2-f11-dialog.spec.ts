import { expect, test, type Page } from "@playwright/test";
import { openDocs, watchErrors } from "./helpers";

/**
 * P2 F11: the DialogOptions size/side/drag surface of the dialog service. The examples live in the
 * "Dialog Service" card on the Dialog docs page; every panel is the existing ResponsiveDialog, so
 * the overlay/focus/exit behaviour is the component's.
 */
test.describe("dialog options", () => {
  test.beforeEach(async ({ page }) => {
    await openDocs(page, "dialog", "dialog-trigger");
  });

  const panel = (page: Page) => page.locator("[data-slot='dialog-content']").first();

  test("sized dialog applies the inline width and height", async ({ page }) => {
    const errors = watchErrors(page);

    await page.locator("[data-slot='dialog-service-sized']").click();

    const content = panel(page);
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");
    await expect(content).toHaveAttribute("data-side", "center");
    await expect(content).toHaveAttribute("style", /width:\s*640px/);
    await expect(content).toHaveAttribute("style", /height:\s*360px/);
    await expect(content).toHaveAttribute("style", /min-width:\s*320px/);

    await expect
      .poll(async () => {
        const box = await content.boundingBox();
        return box ? `${Math.round(box.width)}x${Math.round(box.height)}` : "none";
      })
      .toBe("640x360");

    // AutoFocusFirstElement puts focus inside the panel, which also proves the modal binding is live.
    await expect
      .poll(() => page.evaluate(() => !!document.activeElement?.closest("[data-slot='dialog-content']")))
      .toBe(true);

    await page.keyboard.press("Escape");
    await expect(page.locator("[data-slot='dialog-content']")).toHaveCount(0, { timeout: 5_000 });
    expect(errors).toEqual([]);
  });

  test("end side sheet docks to the right edge with its own width", async ({ page }) => {
    await page.locator("[data-slot='dialog-service-side']").click();

    const content = panel(page);
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-side", "end");

    // The opening zoom animation scales the panel; wait for it before measuring the width.
    await page.waitForTimeout(400);

    const viewport = page.viewportSize() ?? { width: 1440, height: 960 };
    await expect
      .poll(async () => {
        const box = await content.boundingBox();
        return box ? Math.round(box.x + box.width) : -1;
      })
      .toBeGreaterThanOrEqual(viewport.width - 2);

    const box = await content.boundingBox();
    expect(box).not.toBeNull();
    expect(Math.round(box!.width)).toBe(420);

    await content.locator("[data-slot='dialog-confirm']").click();
    await expect(page.locator("[data-slot='dialog-service-result']")).toHaveText("Side sheet: closed");
    await expect(page.locator("[data-slot='dialog-content']")).toHaveCount(0, { timeout: 5_000 });
  });

  test("draggable and resizable panel keeps the rectangle the user left", async ({ page }) => {
    await page.locator("[data-slot='dialog-service-drag']").click();

    const content = panel(page);
    await expect(content).toBeVisible();

    const dragHandle = content.locator("[data-slot='dialog-drag-handle']");
    await expect(dragHandle).toBeVisible();

    // Let the opening zoom/fade finish: measuring a transformed panel would shift the expected x.
    await page.waitForTimeout(400);

    const before = await content.boundingBox();
    expect(before).not.toBeNull();

    const handleBox = await dragHandle.boundingBox();
    expect(handleBox).not.toBeNull();
    await page.mouse.move(handleBox!.x + handleBox!.width / 2, handleBox!.y + handleBox!.height / 2);
    await page.mouse.down();
    await page.mouse.move(handleBox!.x + handleBox!.width / 2 - 120, handleBox!.y + handleBox!.height / 2 + 50, {
      steps: 8,
    });
    await page.mouse.up();

    await expect
      .poll(async () => Math.round((await content.boundingBox())?.x ?? -1))
      .toBe(Math.round(before!.x - 120));
    await expect
      .poll(async () => Math.round((await content.boundingBox())?.y ?? -1))
      .toBe(Math.round(before!.y + 50));

    const resizeHandle = content.locator("[data-slot='dialog-resize-handle'][data-axis='se']");
    await expect(resizeHandle).toBeVisible();
    const resizeBox = await resizeHandle.boundingBox();
    expect(resizeBox).not.toBeNull();
    const dragged = await content.boundingBox();
    expect(dragged).not.toBeNull();

    await page.mouse.move(resizeBox!.x + resizeBox!.width / 2, resizeBox!.y + resizeBox!.height / 2);
    await page.mouse.down();
    await page.mouse.move(resizeBox!.x + resizeBox!.width / 2 + 80, resizeBox!.y + resizeBox!.height / 2 + 40, {
      steps: 8,
    });
    await page.mouse.up();

    await expect
      .poll(async () => Math.round((await content.boundingBox())?.width ?? -1))
      .toBe(Math.round(dragged!.width + 80));
    await expect
      .poll(async () => Math.round((await content.boundingBox())?.height ?? -1))
      .toBe(Math.round(dragged!.height + 40));

    await content.locator("[data-slot='dialog-confirm']").click();
    await expect(page.locator("[data-slot='dialog-service-result']")).toHaveText("Drag: closed");
    await expect(page.locator("[data-slot='dialog-content']")).toHaveCount(0, { timeout: 5_000 });
  });
});
