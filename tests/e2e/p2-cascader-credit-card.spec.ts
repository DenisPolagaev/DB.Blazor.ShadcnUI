import { expect, type Page, test } from "@playwright/test";
import { waitForBlazor, waitForInteractive, watchErrors } from "./helpers";

/**
 * P2 #30 Cascader and #36 CreditCardInput. The standalone docs routes are the integration point:
 * both components are exercised against the real Blazor circuit (columns, search, tags, card
 * formatting, validation and the preview flip).
 */
async function openDocsPage(page: Page, path: string, slot: string): Promise<void> {
  const response = await page.goto(path, { waitUntil: "domcontentloaded" });
  expect(response?.status(), `docs page ${path}`).toBeLessThan(400);
  await expect(page.locator(`[data-slot="${slot}"]`).first()).toBeVisible({ timeout: 20_000 });
  await waitForBlazor(page);
  await waitForInteractive(page);
}

test.describe("cascader and credit card input", () => {
  test("cascader drills through columns and keeps a breadcrumb", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocsPage(page, "/docs/components/cascader", "cascader");

    const basic = page.locator("#cascader-basic");
    await basic.locator("[data-slot='cascader-trigger']").click();
    await expect(basic.locator("[data-slot='cascader-panel']")).toBeVisible();
    await expect(basic.locator("[data-slot='cascader-column']")).toHaveCount(1);

    await basic.locator("[data-slot='cascader-item']", { hasText: "Asia" }).click();
    await expect(basic.locator("[data-slot='cascader-column']")).toHaveCount(2);
    await expect(basic.locator("[data-slot='cascader-breadcrumb']")).toContainText("Asia");

    await basic.locator("[data-slot='cascader-item']", { hasText: "Japan" }).click();
    await expect(basic.locator("[data-slot='cascader-column']")).toHaveCount(3);
    await expect(basic.locator("[data-slot='cascader-breadcrumb']")).toContainText("Japan");
    await expect(basic.locator("[data-slot='cascader-item']", { hasText: "Tokyo" })).toBeVisible();

    expect(errors).toEqual([]);
  });

  test("cascader search filters, highlights and commits a leaf", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocsPage(page, "/docs/components/cascader", "cascader");

    const basic = page.locator("#cascader-basic");
    await basic.locator("[data-slot='cascader-trigger']").click();
    await basic.locator("[data-slot='cascader-input']").fill("tok");

    const result = basic.locator("[data-slot='cascader-item']", { hasText: "Tokyo" });
    await expect(result).toBeVisible();
    await expect(result.locator("mark")).toHaveText("Tok");

    await result.click();

    await expect(basic.locator("[data-slot='cascader-panel']")).toHaveCount(0);
    await expect(basic.locator("[data-slot='cascader-trigger']")).toContainText("Asia");
    await expect(basic.locator("[data-slot='cascader-trigger']")).toContainText("Tokyo");

    expect(errors).toEqual([]);
  });

  test("cascader multiple selection adds tags and clears them", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocsPage(page, "/docs/components/cascader", "cascader");

    const multi = page.locator("#cascader-multiple");
    await multi.locator("[data-slot='cascader-trigger']").click();
    await multi.locator("[data-slot='cascader-item']", { hasText: "Asia" }).click();
    await multi.locator("[data-slot='cascader-item']", { hasText: "Japan" }).click();

    await multi.locator("[data-slot='cascader-item']", { hasText: "Tokyo" }).click();
    await expect(multi.locator("[data-slot='cascader-chip']")).toHaveCount(1);

    await multi.locator("[data-slot='cascader-item']", { hasText: "Osaka" }).click();
    await expect(multi.locator("[data-slot='cascader-chip']")).toHaveCount(2);

    await multi.locator("[data-slot='cascader-chip-remove']").first().click();
    await expect(multi.locator("[data-slot='cascader-chip']")).toHaveCount(1);

    await multi.locator("[data-slot='cascader-clear']").click();
    await expect(multi.locator("[data-slot='cascader-chip']")).toHaveCount(0);

    expect(errors).toEqual([]);
  });

  test("credit card input formats the number, expiry and brand", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocsPage(page, "/docs/components/credit-card-input", "credit-card-input");

    const basic = page.locator("#cc-basic");
    const number = basic.locator("[data-slot='credit-card-number']");
    const expiry = basic.locator("[data-slot='credit-card-expiry']");
    const cvc = basic.locator("[data-slot='credit-card-cvc']");

    await number.fill("4242424242424242");
    await expect(number).toHaveValue("4242 4242 4242 4242");
    await expect(basic).toHaveAttribute("data-brand", "visa");
    await expect(basic.locator("[data-slot='credit-card-front'] [data-slot='credit-card-brand']")).toContainText("Visa");

    await expiry.fill("1229");
    await expect(expiry).toHaveValue("12/29");

    await cvc.fill("123");
    await expect(cvc).toHaveValue("123");
    await expect(basic.locator("[data-slot='credit-card-front'] [data-slot='credit-card-preview-number']")).toContainText("4242");

    expect(errors).toEqual([]);
  });

  test("credit card input validates and flips to the CVC side", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocsPage(page, "/docs/components/credit-card-input", "credit-card-input");

    const validated = page.locator("#cc-validated");
    const number = validated.locator("[data-slot='credit-card-number']");
    const expiry = validated.locator("[data-slot='credit-card-expiry']");
    const cvc = validated.locator("[data-slot='credit-card-cvc']");

    await number.fill("4242424242424241");
    await page.getByRole("button", { name: "Validate" }).click();
    await expect(page.locator("[data-testid='cc-error']")).toContainText("invalid");

    await number.fill("4242424242424242");
    await expiry.fill("1229");
    await cvc.fill("123");
    await page.getByRole("button", { name: "Validate" }).click();
    await expect(page.locator("[data-testid='cc-valid']")).toContainText("valid");

    await cvc.focus();
    await expect(validated.locator("[data-slot='credit-card-face']")).toHaveAttribute("data-flipped", "true");

    expect(errors).toEqual([]);
  });
});
