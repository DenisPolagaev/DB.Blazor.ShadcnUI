import { expect, test } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

/** Navigation and layout behaviour: disclosures, tabs, menus, sidebar, data tables. */
test.describe("navigation and layout", () => {
  test("accordion measures and animates the panel height", async ({ page }) => {
    await openDocs(page, "accordion", "accordion");
    const body = firstPreviewBody(page);
    const triggers = body.locator("[data-slot='accordion-trigger']");
    const items = body.locator("[data-slot='accordion-item']");
    const contents = body.locator("[data-slot='accordion-content']");

    await triggers.nth(0).click();
    await expect(contents.nth(0)).toHaveAttribute("data-state", "open");
    await expect
      .poll(async () => contents.nth(0).evaluate((element) => parseFloat((element as HTMLElement).style.height)))
      .toBeGreaterThan(0);

    await triggers.nth(1).click();
    await expect(items.nth(0)).toHaveAttribute("data-state", "closed");
    await expect(items.nth(1)).toHaveAttribute("data-state", "open");
    await expect
      .poll(async () => contents.nth(1).evaluate((element) => parseFloat((element as HTMLElement).style.height)))
      .toBeGreaterThan(0);

    await triggers.nth(1).click();
    await expect(items.nth(1)).toHaveAttribute("data-state", "closed");
    await expect
      .poll(async () => contents.nth(1).evaluate((element) => (element as HTMLElement).style.height))
      .toBe("0px");
  });

  test("collapsible mounts the panel and plays its exit", async ({ page }) => {
    await openDocs(page, "collapsible", "collapsible-trigger");
    const body = firstPreviewBody(page);
    const trigger = body.locator("[data-slot='collapsible-trigger']").first();

    const initiallyOpen = (await trigger.getAttribute("data-state")) === "open";
    if (!initiallyOpen) {
      await trigger.click();
    }
    const content = body.locator("[data-slot='collapsible-content']").first();
    await expect(content).toBeVisible();
    await expect(content).toHaveAttribute("data-state", "open");

    await trigger.click();
    await expect(content).toHaveAttribute("data-state", "closed");
    await expect(body.locator("[data-slot='collapsible-content']")).toHaveCount(0);
  });

  test("tabs switch panels by click and by arrow keys", async ({ page }) => {
    await openDocs(page, "tabs", "tabs");
    const body = firstPreviewBody(page);
    const triggers = body.locator("[data-slot='tabs-trigger']");

    await expect(triggers.nth(0)).toHaveAttribute("data-state", "active");
    await triggers.nth(1).click();
    await expect(triggers.nth(1)).toHaveAttribute("data-state", "active");
    await expect(triggers.nth(0)).toHaveAttribute("data-state", "inactive");
    await expect(body.locator("[data-slot='tabs-content'][data-state='active']").first())
      .toContainText("Change your password");

    await triggers.nth(1).focus();
    await page.keyboard.press("ArrowRight");
    // Two tabs: the roving focus wraps around to the first one.
    await expect(triggers.nth(0)).toHaveAttribute("data-state", "active");
    await expect(triggers.nth(0)).toBeFocused();
  });

  test("navigation menu opens the shared viewport and switches items", async ({ page }) => {
    await openDocs(page, "navigation-menu", "navigation-menu");
    const body = firstPreviewBody(page);
    const triggers = body.locator("[data-slot='navigation-menu-trigger']");

    await triggers.nth(0).click();
    await expect(triggers.nth(0)).toHaveAttribute("aria-expanded", "true");
    await expect(body.locator("[data-slot='navigation-menu-content']").first()).toBeVisible();
    const viewport = body.locator("[data-slot='navigation-menu-viewport']").first();
    await expect
      .poll(async () => viewport.evaluate((element) => (element as HTMLElement).getBoundingClientRect().width))
      .toBeGreaterThan(0);

    await triggers.nth(1).click();
    await expect(triggers.nth(1)).toHaveAttribute("aria-expanded", "true");
    await expect(triggers.nth(0)).toHaveAttribute("aria-expanded", "false");

    await page.locator("h1.docs-title").click();
    await expect(triggers.nth(1)).toHaveAttribute("aria-expanded", "false");
  });

  test("sidebar trigger and shortcut toggle the state", async ({ page }) => {
    await openDocs(page, "sidebar", "sidebar");
    const body = firstPreviewBody(page);
    const sidebar = body.locator("[data-slot='sidebar']").first();
    const trigger = body.locator("[data-slot='sidebar-trigger']").first();

    const initial = await sidebar.getAttribute("data-state");
    expect(initial).toBe("expanded");
    await trigger.click();
    await expect(sidebar).toHaveAttribute("data-state", "collapsed");
    await trigger.click();
    await expect(sidebar).toHaveAttribute("data-state", "expanded");

    await page.keyboard.press("Control+b");
    await expect(sidebar).toHaveAttribute("data-state", "collapsed");
  });

  test("breadcrumb and pagination render their semantic links", async ({ page }) => {
    await openDocs(page, "breadcrumb", "breadcrumb");
    await expect(firstPreviewBody(page).locator("[data-slot='breadcrumb-page']")).toHaveAttribute("aria-current", "page");

    await openDocs(page, "pagination", "pagination");
    await expect(firstPreviewBody(page).locator("[data-slot='pagination-link'][aria-current='page']")).toHaveCount(1);
    await expect(firstPreviewBody(page).locator("[aria-label='Go to next page']")).toBeVisible();
  });

  test("table and data table render rows and sort on a header", async ({ page }) => {
    await openDocs(page, "table", "table");
    await expect(firstPreviewBody(page).locator("[data-slot='table-row']").first()).toBeVisible();

    await openDocs(page, "data-table", "data-table");
    const body = firstPreviewBody(page);
    const firstEmail = () => body.locator("[data-slot='table-body'] [data-slot='table-row']").first().textContent();
    const before = await firstEmail();

    const emailHead = body.locator("[data-slot='table-head']").filter({ hasText: "Email" });
    await emailHead.locator("[data-slot='dropdown-menu-trigger']").click();
    await body.locator("[data-slot='dropdown-menu-content'] [data-slot='dropdown-menu-item']")
      .filter({ hasText: "Asc" })
      .click();
    await expect.poll(firstEmail).not.toBe(before);
    await expect(emailHead).toHaveAttribute("aria-sort", /ascending|descending/);
  });

  test("resizable handle drags the panels", async ({ page }) => {
    await openDocs(page, "resizable", "resizable-panel-group");
    const body = firstPreviewBody(page);
    const panels = body.locator("[data-slot='resizable-panel']");
    const handle = body.locator("[data-slot='resizable-handle']").first();

    const before = await panels.first().evaluate((element) => element.getBoundingClientRect().width);
    const box = await handle.boundingBox();
    expect(box).not.toBeNull();

    await page.mouse.move(box!.x + box!.width / 2, box!.y + box!.height / 2);
    await page.mouse.down();
    await page.mouse.move(box!.x + box!.width / 2 + 80, box!.y + box!.height / 2, { steps: 8 });
    await page.mouse.up();

    await expect
      .poll(async () => panels.first().evaluate((element) => element.getBoundingClientRect().width))
      .not.toBe(before);
  });

  test("scroll area scrolls its viewport", async ({ page }) => {
    await openDocs(page, "scroll-area", "scroll-area");
    const body = firstPreviewBody(page);
    const viewport = body.locator("[data-slot='scroll-area-viewport']").first();

    // Radix renders and drives the scrollbar from JavaScript; the port keeps the markup for
    // parity but lets the browser paint a thin native bar. The parity element must stay hidden —
    // a layered `display:none` would lose to its `flex` utility and show a second, static bar.
    await expect(body.locator("[data-slot='scroll-area-scrollbar']").first()).toBeHidden();

    const scrollable = await viewport.evaluate((element) => element.scrollHeight > element.clientHeight + 1);
    expect(scrollable).toBe(true);

    await viewport.evaluate((element) => {
      element.scrollTop = 120;
    });
    await expect.poll(async () => viewport.evaluate((element) => element.scrollTop)).toBeGreaterThan(0);
  });

  test("carousel next scrolls the snap viewport", async ({ page }) => {
    await openDocs(page, "carousel", "carousel");
    const body = firstPreviewBody(page);
    const viewport = body.locator("[data-slot='carousel-content']").first();

    const before = await viewport.evaluate((element) => element.scrollLeft);
    await body.locator("[data-slot='carousel-next']").click();
    await expect.poll(async () => viewport.evaluate((element) => element.scrollLeft)).toBeGreaterThan(before);

    await body.locator("[data-slot='carousel-previous']").click();
    await expect.poll(async () => viewport.evaluate((element) => element.scrollLeft)).toBe(before);
  });

  test("message scroller jumps to the end", async ({ page }) => {
    await openDocs(page, "message-scroller", "message-scroller");
    const body = firstPreviewBody(page);
    const viewport = body.locator("[data-slot='message-scroller-viewport']").first();

    await viewport.hover();
    await page.mouse.wheel(0, -4000);

    const button = body.locator("[data-slot='message-scroller-button']").first();
    await expect(button).toHaveAttribute("data-active", "true");
    await button.click({ force: true, timeout: 5_000 });
    await expect
      .poll(async () => viewport.evaluate((element) => element.scrollTop))
      .toBeGreaterThan(0);
  });

  test("chart shows a tooltip on hover", async ({ page }) => {
    await openDocs(page, "chart", "chart");
    const body = firstPreviewBody(page);
    const bar = body.locator("[data-slot='chart-hover']").first();

    await bar.hover({ force: true });
    await expect(body.locator("[data-slot='chart-tooltip']").first()).toBeVisible();
    const text = await body.locator("[data-slot='chart-tooltip']").first().textContent();
    expect(text?.trim().length ?? 0).toBeGreaterThan(0);

    await page.mouse.move(5, 5);
    await expect(body.locator("[data-slot='chart-tooltip']")).toHaveCount(0);
  });

  test("AI elements render their conversation parts", async ({ page }) => {
    await openDocs(page, "message", "message");
    await expect(firstPreviewBody(page).locator("[data-slot='message-content']").first()).toBeVisible();

    await openDocs(page, "bubble", "bubble");
    await expect(firstPreviewBody(page).locator("[data-slot='bubble-content']").first()).toBeVisible();

    await openDocs(page, "marker", "marker");
    await expect(firstPreviewBody(page).locator("[data-slot='marker']").first()).toBeVisible();

    await openDocs(page, "trace", "trace");
    const body = firstPreviewBody(page);
    await expect(body.locator("[data-slot='trace']").first()).toBeVisible();
    await expect(body.locator("[data-slot='trace-line']").first()).toBeVisible();

    const errors = watchErrors(page);
    await openDocs(page, "attachment", "attachment");
    await expect(firstPreviewBody(page).locator("[data-slot='attachment']").first()).toBeVisible();
    expect(errors).toEqual([]);
  });

  test("the header search opens the palette and navigates to a component", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "button", "button");

    await expect(page.locator("#docs-search-trigger")).toBeVisible();
    await page.keyboard.press("Control+k");

    const dialog = page.locator("[data-slot='dialog-content']");
    await expect(dialog).toBeVisible();

    const input = dialog.locator("[data-slot='command-input']");
    await input.fill("sideba");
    const item = dialog.getByRole("option", { name: "Sidebar", exact: true });
    await expect(item).toBeVisible();
    await item.click();

    await expect(page).toHaveURL(/\/docs\/components\/sidebar$/);
    await expect(page.locator("h1.docs-title")).toHaveText("Sidebar");
    expect(errors).toEqual([]);
  });
});
