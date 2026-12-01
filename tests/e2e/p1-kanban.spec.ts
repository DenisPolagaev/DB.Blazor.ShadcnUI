import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

test.describe("kanban", () => {
  test("renders columns, cards and column counts", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "kanban", "kanban");

    const root = firstPreviewBody(page).locator("[data-slot='kanban']").first();
    await expect(root).toHaveAttribute("data-orientation", "horizontal");
    await expect(root.locator("[data-slot='kanban-column']")).toHaveCount(3);
    await expect(root.locator("[data-slot='kanban-card']")).toHaveCount(4);
    await expect(
      root.locator("[data-slot='kanban-column'][data-column-id='backlog'] [data-slot='kanban-card']"),
    ).toHaveCount(2);
    await expect(
      root.locator("[data-slot='kanban-column'][data-column-id='backlog'] [data-slot='kanban-column-count']"),
    ).toContainText("2");
    await expect(root.locator("[data-slot='kanban-add-card']")).toHaveCount(3);

    expect(errors).toEqual([]);
  });

  test("adds a card from the column footer", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "kanban", "kanban");

    const wrapping = example(page, "Add Card").locator("[data-slot='kanban']").first();
    const ideas = wrapping.locator("[data-slot='kanban-column'][data-column-id='ideas']");
    await expect(ideas.locator("[data-slot='kanban-card']")).toHaveCount(1);

    await ideas.locator("[data-slot='kanban-add-card']").click();
    await expect(ideas.locator("[data-slot='kanban-card']")).toHaveCount(2);

    expect(errors).toEqual([]);
  });
});
