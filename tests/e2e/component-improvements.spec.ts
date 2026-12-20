import { expect, test, type Page } from "@playwright/test";
import { openDocs, waitForBlazor, waitForInteractive } from "./helpers";

/**
 * Component improvements: the newly documented behaviours of the demo components.
 *
 * Every test drives the live example card of its docs page (`<div class="docs-example">` with the
 * upstream title) and asserts the public DOM contract — `data-slot`, `data-*` state and ARIA —
 * instead of brittle CSS paths. The mask/OTP/combobox/badge/progress/dialog/command assertions run
 * against the rendered markup; the data-table checks drive real pointer and keyboard input.
 */

/** The docs example card that follows the given example title. */
function section(page: Page, title: string) {
  return page
    .locator(`h3.docs-example-title:text-is("${title}")`)
    .first()
    .locator("xpath=following-sibling::div[contains(@class,'docs-example')][1]");
}

test.describe("component improvements", () => {
  test("masked date input formats digits and reports the unmasked value", async ({ page }) => {
    await openDocs(page, "input", "input");

    const card = section(page, "Masked Date");
    const input = card.getByLabel("Date");
    await expect(input).toHaveAttribute("placeholder", "__/__/____");

    await input.fill("12345678");
    await expect(input).toHaveValue("12/34/5678");
    await expect(card).toContainText("Unmasked: 12345678");
  });

  test("masked phone input formats digits with the phone template", async ({ page }) => {
    await openDocs(page, "input", "input");

    const card = section(page, "Masked Phone");
    const input = card.getByLabel("Phone");
    await expect(input).toHaveAttribute("placeholder", "+_ (___) ___-__-__");

    await input.fill("12345678901");
    await expect(input).toHaveValue("+1 (234) 567-89-01");
    await expect(card).toContainText("Unmasked: 12345678901");
  });

  test("input OTP pattern lays digits out in slots and keeps the separator read-only", async ({
    page,
  }) => {
    await openDocs(page, "input-otp", "input-otp");

    const otp = section(page, "Pattern").locator("[data-slot='input-otp']");
    const input = otp.locator("input");
    const slots = otp.locator("[data-slot='input-otp-slot']");
    const separator = otp.locator("[data-slot='input-otp-separator']");

    // The pattern drives both the HTML validation pattern and the rendered layout.
    await expect(input).toHaveAttribute("data-pattern", "##-##");
    await expect(slots).toHaveCount(4);
    await expect(separator).toHaveCount(1);
    await expect(separator).toHaveText("-");
    await expect(separator).toHaveAttribute("role", "separator");
    await expect(separator.locator("input")).toHaveCount(0);

    await input.fill("1234");
    await expect(input).toHaveValue("1234");
    await expect(slots.nth(0)).toHaveText("1");
    await expect(slots.nth(1)).toHaveText("2");
    await expect(slots.nth(2)).toHaveText("3");
    await expect(slots.nth(3)).toHaveText("4");

    // The separator is not a fifth editable position: an extra digit is dropped.
    await input.fill("12345");
    await expect(input).toHaveValue("1234");
    await expect(separator).toHaveText("-");
  });

  test("input OTP letter pattern accepts letters and digits and drops foreign characters", async ({
    page,
  }) => {
    await openDocs(page, "input-otp", "input-otp");

    const otp = section(page, "Pattern with Letters").locator("[data-slot='input-otp']");
    const input = otp.locator("input");
    const slots = otp.locator("[data-slot='input-otp-slot']");
    await expect(input).toHaveAttribute("data-pattern", "AAA-###");
    await expect(slots).toHaveCount(6);

    // Symbols and digits at a letter slot are dropped; only the two leading letters survive.
    await input.fill("AB!12@3");
    await expect(input).toHaveValue("AB");
    await expect(slots.nth(0)).toHaveText("A");
    await expect(slots.nth(1)).toHaveText("B");

    // Letters and digits both flow into the slots their marker accepts.
    await input.fill("abc123");
    await expect(input).toHaveValue("abc123");
    await expect(slots.nth(2)).toHaveText("c");
    await expect(slots.nth(5)).toHaveText("3");

    // The last three slots are digits, so trailing letters are dropped too.
    await input.fill("ABCDEF");
    await expect(input).toHaveValue("ABC");
  });

  test("creatable multiple combobox adds a chip and ignores a duplicate", async ({ page }) => {
    await openDocs(page, "combobox", "button");

    const card = section(page, "Creatable Multiple");
    const chips = card.locator("[data-slot='combobox-chip']");
    const chipInput = card.locator("[data-slot='combobox-chip-input']");

    await expect(chips).toHaveCount(1);
    await expect(chips.first()).toHaveAttribute("data-value", "design");

    await chipInput.click();
    await chipInput.pressSequentially("NewTag", { delay: 30 });
    await expect(chipInput).toHaveValue("NewTag");
    await page.keyboard.press("Enter");

    // OnCreate lower-cases the value, so the chip carries the normalised one.
    await expect(chips).toHaveCount(2);
    await expect(card.locator("[data-slot='combobox-chip'][data-value='newtag']")).toHaveText(
      "newtag",
    );
    // The commit clears the field in the same round-trip; typing again before that render lands
    // would let the controlled input overwrite the characters typed in between.
    await expect(chipInput).toHaveValue("");

    // A duplicate (case-insensitive) is rejected instead of creating a second chip.
    // Type at a human pace and wait for the controlled input to echo the text: a Blazor Server
    // round-trip per keystroke means an instant `pressSequentially` can race the re-render.
    await chipInput.pressSequentially("NEWTAG", { delay: 30 });
    await expect(chipInput).toHaveValue("NEWTAG");
    await page.keyboard.press("Enter");
    await expect(chips).toHaveCount(2);
    await expect(chipInput).toHaveValue("NEWTAG");
  });

  test("release 0.7 multi select opens the list generated from Items and selects all", async ({ page }) => {
    await page.goto("/docs/release-07", { waitUntil: "domcontentloaded" });
    const trigger = page.locator("[data-slot='select-trigger']").first();
    await expect(trigger).toBeVisible({ timeout: 20_000 });
    await waitForBlazor(page);
    await waitForInteractive(page);

    const content = page.locator("[data-slot='select-content']").first();
    await expect(content).toHaveAttribute("data-state", "closed");

    // The release page has no Code/Preview tabs, so `waitForInteractive` cannot prove the circuit
    // is live; retry the click until the handler actually opens the panel.
    await expect
      .poll(async () => {
        await trigger.click();
        return content.getAttribute("data-state");
      }, { timeout: 15_000 })
      .toBe("open");
    await expect(content).toBeVisible();
    await expect(content.locator("[role='option']")).toHaveCount(7);

    await content.locator("[data-slot='select-all']").click();
    await expect(page.locator("[data-slot='select-chip']")).toHaveCount(2);

    await page.keyboard.press("Escape");
    await expect(content).toHaveAttribute("data-state", "closed");
  });

  test("banner alert dismisses itself and can be shown again", async ({ page }) => {
    await openDocs(page, "alert", "alert");

    const card = section(page, "Banner");
    const alert = card.locator("[data-slot='alert']");
    await expect(alert).toBeVisible();
    await expect(alert).toHaveAttribute("data-variant", "banner");
    await expect(alert).toHaveAttribute("data-dismissible", "true");
    await expect(alert).toContainText("Your subscription expires soon");

    await alert.getByRole("button", { name: "Dismiss" }).click();
    await expect(card.locator("[data-slot='alert']")).toHaveCount(0);

    const show = card.getByRole("button", { name: "Show banner" });
    await expect(show).toBeVisible();
    await show.click();
    await expect(card.locator("[data-slot='alert']")).toBeVisible();
  });

  test("status badge renders the four data-status states", async ({ page }) => {
    await openDocs(page, "badge", "badge");

    const badges = section(page, "Status").locator("[data-slot='badge'][data-status]");
    await expect(badges).toHaveCount(5);

    const statuses = await badges.evaluateAll((elements) =>
      elements.map((element) => element.getAttribute("data-status") ?? ""),
    );
    expect([...new Set(statuses)].sort()).toEqual(["away", "busy", "offline", "online"]);
    // The dot is decorative; the accessible name carries the status.
    await expect(badges.first().locator("[data-slot='badge-status-dot']")).toHaveAttribute(
      "aria-hidden",
      "true",
    );
  });

  test("overflow badges expose the +N counter and the full title", async ({ page }) => {
    await openDocs(page, "badge", "badge");

    const overflow = section(page, "Overflow").locator("[data-slot='badge-overflow']");
    const items = "alpha, beta, gamma, delta, epsilon";
    await expect(overflow).toHaveAttribute("data-badge-overflow-total", "5");
    await expect(overflow).toHaveAttribute("title", items);
    await expect(overflow).toHaveAttribute("aria-label", items);

    await expect(overflow.locator("[data-slot='badge-overflow-count']")).toHaveText("+2");
    await expect(overflow.locator("[data-slot='badge']")).toHaveCount(3);
  });

  test("circular progress renders the dash ring and its ARIA value", async ({ page }) => {
    await openDocs(page, "progress", "progress");

    const root = section(page, "Circular").locator("[data-slot='progress']");
    await expect(root).toHaveAttribute("role", "progressbar");
    await expect(root).toHaveAttribute("aria-valuemin", "0");
    await expect(root).toHaveAttribute("aria-valuemax", "100");
    await expect(root).toHaveAttribute("aria-valuenow", "72");
    await expect(root).toHaveAttribute("data-shape", "circle");

    await expect(root.locator("svg[data-slot='progress-svg']")).toBeVisible();
    await expect(root.locator("[data-slot='progress-value']")).toHaveText("72%");

    const indicator = root.locator("[data-slot='progress-indicator']");
    await expect(indicator).toHaveAttribute("stroke-dasharray", /^[0-9.]+$/);
    await expect(indicator).toHaveAttribute("stroke-dashoffset", /^[0-9.]+$/);

    const dashArray = Number(await indicator.getAttribute("stroke-dasharray"));
    const dashOffset = Number(await indicator.getAttribute("stroke-dashoffset"));
    expect(dashArray).toBeGreaterThan(0);
    // 72 % painted: the offset is the remaining share of the circumference.
    expect(dashOffset).toBeGreaterThan(0);
    expect(dashOffset).toBeLessThan(dashArray);
  });

  test("gauge progress renders the arc and its ARIA value", async ({ page }) => {
    await openDocs(page, "progress", "progress");

    const root = section(page, "Gauge").locator("[data-slot='progress']");
    await expect(root).toHaveAttribute("role", "progressbar");
    await expect(root).toHaveAttribute("aria-valuenow", "40");
    await expect(root).toHaveAttribute("data-shape", "gauge");
    await expect(root.locator("svg[data-slot='progress-svg']")).toBeVisible();

    const indicator = root.locator("[data-slot='progress-indicator']");
    expect(await indicator.evaluate((element) => element.tagName.toLowerCase())).toBe("path");
    await expect(indicator).toHaveAttribute("stroke-dasharray", /^[0-9.]+$/);
    await expect(indicator).toHaveAttribute("stroke-dashoffset", /^[0-9.]+$/);

    const dashArray = Number(await indicator.getAttribute("stroke-dasharray"));
    const dashOffset = Number(await indicator.getAttribute("stroke-dashoffset"));
    expect(dashArray).toBeGreaterThan(0);
    expect(dashOffset).toBeGreaterThan(0);
    expect(dashOffset).toBeLessThan(dashArray);
  });

  test("responsive dialog swaps to a drawer below its breakpoint", async ({ page }) => {
    await page.setViewportSize({ width: 1440, height: 960 });
    await openDocs(page, "dialog", "button");

    const card = section(page, "Responsive");
    await expect(card.locator("[data-slot='responsive-dialog']")).toHaveAttribute(
      "data-breakpoint",
      "640",
    );

    await card.getByRole("button", { name: "Open Responsive Dialog" }).click();
    await expect(card.locator("[data-slot='dialog-content']")).toBeVisible();
    await expect(card.locator("[data-slot='dialog-content']")).toContainText("Responsive");

    // Crossing the breakpoint re-renders the same open state as a drawer. The drawer is portalled
    // to document.body, so it is located on the page rather than under the example card.
    await page.setViewportSize({ width: 600, height: 800 });
    const drawer = page.locator("[data-slot='drawer-content']");
    await expect(drawer).toBeVisible();
    await expect(card.locator("[data-slot='dialog-content']")).toHaveCount(0);
    await expect(drawer).toContainText("Responsive");
  });

  test("command stack pushes a page and the back button returns to the root", async ({ page }) => {
    await openDocs(page, "command", "command-stack");

    const card = section(page, "Page Stack");
    const stack = card.locator("[data-slot='command-stack']");
    const title = card.locator("[data-slot='command-page-title']");

    await expect(stack).toHaveAttribute("data-page", "root");
    await expect(stack).toHaveAttribute("data-depth", "1");
    await expect(title).toHaveText("Commands");

    await card.locator("[data-slot='command-item']", { hasText: "Open details" }).click();
    await expect(stack).toHaveAttribute("data-page", "details");
    await expect(stack).toHaveAttribute("data-depth", "2");
    await expect(title).toHaveText("Details");
    await expect(card.locator("[data-slot='command-item']", { hasText: "Rename" })).toBeVisible();

    const back = card.locator("[data-slot='command-page-back']");
    await expect(back).toHaveAttribute("aria-label", "Back");
    await back.click();

    await expect(stack).toHaveAttribute("data-page", "root");
    await expect(stack).toHaveAttribute("data-depth", "1");
    await expect(title).toHaveText("Commands");
    await expect(card.locator("[data-slot='command-item']", { hasText: "Open details" })).toBeVisible();
  });

  test("terminal code block renders a prompt per line and one caret", async ({ page }) => {
    await openDocs(page, "code-block", "code-block");

    const card = section(page, "Terminal");
    const pre = card.locator("pre[data-slot='code-block-content']");
    await expect(pre).toHaveAttribute("data-variant", "terminal");

    const lines = pre.locator("[data-slot='code-block-line']");
    await expect(lines).toHaveCount(4);

    const prompts = pre.locator("[data-slot='code-block-prompt']");
    await expect(prompts).toHaveCount(4);
    await expect(prompts.first()).toHaveText("$");
    // The prompt is decorative: it is hidden from assistive tech and is never selected, so a copy
    // of the block contains the commands only, not the `$` glyphs.
    await expect(prompts.first()).toHaveAttribute("aria-hidden", "true");
    await expect(prompts.first()).toHaveCSS("user-select", "none");

    const contents = pre.locator("[data-slot='code-block-line-content']");
    await expect(contents).toHaveCount(4);
    await expect(contents.nth(0)).toHaveText("pnpm install");
    await expect(contents.nth(1)).toHaveText("pnpm dev");
    for (const text of await contents.allInnerTexts()) {
      expect(text.trimStart().startsWith("$")).toBe(false);
    }

    // Only the last line carries the blinking caret.
    await expect(pre.locator("[data-slot='code-block-caret']")).toHaveCount(1);
    await expect(lines.last().locator("[data-slot='code-block-caret']")).toHaveCount(1);
  });

  test("custom prompt terminal uses the configured glyph", async ({ page }) => {
    await openDocs(page, "code-block", "code-block");

    const pre = section(page, "Custom Prompt").locator("pre[data-slot='code-block-content']");
    await expect(pre).toHaveAttribute("data-variant", "terminal");
    await expect(pre.locator("[data-slot='code-block-line']")).toHaveCount(4);

    const prompts = pre.locator("[data-slot='code-block-prompt']");
    await expect(prompts).toHaveCount(4);
    await expect(prompts.first()).toHaveText(">");
    await expect(prompts.first()).toHaveAttribute("aria-hidden", "true");

    // No ShowCaret on this example, so the caret is absent everywhere.
    await expect(pre.locator("[data-slot='code-block-caret']")).toHaveCount(0);
  });

  test("data table column resize handle changes the column width", async ({ page }) => {
    await openDocs(page, "data-table", "data-table");

    const card = section(page, "Resize, Reorder and Edit");
    const table = card.locator("[data-slot='data-table']");
    const handle = table.locator(
      "[data-slot='data-table-resize-handle'][data-column-id='email']",
    );
    const head = table.locator("th[data-column-id='email']");

    await expect(handle).toBeVisible();
    await expect(handle).toHaveAttribute("role", "separator");
    await handle.scrollIntoViewIfNeeded();

    const before = (await head.boundingBox())?.width ?? 0;
    expect(before).toBeGreaterThan(0);

    const box = await handle.boundingBox();
    if (!box) {
      throw new Error("resize handle has no box");
    }

    const startX = box.x + box.width / 2;
    const startY = box.y + box.height / 2;
    await page.mouse.move(startX, startY);
    await page.mouse.down();
    await page.mouse.move(startX + 120, startY, { steps: 12 });
    await page.mouse.up();

    await expect
      .poll(async () => (await head.boundingBox())?.width ?? 0)
      .toBeGreaterThan(before + 60);
    // The drag is committed to the Blazor model: the column keeps its id and its header.
    await expect(head).toHaveAttribute("data-column-id", "email");
    await expect(head).toContainText("Email");
  });

  test("data table double-click edit commits the new value with Enter", async ({ page }) => {
    await openDocs(page, "data-table", "data-table");

    const card = section(page, "Resize, Reorder and Edit");
    const table = card.locator("[data-slot='data-table']");
    const cell = table
      .locator("[data-slot='table-body'] td[data-column-id='email']")
      .first();

    await expect(cell).toBeVisible();
    await expect(cell).toContainText("ken99@example.com");

    await cell.dblclick();
    await expect(cell).toHaveAttribute("data-editing", "true");

    const editor = cell.locator("input[aria-label='Edit email']");
    await expect(editor).toBeVisible();
    await editor.fill("qa-edited@example.com");
    await editor.press("Enter");

    await expect(cell).not.toHaveAttribute("data-editing", "true");
    await expect(cell.locator("span.lowercase")).toHaveText("qa-edited@example.com");
    await expect(card).toContainText("Last edit: email = qa-edited@example.com.");
  });

  test("standalone filter bar renders faceted filters and reports the selection", async ({
    page,
  }) => {
    await openDocs(page, "data-table", "data-table");

    const card = section(page, "Filter Bar");
    const bar = card.locator("[data-slot='data-table-filter-bar']");
    await expect(bar).toBeVisible();
    await expect(card).toContainText("Selected filters: none");

    // The faceted status filter opens the command popover.
    const statusFilter = bar.getByRole("button", { name: "Filter Status" });
    await expect(statusFilter).toBeVisible();
    await statusFilter.click();

    const popover = page.locator("[data-slot='popover-content']").last();
    await expect(popover).toBeVisible();
    await popover.locator("[data-facet-value='success']").click();
    await expect(card).toContainText("Selected filters: status = success");
    // The trigger now advertises the chosen facet.
    await expect(statusFilter).toContainText("Success");

    // The text filter is controlled by the same Selected list.
    await bar.getByLabel("Filter Email").fill("ken");
    await expect(card).toContainText("email = ken");

    // Reset drops every filter.
    await bar.getByRole("button", { name: "Reset filters" }).click();
    await expect(card).toContainText("Selected filters: none");
  });

  test("button loading disables the control and renders the spinner", async ({ page }) => {
    await openDocs(page, "button", "button");

    const card = section(page, "Loading");
    const buttons = card.locator("[data-slot='button'][data-loading='true']");
    await expect(buttons).toHaveCount(4);

    const first = buttons.first();
    await expect(first).toBeDisabled();
    await expect(first).toHaveAttribute("aria-busy", "true");
    const spinner = first.locator("[data-slot='spinner']");
    await expect(spinner).toBeVisible();
    expect(await spinner.evaluate((element) => getComputedStyle(element).animationName)).not.toBe("none");

    // LoadingText replaces the label; the plain loading button keeps its content.
    await expect(card).toContainText("Saving…");
    await expect(card.locator("[data-slot='button-loading-text']").first()).toHaveText("Saving…");
  });

  test("input clear button empties the field and the counter follows the value", async ({ page }) => {
    await openDocs(page, "input", "input");

    const clearCard = section(page, "Clearable");
    const search = clearCard.locator("input[data-slot='input']");
    await expect(search).toHaveValue("shadcn");
    await expect(clearCard).toContainText("Current value: shadcn");

    await clearCard.locator("[data-slot='input-clear']").click();
    await expect(search).toHaveValue("");
    await expect(clearCard.locator("[data-slot='input-clear']")).toHaveCount(0);
    await expect(clearCard).toContainText("Current value: empty");

    const countCard = section(page, "Character Count");
    const count = countCard.locator("[data-slot='input-count']");
    await expect(count).toHaveText("6 / 80");

    await countCard.locator("input[data-slot='input']").fill("Hello");
    await expect(count).toHaveText("5 / 80");
  });

  test("removable badges call back and leave the list", async ({ page }) => {
    await openDocs(page, "badge", "badge");

    const card = section(page, "Removable");
    const badges = card.locator("[data-slot='badge']");
    await expect(badges).toHaveCount(3);

    const remove = card.locator("[data-slot='badge-remove']").first();
    await expect(remove).toHaveAttribute("aria-label", "Remove");
    await remove.click();

    await expect(badges).toHaveCount(2);
    await expect(card).not.toContainText("Design");
    await expect(card).toContainText("Engineering");
  });

  test("custom toast renders its own body instead of the heading", async ({ page }) => {
    await openDocs(page, "toast", "button");

    await page.locator("#toast-custom").click();

    const toast = page.locator("[data-slot='sonner-toast']").first();
    const content = toast.locator("[data-slot='sonner-content']");
    await expect(content).toBeVisible();
    await expect(content).toContainText("Deployment finished");
    await expect(content).toContainText("Production is on build 42.");

    await toast.getByRole("button", { name: "Close" }).click();
    await expect(page.locator("[data-slot='sonner-toast']")).toHaveCount(0);
  });

  test("promise toast settles from loading into success", async ({ page }) => {
    await openDocs(page, "toast", "button");

    await page.locator("#toast-promise").click();
    await expect(page.locator("[data-slot='sonner-toast']", { hasText: "Saving changes…" })).toBeVisible();

    const settled = page.locator("[data-slot='sonner-toast']", { hasText: /Saved [1-4] changes/ });
    await expect(settled).toBeVisible({ timeout: 10_000 });
    await expect(settled.locator("[data-slot='sonner-content']")).toHaveCount(0);
    await expect(page.locator("#toast-promise-result")).toHaveText(/^[1-4] changes$/);
  });
});
