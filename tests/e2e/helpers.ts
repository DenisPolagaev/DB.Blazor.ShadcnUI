import { expect, type Page } from "@playwright/test";

/**
 * Opens a docs page and waits until the interactive circuit has hydrated the markup.
 *
 * The demo renders with `InteractiveAuto`; the server-rendered HTML is already complete, but
 * click handlers only work after the circuit/WASM is up. Every component root carries its
 * `data-slot`, so waiting for the requested slot is the cheapest reliable hydration signal.
 */
export async function openDocs(page: Page, slug: string, slot = "button"): Promise<void> {
  const response = await page.goto(`/docs/components/${slug}`, { waitUntil: "domcontentloaded" });
  expect(response?.status(), `docs page /${slug}`).toBeLessThan(400);
  await expect(page.locator(`[data-slot="${slot}"]`).first()).toBeVisible({ timeout: 20_000 });
  await waitForBlazor(page);
  await waitForInteractive(page);
}

/**
 * InteractiveAuto first mounts server-side and upgrades to WASM. `Blazor._internal` exists before
 * the renderer has attached the event handlers, so interaction tests used to race it. Toggling the
 * docs Code/Preview tabs is a no-op for the page state and proves the hardware is live.
 */
export async function waitForInteractive(page: Page): Promise<void> {
  const codeTab = page.locator(".docs-tab", { hasText: "Code" }).first();
  if ((await codeTab.count()) === 0) {
    return;
  }

  for (let attempt = 0; attempt < 40; attempt++) {
    if ((await page.locator(".docs-code-card").count()) > 0) {
      break;
    }
    await codeTab.click({ force: true }).catch(() => undefined);
    await page.waitForTimeout(250);
  }

  await expect(page.locator(".docs-code-card").first()).toBeVisible({ timeout: 5_000 });
  await page.locator(".docs-tab", { hasText: "Preview" }).first().click({ force: true });
  await expect(page.locator(".docs-article .docs-preview .docs-preview-body").first()).toBeVisible();
}

/** Waits until the Blazor circuit has attached its event listeners. */
export async function waitForBlazor(page: Page): Promise<void> {
  await page.waitForFunction(
    () => !!(window as unknown as { Blazor?: { _internal?: unknown } }).Blazor?._internal,
    undefined,
    { timeout: 20_000 },
  );
}

/** Collects page errors and console errors so a component test fails on a runtime exception. */
export function watchErrors(page: Page): string[] {
  const errors: string[] = [];
  page.on("pageerror", (error) => errors.push(`pageerror: ${error.message}`));
  page.on("console", (message) => {
    if (message.type() === "error") {
      const text = message.text();
      // Dev-only noise: the dotnet hot-reload sidecar is not published by `dotnet run --no-build`
      // in every environment, favicon/websocket failures are unrelated to the components, and a
      // lazy block iframe aborts its runtime download when the page navigates away.
      const source = message.location().url ?? "";
      if (/hot-reload-settings\.json|favicon|WebSocket.*failed|Fetch API cannot load .*\.wasm/i.test(text + source)) {
        return;
      }
      errors.push(`console: ${text}`);
    }
  });
  return errors;
}

/** Waits for the two-phase close: the panel renders data-state=closed, then is removed. */
export async function expectExitAnimation(
  page: Page,
  selector: string,
  openAttribute = "data-state",
): Promise<void> {
  const panel = page.locator(selector).first();
  await expect(panel).toHaveAttribute(openAttribute, "closed", { timeout: 5_000 });
  await expect(page.locator(selector)).toHaveCount(0, { timeout: 5_000 });
}

/** Reads a computed style property; used by the animation checks. */
export async function computedStyle(page: Page, selector: string, property: string): Promise<string> {
  return page.locator(selector).first().evaluate(
    (element, name) => getComputedStyle(element).getPropertyValue(name),
    property,
  );
}

/** A docs example section by its upstream title. */
export function example(page: Page, title: string) {
  return page
    .locator(".docs-example")
    .filter({ has: page.locator(`h3.docs-example-title:text-is("${title}")`) })
    .first();
}

/** The n-th preview card of a docs page (0 is the canonical first example). */
export function preview(page: Page, index = 0) {
  return page.locator(".docs-article .docs-preview").nth(index);
}

/** The first example body (the canonical preview) scoped to its preview card. */
export function firstPreviewBody(page: Page) {
  return preview(page).locator(".docs-preview-body").first();
}

/**
 * Samples an element's `data-state` for a short window. The press helper uses it to prove that a
 * panel really renders `data-state="closed"` before it is removed (the two-phase exit), which is
 * what makes `data-closed:animate-out` run.
 */
export async function sampleStates(page: Page, selector: string, ticks = 30): Promise<string[]> {
  const states: string[] = [];
  for (let i = 0; i < ticks; i++) {
    states.push(
      await page.evaluate((css) => {
        const element = document.querySelector(css);
        return element ? (element.getAttribute("data-state") ?? "no-state") : "removed";
      }, selector),
    );
    await page.waitForTimeout(10);
  }
  return states;
}

/** Samples the panel's state and the computed CSS animation name together. */
export async function samplePanel(
  page: Page,
  selector: string,
  ticks = 40,
): Promise<{ states: string[]; animations: string[] }> {
  const states: string[] = [];
  const animations: string[] = [];
  for (let i = 0; i < ticks; i++) {
    const sample = await page.evaluate((css) => {
      const element = document.querySelector(css);
      return element
        ? {
            state: element.getAttribute("data-state") ?? "no-state",
            animation: getComputedStyle(element).animationName,
          }
        : { state: "removed", animation: "none" };
    }, selector);
    states.push(sample.state);
    animations.push(sample.animation);
    await page.waitForTimeout(10);
  }
  return { states, animations };
}



/** Dispatches a real keyboard event to a focused element (Blazor listens to `keydown`). */
export async function press(page: Page, key: string): Promise<void> {
  await page.keyboard.press(key);
}
