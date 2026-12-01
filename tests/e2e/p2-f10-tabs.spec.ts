import { expect, test } from "@playwright/test";
import { example, openDocs, watchErrors } from "./helpers";

/**
 * The P2 Tabs extensions on the real docs page: closing a tab removes it and moves the selection,
 * the "More" overflow menu holds the triggers that do not fit, and a lazy panel mounts on its first
 * visit and stays mounted with KeepMounted.
 */
test.describe("P2 tabs", () => {
  test("closing a tab removes it and selects the next one", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "tabs", "tabs");
    const closable = example(page, "Closable");
    const triggers = closable.locator("[data-slot='tabs-trigger']");

    await expect(triggers).toHaveCount(3);
    await expect(triggers.nth(0)).toHaveAttribute("data-state", "active");

    await triggers.nth(0).hover();
    await triggers.nth(0).locator("[data-slot='tabs-close']").click();

    await expect(triggers).toHaveCount(2);
    await expect(triggers.nth(0)).toContainText("Analytics");
    await expect(triggers.nth(0)).toHaveAttribute("data-state", "active");

    expect(errors).toEqual([]);
  });

  test("the More menu exposes triggers hidden by overflow", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "tabs", "tabs");
    const overflow = example(page, "Overflow");
    const triggers = overflow.locator("[data-slot='tabs-trigger']");

    await expect(triggers).toHaveCount(6);
    await expect(overflow.locator("[data-slot='tabs-list']")).toHaveAttribute("data-overflow", "more");
    await expect(triggers.nth(4)).toBeHidden();

    const more = overflow.locator("[data-slot='tabs-more']");
    await expect(more).toBeVisible();
    await more.click();

    const items = page.locator("[data-slot='tabs-more-item']");
    await expect(items).toHaveCount(3);
    await expect(items.filter({ hasText: "Archive" })).toBeVisible();
    await items.filter({ hasText: "Archive" }).click();

    await expect(triggers).toHaveCount(6);
    await expect(overflow.locator("[data-slot='tabs-trigger'][data-state='active']")).toContainText("Archive");

    expect(errors).toEqual([]);
  });

  test("lazy panels mount on first visit and stay mounted", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "tabs", "tabs");
    const lazy = example(page, "Lazy");
    const triggers = lazy.locator("[data-slot='tabs-trigger']");
    const panels = lazy.locator("[data-slot='tabs-content']");

    await expect(panels).toHaveCount(1);
    await expect(panels.first()).toContainText("Account settings");

    await triggers.nth(1).click();
    await expect(panels).toHaveCount(2);
    await expect(panels.nth(1)).toContainText("Billing mounts");

    await triggers.nth(2).click();
    await expect(panels).toHaveCount(3);
    await expect(panels.nth(2)).toContainText("Security mounts");

    await triggers.nth(0).click();
    await expect(panels).toHaveCount(3);
    await expect(panels.nth(0)).toBeVisible();

    expect(errors).toEqual([]);
  });
});
