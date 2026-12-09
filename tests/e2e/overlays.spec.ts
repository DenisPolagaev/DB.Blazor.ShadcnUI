import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, readPanel, samplePanel, watchErrors, watchPanel } from "./helpers";

/**
 * Overlay behaviour in the real browser: open from the trigger, focus/escape/outside-click,
 * and the two-phase exit animation (`data-state=closed` must be observable before removal).
 */
test.describe("overlays", () => {
  test("dialog opens, traps focus, closes with its exit animation", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "dialog", "dialog-trigger");
    const body = firstPreviewBody(page);

    await body.locator("[data-slot='dialog-trigger']").click();
    const content = page.locator("[data-slot='dialog-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");
    await expect(page.locator("[data-slot='dialog-overlay']").first()).toBeVisible();
    await expect(content).toHaveAttribute("aria-modal", "true");

    const enterAnimation = await content.evaluate((element) => getComputedStyle(element).animationName);
    expect(enterAnimation).not.toBe("none");

    // Radix moves focus into the dialog; Tab must cycle inside it.
    for (let i = 0; i < 6; i++) {
      await page.keyboard.press("Tab");
      expect(
        await page.evaluate(() => {
          const panel = document.querySelector("[data-slot='dialog-content']");
          return panel ? panel.contains(document.activeElement) : false;
        }),
      ).toBe(true);
    }

    await watchPanel(page, "[data-slot='dialog-content']");
    await content.locator("[data-slot='dialog-close']").click();
    await page.waitForTimeout(800);
    const sample = await readPanel(page);
    expect(sample.states).toContain("closed");
    expect(sample.states).toContain("removed");
    expect(sample.animations.some((name) => name !== "none")).toBe(true);
    expect(errors).toEqual([]);
  });

  test("dialog closes on Escape", async ({ page }) => {
    await openDocs(page, "dialog", "dialog-trigger");
    await firstPreviewBody(page).locator("[data-slot='dialog-trigger']").click();
    await expect(page.locator("[data-slot='dialog-content']")).toBeVisible();

    // The Escape listener is attached by `dp-shadcn.js` after the panel renders; the focus trap
    // moving focus inside the content is the signal that the binding is live.
    await expect
      .poll(() => page.evaluate(() => !!document.activeElement?.closest("[data-slot='dialog-content']")))
      .toBe(true);

    await page.keyboard.press("Escape");
    await expect(page.locator("[data-slot='dialog-content']")).toHaveCount(0);
  });

  test("alert dialog requires an explicit action and never closes from the overlay", async ({ page }) => {
    await openDocs(page, "alert-dialog", "alert-dialog-trigger");
    const body = firstPreviewBody(page);

    await body.locator("[data-slot='alert-dialog-trigger']").click();
    const content = page.locator("[data-slot='alert-dialog-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("role", "alertdialog");

    await page.locator("[data-slot='alert-dialog-overlay']").first().click({ position: { x: 5, y: 5 } });
    await expect(content).toBeVisible();

    await content.locator("[data-slot='alert-dialog-cancel']").click();
    await expect(page.locator("[data-slot='alert-dialog-content']")).toHaveCount(0);
  });

  test("sheet slides in and out with the exit animation", async ({ page }) => {
    await openDocs(page, "sheet", "sheet-trigger");
    const body = firstPreviewBody(page);

    await body.locator("[data-slot='sheet-trigger']").click();
    const content = page.locator("[data-slot='sheet-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");
    await expect(content).toHaveAttribute("data-side", /.+/);

    const enterAnimation = await content.evaluate((element) => getComputedStyle(element).animationName);
    expect(enterAnimation).not.toBe("none");

    await content.locator("[data-slot='sheet-close']").click();
    const sample = await samplePanel(page, "[data-slot='sheet-content']", 40);
    expect(sample.states).toContain("closed");
    expect(sample.states).toContain("removed");
    expect(sample.animations.some((name) => name !== "none")).toBe(true);
  });

  test("drawer closes from its overlay", async ({ page }) => {
    await openDocs(page, "drawer", "drawer-trigger");
    const body = firstPreviewBody(page);

    await body.locator("[data-slot='drawer-trigger']").click();
    const content = page.locator("[data-slot='drawer-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");

    const enterAnimation = await content.evaluate((element) => getComputedStyle(element).animationName);
    expect(enterAnimation).not.toBe("none");

    await page.locator("[data-slot='drawer-overlay']").first().click({ position: { x: 5, y: 5 } });
    await expect(page.locator("[data-slot='drawer-content']")).toHaveCount(0);
  });

  test("drawer closes on a swipe past the threshold", async ({ page }) => {
    await openDocs(page, "drawer", "drawer-trigger");
    const body = firstPreviewBody(page);

    await body.locator("[data-slot='drawer-trigger']").click();
    const content = page.locator("[data-slot='drawer-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-swipe-direction", "down");

    const handle = content.locator("[data-slot='drawer-swipe-handle']");
    await expect(handle).toBeVisible();

    const panelBox = await content.boundingBox();
    const handleBox = await handle.boundingBox();
    expect(panelBox).not.toBeNull();
    expect(handleBox).not.toBeNull();
    if (!panelBox || !handleBox) {
      return;
    }

    const startX = handleBox.x + handleBox.width / 2;
    const startY = handleBox.y + handleBox.height / 2;
    await page.mouse.move(startX, startY);
    await page.mouse.down();
    await page.mouse.move(startX, startY + panelBox.height * 0.7, { steps: 16 });
    await page.mouse.up();

    await expect(page.locator("[data-slot='drawer-content']")).toHaveCount(0, { timeout: 4000 });
  });

  test("drawer snap points expand from half height to the full page", async ({ page }) => {
    await openDocs(page, "drawer", "drawer-trigger");

    await page.getByRole("button", { name: "Open snap drawer" }).first().click();
    const content = page.locator("[data-slot='drawer-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-snap-points", "");
    await expect(content).not.toHaveAttribute("data-expanded", "");

    // The opening animation settles at the first snap point (half the viewport).
    await page.waitForTimeout(450);

    const handle = content.locator("[data-slot='drawer-swipe-handle']");
    const panelBox = await content.boundingBox();
    const handleBox = await handle.boundingBox();
    expect(panelBox).not.toBeNull();
    expect(handleBox).not.toBeNull();
    if (!panelBox || !handleBox) {
      return;
    }

    const startX = handleBox.x + handleBox.width / 2;
    const startY = handleBox.y + handleBox.height / 2;
    await page.mouse.move(startX, startY);
    await page.mouse.down();
    await page.mouse.move(startX, Math.max(10, startY - panelBox.height * 0.45), { steps: 18 });
    await page.mouse.up();

    await expect(content).toHaveAttribute("data-expanded", "", { timeout: 4000 });
  });

  test("popover opens and closes on outside click / Escape", async ({ page }) => {
    await openDocs(page, "popover", "popover-trigger");
    const body = firstPreviewBody(page);

    await body.locator("[data-slot='popover-trigger']").click();
    await expect(page.locator("[data-slot='popover-content']").first()).toBeVisible();

    await page.keyboard.press("Escape");
    await expect(page.locator("[data-slot='popover-content']")).toHaveCount(0);

    await body.locator("[data-slot='popover-trigger']").click();
    await expect(page.locator("[data-slot='popover-content']").first()).toBeVisible();
    await page.locator("h1.docs-title").click();
    await expect(page.locator("[data-slot='popover-content']")).toHaveCount(0);
  });

  test("select drops its options on the trigger and closes on Escape", async ({ page }) => {
    await openDocs(page, "select", "select-trigger");
    const card = example(page, "Basic");
    const content = card.locator("[data-slot='select-content']");

    await expect(content).toHaveAttribute("data-state", "closed");
    await card.locator("[data-slot='select-trigger']").click();

    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");
    await expect(content.locator("[role='option']").first()).toBeVisible();

    await page.keyboard.press("Escape");
    await expect(content).toHaveAttribute("data-state", "closed");
    await expect(content).toBeHidden();
  });

  test("tooltip opens on hover and closes when the pointer leaves", async ({ page }) => {
    await openDocs(page, "tooltip", "tooltip-trigger");
    const trigger = firstPreviewBody(page).locator("[data-slot='tooltip-trigger'] button").first();

    await trigger.hover();
    const content = page.locator("[data-slot='tooltip-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");
    await expect(content).toHaveAttribute("role", "tooltip");
    const enterAnimation = await content.evaluate((element) => getComputedStyle(element).animationName);
    expect(enterAnimation).not.toBe("none");

    await page.mouse.move(5, 5);
    await expect(page.locator("[data-slot='tooltip-content']")).toHaveCount(0);
  });

  test("hover card opens on hover", async ({ page }) => {
    await openDocs(page, "hover-card", "hover-card-trigger");
    const trigger = firstPreviewBody(page).locator("[data-slot='hover-card-trigger'] a").first();

    await trigger.hover();
    const content = page.locator("[data-slot='hover-card-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");

    await page.mouse.move(5, 5);
    await expect(page.locator("[data-slot='hover-card-content']")).toHaveCount(0);
  });

  test("hover card stays open while the pointer is over its panel", async ({ page }) => {
    await openDocs(page, "hover-card", "hover-card-trigger");
    const trigger = firstPreviewBody(page).locator("[data-slot='hover-card-trigger'] a").first();

    await trigger.hover();
    const content = page.locator("[data-slot='hover-card-content']").first();
    await expect(content).toBeVisible();

    // The content is part of the hover area (Radix's grace area): moving onto it must reset the
    // close timer, otherwise links and text inside the card are unreachable.
    const box = await content.boundingBox();
    expect(box).not.toBeNull();
    await page.mouse.move(box!.x + box!.width / 2, box!.y + box!.height / 2);
    await page.waitForTimeout(900); // more than the default 300 ms CloseDelay
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");
  });

  test("dropdown menu selects an item and closes", async ({ page }) => {
    await openDocs(page, "dropdown-menu", "dropdown-menu-trigger");
    const body = firstPreviewBody(page);

    await body.locator("[data-slot='dropdown-menu-trigger']").click();
    await expect(page.locator("[data-slot='dropdown-menu-content']").first()).toBeVisible();
    await expect(page.locator("[data-slot='dropdown-menu-content']").first()).toHaveAttribute("data-state", "open");

    await page.locator("[data-slot='dropdown-menu-item']").first().click();
    await expect(page.locator("[data-slot='dropdown-menu-content']")).toHaveCount(0);
  });

  test("context menu opens at the pointer and closes on selection", async ({ page }) => {
    await openDocs(page, "context-menu", "context-menu-trigger");
    const trigger = firstPreviewBody(page).locator("[data-slot='context-menu-trigger']").first();

    await trigger.click({ button: "right" });
    const content = page.locator("[data-slot='context-menu-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");

    const rect = await content.boundingBox();
    expect(rect).not.toBeNull();
    expect(rect!.x).toBeGreaterThan(0);
    expect(rect!.y).toBeGreaterThan(0);

    await content.locator("[data-slot='context-menu-item']").first().click();
    await expect(page.locator("[data-slot='context-menu-content']")).toHaveCount(0);
  });

  test("menubar keeps one menu open and switches it", async ({ page }) => {
    await openDocs(page, "menubar", "menubar-trigger");
    const body = firstPreviewBody(page);
    const triggers = body.locator("[data-slot='menubar-trigger']");

    await triggers.nth(0).click();
    await expect(triggers.nth(0)).toHaveAttribute("data-state", "open");
    await expect(page.locator("[data-slot='menubar-content'][data-state='open']").first()).toBeVisible();

    await triggers.nth(1).click();
    await expect(triggers.nth(0)).toHaveAttribute("data-state", "closed");
    await expect(triggers.nth(1)).toHaveAttribute("data-state", "open");
  });

  test("Escape closes only the menu layered inside a dialog", async ({ page }) => {
    await openDocs(page, "dropdown-menu", "dropdown-menu-trigger");
    const section = example(page, "In Dialog");

    await section.locator("[data-slot='dialog-trigger'] button").first().click();
    await expect(page.locator("[data-slot='dialog-content']")).toBeVisible();

    await page.locator("[data-slot='dialog-content'] [data-slot='dropdown-menu-trigger']").click();
    await expect(page.locator("[data-slot='dropdown-menu-content']").first()).toBeVisible();

    // One Escape closes the innermost layer only; the dialog must stay open for the next press.
    await page.keyboard.press("Escape");
    await expect(page.locator("[data-slot='dropdown-menu-content']")).toHaveCount(0);
    await expect(page.locator("[data-slot='dialog-content']")).toBeVisible();

    await page.keyboard.press("Escape");
    await expect(page.locator("[data-slot='dialog-content']")).toHaveCount(0);
  });

  test("sonner toast enters and leaves with its animation", async ({ page }) => {    await openDocs(page, "sonner", "toaster");
    const body = firstPreviewBody(page);
    const errors = watchErrors(page);

    await body.getByRole("button", { name: "Show toast" }).click();
    const toast = page.locator("[data-slot='sonner-toast']").first();
    await expect(toast).toBeVisible();
    await expect(toast).toHaveAttribute("data-state", "open");
    const enterAnimation = await toast.evaluate((element) => getComputedStyle(element).animationName);
    expect(enterAnimation).not.toBe("none");

    await toast.getByRole("button", { name: "Close" }).click();
    const sample = await samplePanel(page, "[data-slot='sonner-toast']", 30);
    expect(sample.states).toContain("closed");
    expect(sample.states).toContain("removed");
    expect(errors).toEqual([]);
  });
});
