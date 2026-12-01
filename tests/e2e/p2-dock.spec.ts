import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * The Dock docs page: the data-driven preview, the composed examples, the tooltip wiring and the
 * pointer spring that `dp-dock.js` runs locally.
 */
test.describe("dock", () => {
  test("renders items, tooltips and the active dot", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "dock", "dock");

    const dock = firstPreviewBody(page).locator("[data-slot='dock']").first();
    await expect(dock).toHaveAttribute("data-position", "bottom");
    await expect(dock).toHaveAttribute("data-orientation", "horizontal");
    await expect(dock).toHaveAttribute("aria-label", "System dock");

    const triggers = dock.locator("[data-slot='dock-trigger']");
    await expect(triggers).toHaveCount(5);
    await expect(triggers.first()).toHaveAttribute("aria-label", "Finder");
    await expect(dock.locator("[data-slot='dock-item'][data-active='true']")).toHaveCount(1);
    await expect(dock.locator("[data-slot='dock-active']")).toHaveCount(1);
    await expect(dock.locator("[data-slot='dock-badge']")).toHaveText("4");

    await triggers.first().hover();
    const tooltip = dock.locator("[data-slot='dock-tooltip']").first();
    await expect(tooltip).toHaveAttribute("role", "tooltip");
    await expect(tooltip).toHaveText("Finder");
    await expect(tooltip).toHaveCSS("visibility", "visible");

    const vertical = example(page, "Vertical").locator("[data-slot='dock']").first();
    await expect(vertical).toHaveAttribute("data-orientation", "vertical");
    await expect(vertical.locator("[data-slot='dock-trigger']")).toHaveCount(3);

    expect(errors).toEqual([]);
  });

  test("magnifies the icon under the pointer and falls back on a narrow viewport", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "dock", "dock");

    const dock = firstPreviewBody(page).locator("[data-slot='dock']").first();
    await expect(dock).toHaveAttribute("data-dock-ready", "true");

    const item = dock.locator("[data-slot='dock-item']").nth(1);
    const trigger = item.locator("[data-slot='dock-trigger']");
    const box = await item.boundingBox();
    expect(box).not.toBeNull();

    await page.mouse.move(box!.x + box!.width / 2, box!.y + box!.height / 2);
    await expect
      .poll(
        async () =>
          parseFloat(
            await trigger.evaluate((element) =>
              getComputedStyle(element).getPropertyValue("--cn-dock-scale"),
            ),
          ),
        { timeout: 5_000 },
      )
      .toBeGreaterThan(1.2);

    await page.mouse.move(0, 0);
    await expect
      .poll(
        async () =>
          parseFloat(
            await trigger.evaluate((element) =>
              getComputedStyle(element).getPropertyValue("--cn-dock-scale") || "1",
            ),
          ),
        { timeout: 5_000 },
      )
      .toBeLessThan(1.05);

    await page.setViewportSize({ width: 500, height: 800 });
    await expect
      .poll(async () => trigger.evaluate((element) => getComputedStyle(element).transform), {
        timeout: 5_000,
      })
      .toBe("none");

    expect(errors).toEqual([]);
  });
});
