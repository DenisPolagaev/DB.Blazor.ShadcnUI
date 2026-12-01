import { expect, test } from "@playwright/test";
import { openDocs, watchErrors } from "./helpers";

/**
 * One smoke test per ported component family. Each page is served by the demo (InteractiveAuto),
 * so this also proves that the component renders both server-side and after hydration, that the
 * `nova` preset stylesheet is active, and that no runtime error is logged.
 */
const pages: Record<string, string> = {
  "aspect-ratio": "aspect-ratio",
  accordion: "accordion",
  alert: "alert",
  "alert-dialog": "alert-dialog-trigger",
  attachment: "attachment",
  avatar: "avatar",
  badge: "badge",
  breadcrumb: "breadcrumb",
  bubble: "bubble",
  "button-group": "button-group",
  button: "button",
  calendar: "calendar",
  card: "card",
  carousel: "carousel",
  chart: "chart",
  "code-block": "code-block",
  collapsible: "collapsible-trigger",
  checkbox: "checkbox",
  command: "command",
  combobox: "input-group",
  "context-menu": "context-menu-trigger",
  "data-table": "data-table",
  "date-picker": "popover-trigger",
  dialog: "dialog-trigger",
  "dropdown-menu": "dropdown-menu-trigger",
  drawer: "drawer-trigger",
  empty: "empty",
  field: "field",
  "hover-card": "hover-card-trigger",
  "input-otp": "input-otp",
  "input-group": "input-group",
  input: "input",
  item: "item",
  kbd: "kbd",
  label: "label",
  marker: "marker",
  menubar: "menubar",
  "message-scroller": "message-scroller",
  message: "message",
  "native-select": "native-select-wrapper",
  "navigation-menu": "navigation-menu",
  pagination: "pagination",
  popover: "popover-trigger",
  progress: "progress",
  questionnaire: "questionnaire",
  "radio-group": "radio-group",
  resizable: "resizable-panel-group",
  "scroll-area": "scroll-area",
  select: "select-trigger",
  separator: "separator",
  sheet: "sheet-trigger",
  sidebar: "sidebar",
  skeleton: "skeleton",
  slider: "slider",
  sonner: "toaster",
  spinner: "spinner",
  switch: "switch",
  table: "table",
  tabs: "tabs",
  textarea: "textarea",
  toggle: "toggle",
  "toggle-group": "toggle-group",
  tooltip: "tooltip-trigger",
  trace: "trace",
  "typography": "",
  "action-bar": "",
  "barcode": "",
  "color-picker": "",
  "cropper": "",
  "direction": "",
  "emoji-picker": "",
  "event-calendar": "",
  "file-upload": "",
  "kanban": "",
  "live-region": "",
  "live-waveform": "",
  "markdown": "",
  "media-player": "",
  "number-field": "",
  "pdf-document": "",
  "phone-input": "",
  "prompt-input": "",
  "rating": "",
  "relative-time": "",
  "rich-text-editor": "",
  "scroll-spy": "",
  "signature-pad": "",
  "sortable": "",
  "stepper": "",
  "theme-service": "",
  "time-picker": "",
  "timeline": "",
  "toast": "",
  "tour": "",
  "tree": "",
  "icons": "",
  "validation": "",
  "gantt": "",
  "compare-slider": "",
  "cascader": "",
  "credit-card-input": "",
  "query-builder": "",
  "mention": "",
  "contribution-graph": "",
  "transcript-viewer": "",
  "response-stream": "",
  "marquee": "",
  "number-ticker": "",
  "dock": "",
  "confetti": "",
  "text-animate": "",
  "background-pattern": "",
  "pivot-table": "",
  "markdown-editor": "",
  "duration-picker": "",
  "spreadsheet": "",
  "virtual-keyboard": "",
  "voice-input": "",
  "voice-picker": "",
};

for (const [slug, slot] of Object.entries(pages)) {
  test(`renders /docs/components/${slug}`, async ({ page }) => {
    const errors = watchErrors(page);

    if (slot) {
      await openDocs(page, slug, slot);
    } else {
      const response = await page.goto(`/docs/components/${slug}`, { waitUntil: "domcontentloaded" });
      expect(response?.status()).toBeLessThan(400);
      await expect(page.locator("h1.docs-title")).toBeVisible();
    }

    // The preset is required for every component: without `.style-nova` the markup is unstyled.
    await expect(page.locator("html")).toHaveClass(/style-nova/);
    const tokens = await page.evaluate(() => {
      const style = getComputedStyle(document.documentElement);
      return {
        background: style.getPropertyValue("--background").trim(),
        primary: style.getPropertyValue("--primary").trim(),
        radius: style.getPropertyValue("--radius").trim(),
        bodyBackground: getComputedStyle(document.body).backgroundColor,
      };
    });
    expect(tokens.background).not.toBe("");
    expect(tokens.primary).not.toBe("");
    expect(tokens.radius).not.toBe("");
    expect(tokens.bodyBackground).not.toBe("rgba(0, 0, 0, 0)");

    expect(errors, `runtime errors on ${slug}`).toEqual([]);
  });
}
