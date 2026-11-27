import { expect, test } from "@playwright/test";
import { openDocs, watchErrors } from "./helpers";

test.describe("demo host", () => {
  test("docs pages hydrate and render the component slots", async ({ page }) => {
    const errors = watchErrors(page);

    await openDocs(page, "button", "button");
    await expect(page.locator("[data-slot='button']").first()).toBeVisible();

    // Button variants/sizes from the docs page are all rendered by the preset class list.
    await expect(page.locator("[data-slot='button'][data-variant='secondary']").first()).toBeVisible();
    await expect(page.locator("[data-slot='button'][data-size='lg']").first()).toBeVisible();

    await openDocs(page, "tabs", "tabs");
    await expect(page.locator("[data-slot='tabs-trigger']").first()).toBeVisible();

    expect(errors).toEqual([]);
  });
});
