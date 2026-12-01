import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * P3 virtual keyboard. The docs page is not registered in `DocCatalog` yet; these specs assume
 * `P3VirtualKeyboardDocs` is mounted at the `virtual-keyboard` slug (the same convention as the P0
 * pages) and are ready to run unchanged once the catalog entry points at it.
 */
test.describe("p3 virtual keyboard", () => {
  test("shift and a digit insert the shifted symbol into the bound input", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "virtual-keyboard", "virtual-keyboard");

    const body = firstPreviewBody(page);
    const input = body.locator("input[data-slot='input']").first();

    await expect(body.locator("[data-slot='virtual-keyboard-panel']").first()).toBeVisible();
    await expect(input).toHaveValue("Hello");

    await body.getByRole("button", { name: "Shift", exact: true }).first().click();
    await expect(body.getByRole("button", { name: "Shift", exact: true }).first())
      .toHaveAttribute("aria-pressed", "true");

    await body.getByRole("button", { name: "1", exact: true }).first().click();
    await expect(input).toHaveValue("Hello!");
    await expect(body).toContainText("Last key: Character !");

    expect(errors).toEqual([]);
  });

  test("the layout buttons switch the key grid", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "virtual-keyboard", "virtual-keyboard");

    const body = example(page, "Layouts").locator(".docs-preview-body").first();
    await body.getByRole("button", { name: "Numeric", exact: true }).click();

    const keyboard = body.locator("[data-slot='virtual-keyboard']").first();
    await expect(keyboard).toHaveAttribute("data-layout", "numeric");
    await expect(body.getByRole("button", { name: "Backspace", exact: true }).first()).toBeVisible();

    await body.getByRole("button", { name: "7", exact: true }).first().click();
    await expect(body.locator("input[data-slot='input']").first()).toHaveValue("427");

    expect(errors).toEqual([]);
  });

  test("the floating keyboard inserts into the target input at its caret", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "virtual-keyboard", "virtual-keyboard");

    const body = example(page, "Popover And Target").locator(".docs-preview-body").first();
    const input = body.locator("#virtual-keyboard-target");

    await body.getByRole("button", { name: "Show keyboard", exact: true }).click();
    const panel = body.locator("[data-slot='virtual-keyboard-panel']").first();
    await expect(panel).toBeVisible();

    await input.fill("");
    await input.click();
    await input.evaluate((element: HTMLInputElement) => element.setSelectionRange(0, 0));

    await panel.getByRole("button", { name: "q", exact: true }).click();
    await panel.getByRole("button", { name: "w", exact: true }).click();

    await expect(input).toHaveValue("qw");
    await expect(body).toContainText("qw");

    expect(errors).toEqual([]);
  });
});
