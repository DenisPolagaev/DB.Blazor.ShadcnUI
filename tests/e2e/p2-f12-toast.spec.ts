import { expect, test } from "@playwright/test";
import { openDocs } from "./helpers";

/**
 * P2 F12 Toast/Sonner options: each toast owns its duration and lifecycle callbacks, the docs page
 * exposes buttons that create them through ToastOptions, and the toaster pauses on hover/focus.
 */
test.describe("toast options", () => {
  test("each toast uses its own duration", async ({ page }) => {
    await openDocs(page, "toast", "button");

    await page.locator("#toast-custom-duration").click();
    const short = page.locator("[data-slot='sonner-toast']", { hasText: "Deploy started" });
    await expect(short).toBeVisible();

    await page.locator("#toast-persistent").click();
    const pinned = page.locator("[data-slot='sonner-toast']", { hasText: "Pinned toast" });
    await expect(pinned).toBeVisible();

    await expect(short).toHaveCount(0, { timeout: 10_000 });
    await page.waitForTimeout(2000);
    await expect(pinned).toBeVisible();

    await pinned.getByRole("button", { name: "Close" }).click();
    await expect(pinned).toHaveCount(0);
  });

  test("clicking the toast runs OnClick with the payload", async ({ page }) => {
    await openDocs(page, "toast", "button");

    await page.locator("#toast-click").click();
    const toast = page.locator("[data-slot='sonner-toast']", { hasText: "Order ready" });
    await expect(toast).toBeVisible();

    await toast.click();
    await expect(page.locator("#toast-click-result")).toHaveText("order-42");
    await expect(toast).toBeVisible();

    await toast.getByRole("button", { name: "Close" }).click();
    await expect(toast).toHaveCount(0);
  });

  test("the action and close buttons run their callbacks", async ({ page }) => {
    await openDocs(page, "toast", "button");

    await page.locator("#toast-action").click();
    const toast = page.locator("[data-slot='sonner-toast']", { hasText: "Invite sent" });
    const action = toast.getByRole("button", { name: "Undo" });
    await expect(action).toBeVisible();

    await action.click();
    await expect(page.locator("#toast-action-result")).toHaveText("invite-7");
    await expect(toast).toBeVisible();

    await toast.getByRole("button", { name: "Close" }).click();
    await expect(toast).toHaveCount(0);
    await expect(page.locator("#toast-dismiss-count")).toHaveText("1");
  });
});
