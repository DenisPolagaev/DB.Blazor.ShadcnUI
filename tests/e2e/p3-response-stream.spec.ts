import { expect, test, type Locator, type Page } from "@playwright/test";
import { openDocs, watchErrors } from "./helpers";

/**
 * P3 #37: prompt-kit's ResponseStream. The docs page drives the reveal from C#; the browser test
 * waits on the data attributes instead of sleeping, so it is immune to the speed of the circuit.
 */
async function revealed(stream: Locator): Promise<number> {
  return Number(await stream.getAttribute("data-revealed"));
}

async function waitForCompletion(page: Page, container: string): Promise<void> {
  const stream = page.locator(`${container} [data-slot='response-stream']`).first();
  await expect.poll(async () => stream.getAttribute("data-complete"), { timeout: 20_000 }).toBe("true");
  await expect(stream.locator("[data-slot='response-stream-cursor']")).toHaveCount(0);
}

test.describe("P3 response stream", () => {
  test("types, shows a cursor and completes", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "response-stream", "response-stream");

    const container = "#response-typing";
    const stream = page.locator(`${container} [data-slot='response-stream']`).first();
    await expect(stream).toHaveAttribute("data-content-length", "0");

    await page.locator("#response-typing-start").click();
    await expect(stream).toHaveAttribute("data-streaming", "true");
    await expect(stream.locator("[data-slot='response-stream-cursor']")).toBeVisible();

    const initial = await revealed(stream);
    await expect.poll(() => revealed(stream), { timeout: 5_000 }).toBeGreaterThan(initial);
    await waitForCompletion(page, container);

    const text = await stream.locator("[data-slot='response-stream-text']").innerText();
    expect(text).toContain("saved views");
    expect(errors).toEqual([]);
  });

  test("fade, slide and Markdown modes complete", async ({ page }) => {
    const errors = watchErrors(page);
    await openDocs(page, "response-stream", "response-stream");

    await page.locator("#response-fade-start").click();
    await expect(page.locator("#response-fade [data-slot='response-stream']").first())
      .toHaveAttribute("data-mode", "fade");
    await expect(page.locator("#response-fade .cn-response-stream-segment").first()).toBeVisible();
    await waitForCompletion(page, "#response-fade");

    await page.locator("#response-slide-start").click();
    await expect(page.locator("#response-slide [data-slot='response-stream']").first())
      .toHaveAttribute("data-mode", "slide");
    await waitForCompletion(page, "#response-slide");

    await page.locator("#response-markdown-start").click();
    const markdown = page.locator("#response-markdown");
    await expect(markdown.locator("[data-slot='markdown']")).toBeVisible();
    await waitForCompletion(page, "#response-markdown");
    await expect(markdown.locator("[data-slot='markdown']")).toContainText("Release highlights");

    expect(errors).toEqual([]);
  });
});
