import { expect, test } from "@playwright/test";
import { openDocs } from "./helpers";

/**
 * The P0 trigger contract in a real browser: the wrapper is renderless, so the ARIA state must be
 * adopted by the control the consumer rendered (the DOM half that bUnit cannot exercise).
 */
test("dialog trigger moves its ARIA state onto the real button", async ({ page }) => {
  await openDocs(page, "dialog");

  const trigger = page.locator("[data-slot='dialog-trigger']").first();
  const control = trigger.locator("button, a[href]").first();

  await expect(control).toHaveAttribute("aria-haspopup", "dialog");
  await expect(control).toHaveAttribute("aria-expanded", "false");

  await control.click();

  await expect(control).toHaveAttribute("aria-expanded", "true");
  await expect(page.locator("[data-slot='dialog-content']").first()).toBeVisible();
});

/** The AI family page is generated from the new typed components, not only from the docs recipes. */
test("AI family page renders a typed tool call and its actions", async ({ page }) => {
  await page.goto("/docs/components/ai", { waitUntil: "domcontentloaded" });

  const tool = page.locator("[data-slot='ai-tool']").first();
  await expect(tool).toBeVisible({ timeout: 20_000 });
  await expect(tool).toHaveAttribute("data-status", "success");
  await expect(tool).toHaveAttribute("data-state", "output-available");

  await expect(page.locator("[data-slot='ai-message-actions']").first()).toBeVisible();
});
