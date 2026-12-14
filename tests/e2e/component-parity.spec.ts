import { expect, test, type Page } from "@playwright/test";
import { firstPreviewBody, hrefSuffix, openDocs, urlPattern } from "./helpers";

/**
 * Regressions found while comparing the port with the upstream registry:
 * - group adjacency must reach the control inside a renderless trigger (ButtonGroup + dropdown),
 * - only the active Questionnaire item is in layout,
 * - the Trace collapsible trigger is a real button with the chevron on the line's row.
 */
test.describe("component parity", () => {
  test("ButtonGroup joins a segment rendered through a renderless trigger", async ({ page }) => {
    await openDocs(page, "button-group", "button-group");

    const example = page
      .locator('h3.docs-example-title', { hasText: "With Dropdown" })
      .first()
      .locator("xpath=following-sibling::div[contains(@class,'docs-example')][1]");
    const group = example.locator("[data-slot='button-group']").first();
    const segment = group.locator("[data-slot='dropdown-menu-trigger'] > button").first();

    const style = await segment.evaluate((element) => {
      const computed = getComputedStyle(element);
      return { radius: computed.borderRadius, borderLeft: computed.borderLeftWidth };
    });
    // The wrapper span is `display: contents`, but the button is visually the group's last segment.
    expect(style.radius).toBe("0px 10px 10px 0px");
    expect(parseFloat(style.borderLeft)).toBe(0);
  });

  test("Questionnaire keeps only the active item in layout", async ({ page }) => {
    await openDocs(page, "questionnaire", "questionnaire");
    const questionnaire = firstPreviewBody(page).locator("[data-slot='questionnaire']").first();

    await expect(questionnaire.locator("[data-slot='questionnaire-item']:visible")).toHaveCount(1);
    await expect(questionnaire.locator("[data-slot='questionnaire-item']:not([hidden])")).toHaveCount(1);
    await expect(questionnaire.locator("[data-slot='questionnaire-item'].hidden")).not.toHaveCount(0);

    await questionnaire.locator("[data-slot='questionnaire-choice']").first().locator("input")
      .evaluate((input: HTMLInputElement) => input.click());
    await questionnaire.locator("button[data-slot='questionnaire-next']").click();
    await expect(questionnaire.locator("[data-slot='questionnaire-item']:visible")).toHaveCount(1);
    await expect(questionnaire.locator("[data-slot='questionnaire-item']:not([hidden]) [data-slot='questionnaire-title']"))
      .toContainText("How much detail?");
  });

  test("Trace collapsible trigger is a button with the chevron inline", async ({ page }) => {
    await openDocs(page, "trace", "trace");
    const body = firstPreviewBody(page);
    const trigger = body.locator("[data-slot='trace-collapsible-trigger']").first();

    await expect(trigger).toHaveJSProperty("tagName", "BUTTON");
    expect(await trigger.getAttribute("style")).toBeNull();

    const geometry = await trigger.evaluate((element) => {
      const line = element.querySelector("[data-slot='trace-line']")!;
      const icons = element.querySelectorAll("[data-slot='trace-icon']");
      const chevron = icons[icons.length - 1];
      const lineRect = line.getBoundingClientRect();
      const iconRect = chevron.getBoundingClientRect();
      return {
        sameRow: Math.abs(lineRect.top - iconRect.top) < 10,
        afterLine: iconRect.left >= lineRect.right - 2,
      };
    });
    expect(geometry.sameRow).toBe(true);
    expect(geometry.afterLine).toBe(true);

    // A real button: Enter toggles the content.
    await trigger.focus();
    await page.keyboard.press("Enter");
    await expect(body.locator("[data-slot='trace-collapsible-content']").first()).toBeVisible();
  });

  test("Getting Started covers Server, WASM and MAUI and the home page says it is a library", async ({ page }) => {
    const response = await page.goto("/docs/installation", { waitUntil: "domcontentloaded" });
    expect(response?.status()).toBeLessThan(400);
    await expect(page.locator(".docs-article h1")).toHaveText("Getting Started");
    for (const heading of [
      "Install the package",
      "Add the component namespace",
      "Add the stylesheet",
      "Use the components",
      "Theme it",
    ]) {
      await expect(page.locator(".docs-article h2", { hasText: heading })).toBeVisible();
    }
    await expect(page.locator(".docs-sidebar a" + hrefSuffix("/docs/installation"))).toHaveClass(/is-active/);
    // All three hosts are spelled out.
    await expect(page.locator(".docs-article")).toContainText("Blazor Server");
    await expect(page.locator(".docs-article")).toContainText("Blazor WebAssembly");
    await expect(page.locator(".docs-article")).toContainText("MAUI Blazor");

    await page.goto("/", { waitUntil: "domcontentloaded" });
    await expect(page.locator(".home-hero p").first()).toContainText("library");
    await expect(page.locator(".home-hero p").first()).not.toContainText("not a component library");
    await expect(page.locator(".home-hero-actions a").first()).toHaveAttribute("href", urlPattern("/docs/installation"));
  });
});
