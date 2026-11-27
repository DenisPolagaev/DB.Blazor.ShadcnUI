import { expect, test, type Page } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * The docs pages render a named example as `<h3 class="docs-example-title">` followed by its
 * `.docs-preview` card.
 */
function examplePreview(page: Page, title: string) {
  return page
    .locator(`h3.docs-example-title:text-is("${title}")`)
    .locator("xpath=following-sibling::div[1]");
}

/**
 * The interaction gaps closed by the JS-parity pass. Each test drives the real docs page, so it
 * needs both the hydrated circuit and the browser-side engines in `dp-shadcn.js`.
 */
test.describe("interaction gaps", () => {
  test("tooltip stays open while the pointer is over the content", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "tooltip", "tooltip-trigger");

    const body = firstPreviewBody(page);
    const trigger = body.locator("[data-slot='tooltip-trigger'] button").first();
    await trigger.hover();

    const content = page.locator("[data-slot='tooltip-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");

    // Radix's hoverable content: the pointer crosses the grace area into the panel, which keeps
    // the tooltip open instead of closing it on the trigger's pointerleave.
    await content.hover();
    await page.waitForTimeout(400);
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");

    // Leaving the content (and its grace area towards the trigger) closes it.
    await page.mouse.move(5, 5);
    await expect(page.locator("[data-slot='tooltip-content']")).toHaveCount(0);
    expect(errors).toEqual([]);
  });

  test("dropdown menu typeahead focuses an item by its text", async ({ page }) => {
    await openDocs(page, "dropdown-menu", "dropdown-menu-trigger");

    const body = firstPreviewBody(page);
    const trigger = body.locator("[data-slot='dropdown-menu-trigger'] button").first();
    await trigger.click();

    const menu = body.locator("[data-slot='dropdown-menu-content']").first();
    await expect(menu).toBeVisible();
    // Opening focuses the first item, like Radix; typeahead starts from there.
    await expect(menu.locator("[role='menuitem']").first()).toBeFocused();

    await page.keyboard.press("b");
    await expect(menu.locator("[role='menuitem']:focus")).toContainText("Billing");

    // The search buffer resets after a second; the next character starts a new search.
    await page.waitForTimeout(1100);
    await page.keyboard.press("s");
    await expect(menu.locator("[role='menuitem']:focus")).toContainText("Settings");

    await page.keyboard.press("Escape");
    await expect(page.locator("[data-slot='dropdown-menu-content']")).toHaveCount(0);
  });

  test("combobox hides every group whose items are filtered out", async ({ page }) => {
    await openDocs(page, "combobox", "input-group");

    const panel = examplePreview(page, "With Groups and Separator");
    const input = panel.locator("input[role='combobox']").first();
    await input.click();
    await expect(panel.locator("[data-slot='combobox-content']").first()).toHaveAttribute("data-state", "open");

    const groups = panel.locator("[data-slot='combobox-group']");
    await expect(groups).toHaveCount(3);

    await input.fill("tokyo");
    await expect(panel.locator("[data-slot='combobox-item']")).toHaveCount(1);
    await expect(panel.locator("[data-slot='combobox-item']").first()).toContainText("Tokyo");

    // Only the Asia/Pacific group survives; the other labels and separators are hidden with it.
    await expect(groups.nth(0)).toBeHidden();
    await expect(groups.nth(1)).toBeHidden();
    await expect(groups.nth(2)).toBeVisible();
    await expect(groups.nth(1).locator("[data-slot='combobox-label']")).toBeHidden();
    await expect(groups.nth(1).locator("[data-slot='combobox-separator']")).toBeHidden();

    // Clearing the query brings every group back.
    await input.fill("");
    await expect(groups).toHaveCount(3);
    for (let index = 0; index < 3; index++) {
      await expect(groups.nth(index)).toBeVisible();
    }
  });

  test("slider drags an individual thumb of a multi-value slider", async ({ page }) => {
    await openDocs(page, "slider", "slider");

    const panel = examplePreview(page, "Multiple Thumbs");
    const slider = panel.locator("[data-slot='slider']").first();
    const thumbs = slider.locator("[data-slot='slider-thumb']");
    const count = await thumbs.count();
    expect(count).toBe(3);

    const range = slider.locator("[data-slot='slider-range']");
    await slider.scrollIntoViewIfNeeded();
    const before = await thumbs.nth(2).getAttribute("aria-valuenow");
    const firstBefore = await thumbs.nth(0).getAttribute("aria-valuenow");
    const secondBefore = await thumbs.nth(1).getAttribute("aria-valuenow");
    const rangeBefore = await range.evaluate((element) => (element as HTMLElement).style.right);

    const thumbBox = await thumbs.nth(2).boundingBox();
    const trackBox = await slider.locator("[data-slot='slider-track']").boundingBox();
    expect(thumbBox).not.toBeNull();
    expect(trackBox).not.toBeNull();
    if (!thumbBox || !trackBox) {
      return;
    }

    await page.mouse.move(thumbBox.x + thumbBox.width / 2, thumbBox.y + thumbBox.height / 2);
    await page.mouse.down();
    await page.mouse.move(trackBox.x + trackBox.width * 0.9, thumbBox.y + thumbBox.height / 2, { steps: 8 });
    await page.mouse.up();

    await expect
      .poll(async () => Number(await thumbs.nth(2).getAttribute("aria-valuenow")))
      .toBeGreaterThan(Number(before));
    await expect.poll(async () => range.evaluate((element) => (element as HTMLElement).style.right)).not.toBe(rangeBefore);

    // The other thumbs keep their values: only the dragged one moves.
    await expect(thumbs.nth(0)).toHaveAttribute("aria-valuenow", firstBefore ?? "");
    await expect(thumbs.nth(1)).toHaveAttribute("aria-valuenow", secondBefore ?? "");
  });

  test("OTP replaces the selected slot character instead of appending", async ({ page }) => {
    await openDocs(page, "input-otp", "input-otp");

    const otp = firstPreviewBody(page).locator("[data-slot='input-otp']").first();
    const input = otp.locator("input");
    const slots = otp.locator("[data-slot='input-otp-slot']");

    await input.click();
    await input.fill("123456");
    await expect(slots.nth(0)).toHaveText("1");
    await expect(slots.nth(5)).toHaveText("6");

    // Click the first slot's character through the overlaid input (the real hit target).
    await page.evaluate(() => {
      const otp = document.querySelector("[data-slot='input-otp']")!;
      const input = otp.querySelector("input") as HTMLInputElement;
      const slot = otp.querySelectorAll("[data-slot='input-otp-slot']")[0] as HTMLElement;
      const rect = slot.getBoundingClientRect();
      const options = {
        clientX: rect.left + rect.width / 2,
        clientY: rect.top + rect.height / 2,
        pointerType: "mouse",
        button: 0,
        bubbles: true,
      };
      input.focus();
      input.dispatchEvent(new PointerEvent("pointerdown", options));
      input.dispatchEvent(new PointerEvent("pointerup", options));
    });
    await page.keyboard.press("9");

    await expect(slots.nth(0)).toHaveText("9");
    await expect(slots.nth(1)).toHaveText("2");
    await expect(input).toHaveValue("923456");

    // The slot caret mirrors the selection: the replaced slot is no longer the active one.
    await expect(otp.locator("[data-slot='input-otp-slot'][data-active='true']")).toHaveCount(1);
  });
});
