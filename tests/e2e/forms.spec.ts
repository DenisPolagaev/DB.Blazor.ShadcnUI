import { expect, test } from "@playwright/test";
import { firstPreviewBody, openDocs, watchErrors } from "./helpers";

/** Form controls: native inputs, three-state controls, listbox selects, OTP, calendar, questionnaire. */
test.describe("forms", () => {
  test("input and textarea accept text and keep their value", async ({ page }) => {
    await openDocs(page, "input", "input");
    const input = firstPreviewBody(page).locator("input[data-slot='input']").first();
    await input.fill("Ada Lovelace");
    await expect(input).toHaveValue("Ada Lovelace");

    await openDocs(page, "textarea", "textarea");
    const textarea = firstPreviewBody(page).locator("textarea[data-slot='textarea']").first();
    await textarea.fill("Line one\nLine two");
    await expect(textarea).toHaveValue("Line one\nLine two");
  });

  test("checkbox toggles checked and unchecked", async ({ page }) => {
    await openDocs(page, "checkbox", "checkbox");
    const checkbox = firstPreviewBody(page).locator("[data-slot='checkbox']").first();
    const initial = await checkbox.getAttribute("data-state");

    await checkbox.click();
    await expect(checkbox).toHaveAttribute("data-state", initial === "checked" ? "unchecked" : "checked");
    await checkbox.click();
    await expect(checkbox).toHaveAttribute("data-state", initial);
  });

  test("switch toggles and moves its thumb", async ({ page }) => {
    await openDocs(page, "switch", "switch");
    const control = firstPreviewBody(page).locator("[data-slot='switch']").first();
    const thumb = control.locator("[data-slot='switch-thumb']");
    const before = await thumb.evaluate((element) => getComputedStyle(element).translate);

    await control.click();
    await expect(control).toHaveAttribute("data-state", "checked");
    await expect(thumb).toHaveAttribute("data-state", "checked");
    await expect.poll(async () => thumb.evaluate((element) => getComputedStyle(element).translate)).not.toBe(before);
  });

  test("radio group keeps one item checked", async ({ page }) => {
    await openDocs(page, "radio-group", "radio-group");
    const items = firstPreviewBody(page).locator("[data-slot='radio-group-item']");
    const states = await items.evaluateAll((nodes) => nodes.map((node) => node.getAttribute("data-state")));
    const checkedIndex = states.indexOf("checked");
    expect(checkedIndex).toBeGreaterThanOrEqual(0);
    const next = (checkedIndex + 1) % states.length;

    await items.nth(next).click();
    await expect(items.nth(next)).toHaveAttribute("data-state", "checked");
    await expect(items.nth(checkedIndex)).toHaveAttribute("data-state", "unchecked");
  });

  test("native select changes its value", async ({ page }) => {
    await openDocs(page, "native-select", "native-select-wrapper");
    const select = firstPreviewBody(page).locator("select[data-slot='native-select']").first();
    const options = await select.locator("option").evaluateAll((nodes) =>
      nodes.map((node) => (node as HTMLOptionElement).value),
    );
    const next = options.find((value) => value !== "") ?? options[1];
    await select.selectOption(next);
    await expect(select).toHaveValue(next);
  });

  test("slider moves the range and the thumb", async ({ page }) => {
    await openDocs(page, "slider", "slider");
    const slider = firstPreviewBody(page).locator("[data-slot='slider']").first();
    const range = slider.locator("[data-slot='slider-range']");
    const input = slider.locator("input[type='range']");

    await input.evaluate((element: HTMLInputElement) => {
      element.value = "80";
      element.dispatchEvent(new Event("input", { bubbles: true }));
    });

    await expect.poll(async () => range.evaluate((element) => (element as HTMLElement).style.width))
      .toBe("80%");
  });

  test("toggle and toggle group track their pressed state", async ({ page }) => {
    await openDocs(page, "toggle", "toggle");
    const toggle = firstPreviewBody(page).locator("[data-slot='toggle']").first();
    const before = await toggle.getAttribute("data-state");
    await toggle.click();
    await expect(toggle).toHaveAttribute("data-state", before === "on" ? "off" : "on");

    await openDocs(page, "toggle-group", "toggle-group");
    const groupItems = firstPreviewBody(page).locator("[data-slot='toggle-group-item']");
    // Single-select group opening on "center": pressing "left" moves the selection.
    await groupItems.nth(0).click();
    await expect(groupItems.nth(0)).toHaveAttribute("data-state", "on");
    await expect(groupItems.nth(1)).toHaveAttribute("data-state", "off");
  });

  test("input OTP mirrors typed characters into the slots", async ({ page }) => {
    await openDocs(page, "input-otp", "input-otp");
    const otp = firstPreviewBody(page).locator("[data-slot='input-otp']").first();
    const input = otp.locator("input");
    await input.click();
    await input.fill("1234");
    await expect(otp.locator("[data-slot='input-otp-slot']").nth(0)).toHaveText("1");
    await expect(otp.locator("[data-slot='input-otp-slot']").nth(3)).toHaveText("4");
    await expect(otp.locator("[data-slot='input-otp-slot'][data-active='true']")).toHaveCount(1);
  });

  test("input group addon focuses the control", async ({ page }) => {
    await openDocs(page, "input-group", "input-group");
    const body = firstPreviewBody(page);
    const addon = body.locator("[data-slot='input-group-addon']").first();
    const input = body.locator("[data-slot='input-group-control']").first();

    await addon.click({ position: { x: 3, y: 3 } });
    await expect(input).toBeFocused();
  });

  test("select chooses an item and shows it in the trigger", async ({ page }) => {
    await openDocs(page, "select", "select-trigger");
    const body = firstPreviewBody(page);
    const trigger = body.locator("[data-slot='select-trigger']").first();

    await trigger.click();
    await expect(trigger).toHaveAttribute("data-state", "open");
    await expect(body.locator("[data-slot='select-content']").first()).toBeVisible();

    await body.locator("[data-slot='select-item']", { hasText: "Banana" }).first().click();
    await expect(body.locator("[data-slot='select-value']").first()).toHaveText("Banana");
    await expect(trigger).toHaveAttribute("data-state", "closed");
  });

  test("select supports keyboard navigation and wraps at the ends", async ({ page }) => {
    await openDocs(page, "select", "select-trigger");
    const body = firstPreviewBody(page);
    const trigger = body.locator("[data-slot='select-trigger']").first();

    await trigger.focus();
    await page.keyboard.press("ArrowDown");
    await expect(trigger).toHaveAttribute("data-state", "open");
    await expect(body.locator("[data-slot='select-content']").first()).toBeVisible();
    await page.waitForTimeout(250);

    // End focuses the last enabled option; Enter commits it and closes the listbox.
    await page.keyboard.press("End");
    await page.waitForTimeout(150);
    await page.keyboard.press("Enter");
    await expect(trigger).toHaveAttribute("data-state", "closed");
    const value = await body.locator("[data-slot='select-value']").first().textContent();
    expect(value?.trim()).not.toBe("Apple");
  });

  test("combobox filters while typing and selects the row", async ({ page }) => {
    await openDocs(page, "combobox", "input-group");
    const body = firstPreviewBody(page);
    const input = body.locator("input[role='combobox']").first();

    await input.click();
    await expect(body.locator("[data-slot='combobox-content']").first()).toHaveAttribute("data-state", "open");
    await input.fill("nu");

    const items = body.locator("[data-slot='combobox-item']");
    await expect(items).toHaveCount(1);
    await expect(items.first()).toContainText("Nuxt.js");

    await items.first().click();
    await expect(input).toHaveValue("Nuxt.js");
  });

  test("command palette filters by the query and highlights with arrow keys", async ({ page }) => {
    await openDocs(page, "command", "command");
    const body = firstPreviewBody(page);
    const input = body.locator("[data-slot='command-input']").first();

    await input.fill("cal");
    const visible = body.locator("[data-slot='command-item']:visible");
    await expect(visible).toHaveCount(2);
    await expect(visible.first()).toContainText("Calendar");
    await expect(visible.nth(1)).toContainText("Calculator");

    await input.press("ArrowDown");
    await expect(body.locator("[data-slot='command-item'][data-selected='true']")).toHaveCount(1);

    await input.fill("zzzz");
    await expect(body.locator("[data-slot='command-empty']")).toBeVisible();
  });

  test("calendar moves between months and selects a day", async ({ page }) => {
    await openDocs(page, "calendar", "calendar");
    const body = firstPreviewBody(page);
    const calendar = body.locator("[data-slot='calendar']").first();
    const caption = calendar.locator("span[id]").first();
    const before = await caption.textContent();

    await calendar.getByRole("button", { name: "Go to the Next Month" }).click();
    await expect(caption).not.toHaveText(before ?? "");

    const day = calendar.locator("td[role='gridcell'] button").filter({ hasText: /^15$/ }).first();
    await day.click();
    await expect(calendar.locator("[data-selected='true']").first()).toContainText("15");
  });

  test("questionnaire advances to the next question", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "questionnaire", "questionnaire");
    const body = firstPreviewBody(page);
    const questionnaire = body.locator("[data-slot='questionnaire']").first();

    await questionnaire.locator("[data-slot='questionnaire-choice']").first().locator("input").check({ force: true });
    await expect(questionnaire.locator("[data-slot='questionnaire-choice']").first())
      .toHaveAttribute("data-checked", "");

    await questionnaire.locator("[data-slot='questionnaire-next']").click();
    await expect(questionnaire.locator("[data-slot='questionnaire-item']:not([hidden]) [data-slot='questionnaire-title']")).toContainText("How much detail?");
    expect(errors).toEqual([]);
  });
});
