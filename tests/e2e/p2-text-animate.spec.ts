import { expect, test } from "@playwright/test";
import { example, firstPreviewBody, openDocs, watchErrors } from "./helpers";

/**
 * The Text Animate docs page: the CSS reveal keyframes, the typing state machine and the
 * rotate/morph cycle, all in the browser.
 */
test.describe("text animate", () => {
  test("reveals the preview per character with the Magic UI keyframes", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "text-animate", "text-animate");

    const root = firstPreviewBody(page).locator("[data-slot='text-animate']").first();
    await expect(root).toHaveAttribute("data-mode", "per-character");
    await expect(root).toHaveAttribute("data-animation", "blur-in-up");
    await expect(root).toHaveAttribute("aria-label", "Blur in by character");

    const segments = root.locator("[data-slot='text-animate-segment']");
    await expect(segments).toHaveCount(20);
    await expect(root.locator("[data-slot='text-animate-segment']").first()).toHaveCSS(
      "animation-name",
      "cn-text-blur-in-up",
    );

    expect(errors).toEqual([]);
  });

  test("types one grapheme at a time and shows the caret", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "text-animate", "text-animate");

    const typing = example(page, "Typing").locator("[data-slot='text-animate']").first();
    await expect(typing).toHaveAttribute("data-mode", "typing");
    await expect(typing).toHaveAttribute("aria-label", "Hello World! 👋");
    await expect(typing.locator("[data-slot='text-animate-cursor']")).toHaveCount(1);

    const typed = typing.locator("[data-slot='text-animate-typed']");
    const initial = (await typed.textContent()) ?? "";

    await expect
      .poll(async () => (await typed.textContent()) ?? initial, { timeout: 10_000 })
      .not.toBe(initial);

    expect(errors).toEqual([]);
  });

  test("rotates and morphs between words", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "text-animate", "text-animate");

    const rotate = example(page, "Rotate").locator("[data-slot='text-animate']").first();
    await expect(rotate).toHaveAttribute("data-mode", "rotate");
    const item = rotate.locator("[data-slot='text-animate-item']").first();
    const first = (await item.textContent()) ?? "";

    await expect
      .poll(async () => (await item.textContent()) ?? first, { timeout: 10_000 })
      .not.toBe(first);

    const morph = example(page, "Morph").locator("[data-slot='text-animate']").first();
    await expect(morph).toHaveAttribute("data-mode", "morph");
    const morphItem = morph.locator("[data-slot='text-animate-item']").first();
    await expect(morphItem).toHaveCSS("animation-name", "cn-text-morph-in");

    expect(errors).toEqual([]);
  });
});
