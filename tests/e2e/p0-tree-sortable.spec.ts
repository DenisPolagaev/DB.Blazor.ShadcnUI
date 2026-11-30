import { expect, test } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * P0 #9 Tree and #10 Sortable. The docs pages are the real integration point: the tree drives its
 * keyboard model through Blazor, and the sortable reports the final order only after the JS module
 * has moved the DOM nodes.
 */
test.describe("tree and sortable", () => {
  test("tree expands a branch and exposes the nested group", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "tree", "tree");

    const tree = firstPreviewBody(page).locator("[data-slot='tree']").first();
    const src = tree.locator("[data-tree-key='src']");

    await expect(src).toHaveAttribute("aria-expanded", "false");
    await src.locator("[data-slot='tree-item-toggle']").click();

    await expect(src).toHaveAttribute("aria-expanded", "true");
    await expect(tree.locator("[data-slot='tree-group']").first()).toBeVisible();
    await expect(tree.locator("[data-tree-key='app']")).toBeVisible();

    await src.locator("[data-slot='tree-item-toggle']").click();
    await expect(src).toHaveAttribute("aria-expanded", "false");
    await expect(tree.locator("[data-tree-key='app']")).toHaveCount(0);

    expect(errors).toEqual([]);
  });

  test("tree selects a node with the pointer and marks it aria-selected", async ({ page }) => {
    await openDocs(page, "tree", "tree");

    const tree = firstPreviewBody(page).locator("[data-slot='tree']").first();
    await tree.locator("[data-tree-key='src'] [data-slot='tree-item-toggle']").click();
    const app = tree.locator("[data-tree-key='app']");

    await app.click();

    await expect(app).toHaveAttribute("aria-selected", "true");
    await expect(tree.locator("[data-tree-key='package']")).toHaveAttribute("aria-selected", "false");
    await expect(page.locator(".docs-preview-block").first()).toContainText("Selected: app");
  });

  test("sortable reorders with the mouse and reports the new order", async ({ page }) => {
    await openDocs(page, "sortable", "sortable");

    const sortable = firstPreviewBody(page).locator("[data-slot='sortable']").first();
    const items = sortable.locator("[data-slot='sortable-item']");
    await expect(items).toHaveCount(4);
    await expect(items.nth(0)).toHaveAttribute("data-id", "design");
    await expect(items.nth(1)).toHaveAttribute("data-id", "implement");

    const first = await items.nth(0).boundingBox();
    const second = await items.nth(1).boundingBox();
    expect(first).not.toBeNull();
    expect(second).not.toBeNull();
    if (!first || !second) {
      return;
    }

    await page.mouse.move(first.x + first.width / 2, first.y + first.height / 2);
    await page.mouse.down();
    await page.mouse.move(second.x + second.width / 2, second.y + second.height * 0.9, { steps: 10 });
    await page.mouse.up();

    await expect.poll(async () => items.nth(0).getAttribute("data-id")).toBe("implement");
    await expect(items.nth(1)).toHaveAttribute("data-id", "design");
  });

  test("sortable reorders with the keyboard and announces the move", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "sortable", "sortable");

    const sortable = firstPreviewBody(page).locator("[data-slot='sortable']").first();
    const items = sortable.locator("[data-slot='sortable-item']");
    const first = items.nth(0);
    await first.focus();
    await expect(first).toBeFocused();

    await page.keyboard.press("Space");
    await expect(first).toHaveAttribute("data-dragging", "true");
    await page.keyboard.press("ArrowDown");
    await page.keyboard.press("Space");

    await expect
      .poll(async () => (await first.getAttribute("data-dragging")) ?? "false")
      .toBe("false");
    await expect.poll(async () => items.nth(0).getAttribute("data-id")).toBe("implement");
    await expect(items.nth(1)).toHaveAttribute("data-id", "design");

    // The live region receives the drop announcement.
    const announcement = sortable.locator("[data-slot='sortable-announcement']");
    await expect(announcement).not.toBeEmpty();

    expect(errors).toEqual([]);
  });
});
