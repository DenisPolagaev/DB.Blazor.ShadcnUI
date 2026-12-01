import { expect, test, type FrameLocator, type Page } from "@playwright/test";
import { waitForBlazor } from "./helpers";

/**
 * The /typeset designer: the docs rail, the customizer pickers, the iframed preview, the toolbar
 * and the URL state. Every assertion goes through a real control — no test-only hooks are wired
 * into the page — because the page is a live port of ui.shadcn.com/typeset.
 */
const IFRAME = "[data-slot='typeset-preview-frame']";
const PICKER = (param: string) => `[data-slot='typeset-picker'][data-param='${param}']`;
const FRAME = (page: Page): FrameLocator => page.frameLocator(IFRAME);

/** Opens the designer and waits until the Blazor circuit answers clicks. */
async function openDesigner(page: Page): Promise<void> {
  const response = await page.goto("/typeset", { waitUntil: "domcontentloaded" });
  expect(response?.status(), "GET /typeset").toBeLessThan(400);
  await expect(page.locator("[data-slot='designer']")).toBeVisible({ timeout: 20_000 });
  await waitForBlazor(page);

  // The markup is server-prerendered; a click before the handlers attach is lost. Click once per
  // attempt and wait for the committed URL before the next one — clicking in a tight poll loop
  // queues several toggles and can leave the page dark after the "off" click below.
  const theme = page.locator("[data-action='theme']");
  await expect
    .poll(
      async () => {
        if (page.url().includes("dark=true")) {
          return true;
        }

        await theme.click({ force: true }).catch(() => undefined);
        await page.waitForTimeout(200);
        return page.url().includes("dark=true");
      },
      { timeout: 30_000, intervals: [300], message: "the typeset page is interactive" },
    )
    .toBe(true);

  await theme.click({ force: true });
  await expect(page).not.toHaveURL(/dark=true/, { timeout: 15_000 });
}

/** Opens a picker and chooses the item with the given label. */
async function pick(page: Page, param: string, label: string): Promise<void> {
  const trigger = page.locator(PICKER(param));
  const item = page.locator("[data-slot='dropdown-menu-radio-item']").filter({ hasText: label }).first();

  await expect
    .poll(
      async () => {
        if ((await item.count()) === 0) {
          await trigger.click({ force: true }).catch(() => undefined);
        }
        return item.count();
      },
      { timeout: 20_000, message: `the ${param} picker opens` },
    )
    .toBeGreaterThan(0);

  await item.click();
  await expect(item).toHaveCount(0);
}

/** Reads a custom property from the .typeset container inside the iframe. */
async function typesetVar(page: Page, property: string): Promise<string> {
  return FRAME(page)
    .locator(".typeset")
    .evaluate((element, name) => getComputedStyle(element).getPropertyValue(name).trim(), property);
}

test.describe("typeset designer", () => {
  test("renders the designer, the customizer and a fixture in the iframe", async ({ page }) => {
    await openDesigner(page);

    await expect(page.locator("[data-slot='typeset-page']")).toBeVisible();
    await expect(page.locator("[data-slot='typeset-customizer']")).toBeVisible();
    await expect(page.locator("[data-slot='typeset-preview']")).toBeVisible();
    await expect(page.locator(PICKER("measure"))).toBeVisible();
    await expect(page.locator(PICKER("heading"))).toBeVisible();
    await expect(page.locator(PICKER("body"))).toBeVisible();
    await expect(page.locator(PICKER("mono"))).toBeVisible();
    await expect(page.locator(PICKER("scale"))).toBeVisible();
    await expect(page.locator(PICKER("leading"))).toBeVisible();
    await expect(page.locator(PICKER("flow"))).toBeVisible();

    const iframe = page.locator(IFRAME);
    await expect(iframe).toHaveAttribute("src", /\/preview\/typeset\/docs\?/);
    await expect(FRAME(page).locator("[data-slot='typeset-preview-root']")).toBeVisible();
    await expect(FRAME(page).locator(".typeset h1")).toHaveText("Building a Streaming Chatbot");

    // The stylesheet is really applied inside the iframe.
    await expect(FRAME(page).locator(".typeset")).toHaveCSS("font-size", "15px");
    expect(await typesetVar(page, "--typeset-size")).toBe("15px");
    expect(await typesetVar(page, "--typeset-leading")).toBe("1.75");
  });

  test("changing Size and Leading restyles the iframe and lands in the URL", async ({ page }) => {
    await openDesigner(page);

    await pick(page, "scale", "18px");
    await expect(page).toHaveURL(/scale=18/);
    await expect(page.locator(IFRAME)).toHaveAttribute("src", /scale=18/);
    await expect.poll(() => typesetVar(page, "--typeset-size"), { timeout: 20_000 }).toBe("18px");

    await pick(page, "leading", "Loose (1.9)");
    await expect(page).toHaveURL(/leading=1\.9/);
    await expect(page.locator(IFRAME)).toHaveAttribute("src", /leading=1\.9/);
    await expect.poll(() => typesetVar(page, "--typeset-leading"), { timeout: 20_000 }).toBe("1.9");

    // The customizer triggers show the committed values too.
    await expect(page.locator(PICKER("scale"))).toContainText("18px");
    await expect(page.locator(PICKER("leading"))).toContainText("Loose (1.9)");
  });

  test("changing Measure and Flow updates the preview width and rhythm", async ({ page }) => {
    await openDesigner(page);

    await pick(page, "measure", "90ch");
    await expect(page).toHaveURL(/measure=90/);
    await expect
      .poll(() => FRAME(page).locator(".preview-params").evaluate((el) => getComputedStyle(el).maxWidth))
      .toBe("630px"); // 42em at the 15px root size

    await pick(page, "flow", "Airy (2em)");
    await expect(page).toHaveURL(/flow=2em/);
    await expect.poll(() => typesetVar(page, "--typeset-flow"), { timeout: 20_000 }).toBe("2em");
  });

  test("the theme toggle renders the iframe dark and the URL keeps dark=true", async ({ page }) => {
    await openDesigner(page);
    const root = FRAME(page).locator("[data-slot='typeset-preview-root']");
    await expect(root).not.toHaveClass(/dark/);

    await page.locator("[data-action='theme']").click();
    await expect(page).toHaveURL(/dark=true/);
    await expect(page.locator(IFRAME)).toHaveAttribute("src", /dark=true/);
    await expect(root).toHaveClass(/dark/);

    await page.locator("[data-action='theme']").click();
    await expect(page).not.toHaveURL(/dark=true/);
    await expect(root).not.toHaveClass(/dark/);
  });

  test("the content switcher loads the Notes fixture and records it in the URL", async ({ page }) => {
    await openDesigner(page);

    await page.locator("[data-item='notes']").click();
    await expect(page).toHaveURL(/item=notes/);
    await expect(page.locator(IFRAME)).toHaveAttribute("src", /\/preview\/typeset\/notes\?/);
    await expect(FRAME(page).locator(".typeset h1")).toHaveText("Platform sync: week 27");

    // The switcher marks the current fixture.
    await expect(page.locator("[data-item='notes']")).toHaveAttribute("data-active", "true");
    await expect(page.locator("[data-item='docs']")).not.toHaveAttribute("data-active", "true");
  });

  test("undo and redo walk the committed picks", async ({ page }) => {
    await openDesigner(page);

    await pick(page, "scale", "18px");
    await pick(page, "leading", "Loose (1.9)");
    await expect(page).toHaveURL(/leading=1\.9/);

    await page.locator("[data-action='undo']").click();
    await expect(page).toHaveURL(/scale=18/);
    await expect(page).not.toHaveURL(/leading=1\.9/);
    await expect.poll(() => typesetVar(page, "--typeset-leading"), { timeout: 20_000 }).toBe("1.75");

    await page.locator("[data-action='redo']").click();
    await expect(page).toHaveURL(/leading=1\.9/);
    await expect.poll(() => typesetVar(page, "--typeset-leading"), { timeout: 20_000 }).toBe("1.9");
  });

  test("the keyboard shortcuts shuffle and reset", async ({ page }) => {
    await openDesigner(page);

    await page.locator("[data-slot='typeset-page']").focus();
    await page.keyboard.press("r");
    await expect(page).toHaveURL(/scale=/);

    const shuffled = new URL(page.url()).searchParams.toString();
    expect(shuffled).toContain("body=");

    await page.keyboard.press("R");
    await expect.poll(() => new URL(page.url()).searchParams.get("leading")).toBe("1.75");
    await expect.poll(() => new URL(page.url()).searchParams.get("measure")).toBe("80");
  });

  test("shortcuts pressed inside the preview iframe are forwarded", async ({ page }) => {
    await openDesigner(page);

    const frame = page.frameLocator("iframe[data-slot='typeset-preview-frame']");
    await frame.locator("body").click();

    const before = new URL(page.url()).searchParams.get("dark");
    await page.keyboard.press("d");

    await expect.poll(() => new URL(page.url()).searchParams.get("dark")).not.toBe(before);
  });

  test("the docs rail generates the picked preset and the prompt", async ({ page }) => {
    await page.setViewportSize({ width: 1600, height: 1000 });
    await openDesigner(page);

    await expect(page.getByRole("tab", { name: "Docs" })).toBeVisible();
    await expect(page.getByRole("tab", { name: "Prompt" })).toBeVisible();

    await pick(page, "body", "Inter");
    const rail = page.locator("[data-slot='designer']");
    const docsTab = rail.locator("[data-slot='tabs-content'][data-state='active']").first();
    await expect(docsTab.getByText("--typeset-font-body: var(--font-inter);")).toBeVisible();

    await page.locator("[data-item='notes']").click();
    await expect(docsTab.getByText(".typeset-notes {")).toBeVisible();

    await page.getByRole("tab", { name: "Prompt" }).click();
    const promptTab = rail.locator("[data-slot='tabs-content'][data-state='active']").first();
    await expect(promptTab.getByText(/Install shadcn\/typeset in this Blazor project/)).toBeVisible();
    await expect(promptTab.getByText(/@\(\(MarkupString\)html\)/)).toBeVisible();
  });

  test("the stylesheet copy action copies the served typeset source", async ({ page, browserName }) => {
    test.skip(browserName !== "chromium", "the clipboard read API is Chromium-only in Playwright");
    await page.context().grantPermissions(["clipboard-read", "clipboard-write"]);
    await page.setViewportSize({ width: 1600, height: 1000 });
    await openDesigner(page);

    await page.getByRole("button", { name: "Copy typeset.css" }).click();

    await expect
      .poll(() => page.evaluate(() => navigator.clipboard.readText()))
      .toContain("--typeset-font-body");
  });

  test("the stylesheet endpoint serves the typeset source", async ({ request }) => {
    const response = await request.get("/typeset.css");
    expect(response.status()).toBe(200);
    expect(response.headers()["content-type"]).toContain("text/css");
    const css = await response.text();
    expect(css).toContain(".typeset");
    expect(css).toContain("--typeset-font-body");
  });
});
