import { expect, test, type Locator, type Page } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

type OverlayCase = {
  slug: string;
  slot: string;
  trigger: string;
  content: string;
  action: "click" | "hover" | "right" | "fill";
};

const CASES: OverlayCase[] = [
  { slug: "tooltip", slot: "tooltip-trigger", trigger: "[data-slot='tooltip-trigger'] button", content: "[data-slot='tooltip-content']", action: "hover" },
  { slug: "popover", slot: "popover-trigger", trigger: "[data-slot='popover-trigger']", content: "[data-slot='popover-content']", action: "click" },
  { slug: "dropdown-menu", slot: "dropdown-menu-trigger", trigger: "[data-slot='dropdown-menu-trigger']", content: "[data-slot='dropdown-menu-content']", action: "click" },
  { slug: "context-menu", slot: "context-menu-trigger", trigger: "[data-slot='context-menu-trigger']", content: "[data-slot='context-menu-content']", action: "right" },
  { slug: "menubar", slot: "menubar-trigger", trigger: "[data-slot='menubar-trigger']", content: "[data-slot='menubar-content']", action: "click" },
  { slug: "select", slot: "select-trigger", trigger: "[data-slot='select-trigger']", content: "[data-slot='select-content']", action: "click" },
  { slug: "combobox", slot: "input-group", trigger: "input[role='combobox']", content: "[data-slot='combobox-content']", action: "fill" },
  { slug: "hover-card", slot: "hover-card-trigger", trigger: "[data-slot='hover-card-trigger'] a", content: "[data-slot='hover-card-content']", action: "hover" },
  { slug: "navigation-menu", slot: "navigation-menu-trigger", trigger: "[data-slot='navigation-menu-trigger']", content: "[data-slot='navigation-menu-content']", action: "click" },
  { slug: "dialog", slot: "dialog-trigger", trigger: "[data-slot='dialog-trigger']", content: "[data-slot='dialog-content']", action: "click" },
  { slug: "alert-dialog", slot: "alert-dialog-trigger", trigger: "[data-slot='alert-dialog-trigger']", content: "[data-slot='alert-dialog-content']", action: "click" },
  { slug: "sheet", slot: "sheet-trigger", trigger: "[data-slot='sheet-trigger']", content: "[data-slot='sheet-content']", action: "click" },
  { slug: "drawer", slot: "drawer-trigger", trigger: "[data-slot='drawer-trigger']", content: "[data-slot='drawer-content']", action: "click" },
  { slug: "date-picker", slot: "date-picker-trigger", trigger: "[data-slot='date-picker-trigger']", content: "[data-slot='popover-content']", action: "click" },
  { slug: "color-picker", slot: "color-picker", trigger: "[data-slot='color-picker-trigger']", content: "[data-slot='color-picker-content']", action: "click" },
  { slug: "emoji-picker", slot: "emoji-picker", trigger: "[data-slot='emoji-picker-trigger']", content: "[data-slot='emoji-picker-content']", action: "click" },
];

async function anchorRect(locator: Locator): Promise<{ x: number; y: number; width: number; height: number }> {
  return locator.evaluate((element) => {
    const target = getComputedStyle(element).display === "contents" ? (element.firstElementChild ?? element) : element;
    const rect = target.getBoundingClientRect();
    return { x: rect.x, y: rect.y, width: rect.width, height: rect.height };
  });
}

async function openOverlay(
  page: Page,
  entry: OverlayCase,
): Promise<{ trigger: Locator; before: { x: number; y: number; width: number; height: number } }> {
  await openDocs(page, entry.slug, entry.slot);
  const body = firstPreviewBody(page);
  const trigger = body.locator(entry.trigger).first();
  await trigger.evaluate((element) => {
    const target = getComputedStyle(element).display === "contents" ? (element.firstElementChild ?? element) : element;
    target.scrollIntoView({ block: "center", inline: "nearest" });
  });
  await page.waitForTimeout(100);
  const before = await anchorRect(trigger);

  if (entry.action === "hover") {
    await trigger.hover();
  } else if (entry.action === "right") {
    await trigger.click({ button: "right" });
  } else if (entry.action === "fill") {
    await trigger.fill("a");
  } else {
    await trigger.click();
  }

  await expect(page.locator(entry.content).first()).toBeVisible();
  // Wait for the enter animation (200 ms on dialogs/sheets) before measuring geometry:
  // a slide-in transform temporarily puts the panel a few pixels past the viewport edge.
  await page.waitForTimeout(250);

  return { trigger, before };
}

test.describe("overlay geometry", () => {
  test("every overlay opens inside the viewport without shifting the trigger", async ({ page }) => {
    test.setTimeout(180_000);
    const errors = watchErrors(page);
    const viewport = page.viewportSize()!;

    for (const entry of CASES) {
      await test.step(entry.slug, async () => {
        const { trigger, before } = await openOverlay(page, entry);
        const content = page.locator(entry.content).first();

        const geometry = await content.evaluate((element) => {
          const rect = element.getBoundingClientRect();
          const style = getComputedStyle(element);
          return {
            left: rect.left,
            top: rect.top,
            right: rect.right,
            bottom: rect.bottom,
            width: rect.width,
            height: rect.height,
            maxWidth: style.maxWidth,
            scrollWidth: element.scrollWidth,
            clientWidth: element.clientWidth,
          };
        });
        const pageWidth = await page.evaluate(() => ({
          scroll: document.documentElement.scrollWidth,
          client: document.documentElement.clientWidth,
        }));

        expect(geometry.left, entry.slug).toBeGreaterThanOrEqual(-1);
        expect(geometry.top, entry.slug).toBeGreaterThanOrEqual(-1);
        expect(geometry.right, entry.slug).toBeLessThanOrEqual(viewport.width + 1);
        expect(geometry.bottom, entry.slug).toBeLessThanOrEqual(viewport.height + 1);
        expect(geometry.width, entry.slug).toBeLessThanOrEqual(viewport.width + 1);
        expect(geometry.scrollWidth, entry.slug).toBeLessThanOrEqual(geometry.clientWidth + 1);
        expect(pageWidth.scroll, entry.slug).toBe(pageWidth.client);

        const after = await anchorRect(trigger);
        expect(after.x, `${entry.slug} trigger x`).toBeCloseTo(before.x, 0);
        expect(after.y, `${entry.slug} trigger y`).toBeCloseTo(before.y, 0);

        await page.keyboard.press("Escape");
      });
    }

    expect(errors).toEqual([]);
  });

  test("a popover near the bottom edge flips above the trigger instead of running offscreen", async ({ page }) => {
    await openDocs(page, "popover", "popover-trigger");
    const body = firstPreviewBody(page);
    const trigger = body.locator("[data-slot='popover-trigger']").first();

    await trigger.evaluate((element) => {
      const anchor = element.firstElementChild ?? element;
      anchor.style.position = "fixed";
      anchor.style.left = "600px";
      anchor.style.bottom = "4px";
      anchor.style.top = "auto";
      anchor.style.zIndex = "9999";
    });
    const box = await anchorRect(trigger);
    await page.mouse.click(box.x + box.width / 2, box.y + box.height / 2);

    const content = page.locator("[data-slot='popover-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-side", "top");

    const rect = await content.boundingBox();
    expect(rect).not.toBeNull();
    expect(rect!.y).toBeGreaterThanOrEqual(-1);
    expect(rect!.y + rect!.height).toBeLessThanOrEqual(page.viewportSize()!.height + 1);
  });

  test("a dropdown near the bottom edge flips above the trigger", async ({ page }) => {
    await openDocs(page, "dropdown-menu", "dropdown-menu-trigger");
    const body = firstPreviewBody(page);
    const trigger = body.locator("[data-slot='dropdown-menu-trigger']").first();

    await trigger.evaluate((element) => {
      const anchor = element.firstElementChild ?? element;
      anchor.style.position = "fixed";
      anchor.style.left = "600px";
      anchor.style.bottom = "4px";
      anchor.style.top = "auto";
      anchor.style.zIndex = "9999";
    });
    const box = await anchorRect(trigger);
    await page.mouse.click(box.x + box.width / 2, box.y + box.height / 2);

    const content = page.locator("[data-slot='dropdown-menu-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-side", "top");
  });

  test("a tooltip near the top edge flips below the trigger", async ({ page }) => {
    await openDocs(page, "tooltip", "tooltip-trigger");
    const trigger = firstPreviewBody(page).locator("[data-slot='tooltip-trigger'] button").first();

    await trigger.evaluate((element) => {
      element.style.position = "fixed";
      element.style.left = "600px";
      element.style.top = "4px";
      element.style.bottom = "auto";
      element.style.zIndex = "9999";
    });
    const box = await trigger.boundingBox();
    expect(box).not.toBeNull();
    await page.mouse.move(box!.x + box!.width / 2, box!.y + box!.height / 2);

    const content = page.locator("[data-slot='tooltip-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-side", "bottom");
  });
});
