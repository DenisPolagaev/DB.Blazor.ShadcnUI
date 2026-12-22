// DB.Blazor.ShadcnUI — the only JavaScript the components need.
//
// Everything else is CSS and Blazor. This module owns the four behaviours a component model
// without portals cannot express on its own:
//   1. modal dialogs   — focus trap, Escape, scroll lock, focus restore;
//   2. dismissable panels (popover / dropdown menu) — outside click, Escape, menu key navigation;
//   3. floating placement — fixed positioning with flip + viewport clamping, `data-side`
//      for the slide-in animations, and the `--radix-*-transform-origin` variable the shadcn
//      class list consumes;
//   4. scroll locking shared by every open modal;
//   5. opt-in portals — moving an overlay host into `document.body` (or a configured container)
//      and returning it on close.
//
// There is no global namespace and no dependency: the file is imported as an ES module.

const FOCUSABLE = [
  "a[href]",
  "area[href]",
  "button:not([disabled])",
  "input:not([disabled]):not([type='hidden'])",
  "select:not([disabled])",
  "textarea:not([disabled])",
  "iframe",
  "[contenteditable='true']",
  "[tabindex]:not([tabindex='-1'])",
].join(",");

const modalStack = [];
const dismissables = new Set();
// One ordered stack of every open overlay layer (modal and non-modal). Escape, outside pointer
// presses and Tab focus trapping consult only the top layer, so a popover opened inside a dialog
// closes first and the dialog stays open.
const layerStack = [];

function pushLayer(layer) {
  const existing = layerStack.indexOf(layer);
  if (existing >= 0) {
    layerStack.splice(existing, 1);
  }
  layerStack.push(layer);
}

function removeLayer(layer) {
  const index = layerStack.indexOf(layer);
  if (index >= 0) {
    layerStack.splice(index, 1);
  }
}

function topLayer() {
  while (layerStack.length > 0 && !layerStack[layerStack.length - 1].el?.isConnected) {
    layerStack.pop();
  }
  return layerStack.length > 0 ? layerStack[layerStack.length - 1] : null;
}
const portalStates = new WeakMap();
let scrollLocks = 0;
let previousOverflow = "";
let previousPaddingRight = "";

function focusables(root) {
  return Array.from(root.querySelectorAll(FOCUSABLE)).filter(
    (el) => !el.hasAttribute("inert") && el.getClientRects().length > 0,
  );
}

function focusFirst(root) {
  const target = focusables(root)[0] ?? root;
  target.focus?.({ preventScroll: true });
}

function lockScroll() {
  if (scrollLocks === 0) {
    const doc = document.documentElement;
    const gap = window.innerWidth - doc.clientWidth;
    previousOverflow = doc.style.overflow;
    previousPaddingRight = doc.style.paddingRight;
    doc.style.overflow = "hidden";
    if (gap > 0) {
      doc.style.paddingRight = `${gap}px`;
    }
  }
  scrollLocks += 1;
}

function unlockScroll() {
  scrollLocks = Math.max(0, scrollLocks - 1);
  if (scrollLocks === 0) {
    const doc = document.documentElement;
    doc.style.overflow = previousOverflow;
    doc.style.paddingRight = previousPaddingRight;
  }
}

function topModal() {
  return modalStack.length > 0 ? modalStack[modalStack.length - 1] : null;
}

function onModalKeyDown(event) {
  const modal = topModal();
  if (!modal) {
    return;
  }

  // Only the innermost layer handles keys. A menu/popover/tooltip above the modal owns Escape and
  // Tab; a modal opened above another modal owns them itself.
  const layer = topLayer();
  if (layer && (layer.kind !== "modal" || layer.entry !== modal)) {
    return;
  }

  if (event.key === "Escape") {
    event.preventDefault();
    notifyDotNet(modal, "DismissAsync");
    return;
  }

  if (event.key !== "Tab") {
    return;
  }

  if (modal.trapFocus === false) {
    return;
  }

  const items = focusables(modal.el);
  if (items.length === 0) {
    event.preventDefault();
    modal.el.focus?.({ preventScroll: true });
    return;
  }

  const first = items[0];
  const last = items[items.length - 1];
  const active = document.activeElement;

  if (!modal.el.contains(active)) {
    event.preventDefault();
    (event.shiftKey ? last : first).focus();
    return;
  }

  if (event.shiftKey && active === first) {
    event.preventDefault();
    last.focus();
  } else if (!event.shiftKey && active === last) {
    event.preventDefault();
    first.focus();
  }
}

/**
 * Removes one stack entry and releases exactly the lock its open took. Unlocking only when the
 * stack becomes empty leaked: every open increments the counter, so closing a nested modal (dialog
 * over a sheet, a confirm on top of a dialog) left the page scroll-locked for good.
 */
function removeModalEntry(entry) {
  const index = modalStack.indexOf(entry);
  if (index < 0) {
    return null;
  }

  modalStack.splice(index, 1);
  removeLayer(entry.layer);
  unlockScroll();
  if (modalStack.length === 0) {
    document.removeEventListener("keydown", onModalKeyDown, true);
  }

  return entry;
}

/** Opens a modal panel: focus trap, Escape, scroll lock, focus restore on close. */
export function openModal(el, dotnet, options = {}) {
  if (!el) {
    return;
  }

  const trapFocus = options.trapFocus !== false;
  const restoreFocus = options.restoreFocus !== false;

  const existing = modalStack.find((entry) => entry.el === el);
  if (existing) {
    // Blazor reuses a DOM node for a new component instance (InteractiveAuto switch, tab switch):
    // rebind the reference instead of stacking the same element twice and locking the page again.
    existing.dotnet = dotnet;
    existing.trapFocus = trapFocus;
    existing.restoreFocus = restoreFocus;
    return;
  }

  const entry = { el, dotnet, previous: document.activeElement, trapFocus, restoreFocus };
  entry.layer = { kind: "modal", el, entry };
  modalStack.push(entry);
  pushLayer(entry.layer);
  lockScroll();
  document.addEventListener("keydown", onModalKeyDown, true);
  requestAnimationFrame(() => focusFirst(el));
}

/** Closes a modal panel and restores focus to the element that opened it. `id` is the panel's DOM
 *  id: the element may already be gone by the time Blazor detaches it, so the stack is matched by
 *  id (or, without one, by the topmost entry). */
export function closeModal(id) {
  if (modalStack.length === 0) {
    return;
  }

  let entry = typeof id === "string" ? modalStack.find((candidate) => candidate.el.id === id) : null;
  if (!entry) {
    // Release the entries whose panel left the DOM without a detach call, so the stack cannot
    // grow across a navigation, then close the topmost panel that is really still there.
    for (const stale of modalStack.filter((candidate) => !candidate.el.isConnected)) {
      removeModalEntry(stale);
    }
    entry = topModal();
  }

  if (!entry) {
    return;
  }

  removeModalEntry(entry);
  if (entry.restoreFocus !== false) {
    entry.previous?.focus?.({ preventScroll: true });
  }
}

/**
 * Moves an opt-in overlay host into `document.body` (or the element matched by `container`) and
 * remembers where it came from. The host passed here must be stable across renders (the component
 * wraps its conditional panel in one), so moving it does not race Blazor adding/removing the panel.
 * Calling it again is a no-op unless the target changed. An unknown selector falls back to body.
 */
export function portalToBody(element, container) {
  if (!element || typeof document === "undefined") {
    return;
  }

  let state = portalStates.get(element);
  if (!state) {
    state = { parent: element.parentNode, next: element.nextSibling, target: null };
    portalStates.set(element, state);
  }

  let target = document.body;
  if (container) {
    try {
      target = document.querySelector(container) ?? document.body;
    } catch {
      target = document.body;
    }
  }

  if (!target || target === element || element.contains(target) || element.parentNode === target) {
    state.target = target;
    return;
  }

  state.target = target;
  target.appendChild(element);
}

/**
 * Returns a portalled host to the parent (and, when still possible, the sibling position) it had
 * before `portalToBody`. Safe to call when the host was never moved or is already detached.
 */
export function restorePortal(element) {
  if (!element || typeof document === "undefined") {
    return;
  }

  const state = portalStates.get(element);
  if (!state) {
    return;
  }

  portalStates.delete(element);
  const parent = state.parent;
  if (!parent || !parent.isConnected || !element.isConnected) {
    return;
  }

  const before = state.next && state.next.parentNode === parent ? state.next : null;
  parent.insertBefore(element, before);
}

function unwrapTrigger(trigger) {
  if (!trigger) {
    return null;
  }
  // Menu triggers are renderless wrappers (`display: contents`); the measurable box belongs to the
  // control the consumer passed as ChildContent. A select trigger is the real <button>.
  if (trigger.style.display === "contents" || getComputedStyle(trigger).display === "contents") {
    return trigger.firstElementChild ?? trigger;
  }
  return trigger;
}

function triggerElement(triggerId, anchorSelector) {
  let trigger = null;
  if (anchorSelector) {
    try {
      trigger = document.querySelector(anchorSelector);
    } catch {
      trigger = null;
    }
  }
  if (!trigger && triggerId) {
    trigger = document.getElementById(triggerId);
    if (!trigger && /^[#.[]/.test(triggerId)) {
      try {
        trigger = document.querySelector(triggerId);
      } catch {
        trigger = null;
      }
    }
  }
  return unwrapTrigger(trigger);
}

/**
 * Places the tooltip arrow on the resolved side. The style presets render a square
 * `[data-slot=tooltip-arrow]` (Radix's Arrow is positioned by the popper); the presets only carry
 * the size and rotation, so the side-dependent offset lives here. The inline `translate`/`rotate`
 * reset is required because Tailwind v4 emits those as the individual transform properties.
 */
function placeArrow(panel, side, geometry) {
  const arrow = panel.querySelector?.('[data-slot="tooltip-arrow"]');
  if (!arrow) {
    return;
  }

  arrow.style.position = "absolute";
  arrow.style.top = "";
  arrow.style.right = "";
  arrow.style.bottom = "";
  arrow.style.left = "";
  arrow.style.translate = "none";
  arrow.style.rotate = "none";

  const half = (arrow.offsetWidth || 10) / 2;
  const margin = 8;
  if (side === "top" || side === "bottom") {
    let left = 50;
    if (geometry?.anchorRect && geometry.width > 0) {
      const anchorCenter = geometry.anchorRect.left + geometry.anchorRect.width / 2;
      left = Math.max(margin, Math.min(geometry.width - margin, anchorCenter - geometry.left));
      arrow.style.left = `${Math.round(left)}px`;
      arrow.style.transform = "translateX(-50%) rotate(45deg)";
    } else {
      arrow.style.left = "50%";
      arrow.style.transform = "translateX(-50%) rotate(45deg)";
    }
    if (side === "top") {
      arrow.style.bottom = `${-half}px`;
    } else {
      arrow.style.top = `${-half}px`;
    }
  } else {
    let top = 50;
    if (geometry?.anchorRect && geometry.height > 0) {
      const anchorCenter = geometry.anchorRect.top + geometry.anchorRect.height / 2;
      top = Math.max(margin, Math.min(geometry.height - margin, anchorCenter - geometry.top));
      arrow.style.top = `${Math.round(top)}px`;
      arrow.style.transform = "translateY(-50%) rotate(45deg)";
    } else {
      arrow.style.top = "50%";
      arrow.style.transform = "translateY(-50%) rotate(45deg)";
    }
    if (side === "left") {
      arrow.style.right = `${-half}px`;
    } else {
      arrow.style.left = `${-half}px`;
    }
  }
}

/**
 * Places a floating panel next to its trigger.
 * `originVar` is the CSS variable the shadcn class list reads (e.g.
 * `--radix-popover-content-transform-origin`), so `origin-(--radix-…)` keeps working.
 */
export function positionFloating(triggerId, panel, options = {}) {
  const anchor = triggerElement(triggerId, options.anchor);
  if (!anchor || !panel) {
    return;
  }

  const side = options.side ?? "bottom";
  const align = options.align ?? "center";
  const sideOffset = options.sideOffset ?? 4;
  const alignOffset = options.alignOffset ?? 0;
  const avoidCollisions = options.avoidCollisions !== false;
  const sticky = options.sticky === true;
  const padding = Number.isFinite(options.collisionPadding)
    ? Math.max(0, options.collisionPadding)
    : 8;

  // Only the first placement has to hide the panel: it is still at 0,0 from the render. A later
  // reposition (resize observer, window scroll) must move the visible panel in one step instead of
  // hiding it, re-measuring and showing it again — that hide/show cycle is a visible blink.
  const firstPlacement = panel.dataset.positioned !== "true";
  if (firstPlacement) {
    panel.style.visibility = "hidden";
    panel.style.left = "0px";
    panel.style.top = "0px";
  }

  panel.style.position = "fixed";

  const rect = anchor.getBoundingClientRect();
  // Read the natural layout height before applying the available-height limit: the panel's
  // max-height references the variable set below, so once it is set offsetHeight is the
  // visible (clipped) height rather than what the content wants. The flip decision needs
  // the natural height, and the final placement needs the clipped one.
  const naturalHeight = panel.offsetHeight;
  const width = panel.offsetWidth;

  let resolved = side;
  const spaceTop = rect.top;
  const spaceBottom = window.innerHeight - rect.bottom;
  const spaceLeft = rect.left;
  const spaceRight = window.innerWidth - rect.right;
  if (avoidCollisions) {
    if (side === "bottom" && spaceBottom < naturalHeight + sideOffset + padding && spaceTop > spaceBottom) {
      resolved = "top";
    } else if (side === "top" && spaceTop < naturalHeight + sideOffset + padding && spaceBottom > spaceTop) {
      resolved = "bottom";
    } else if (side === "right" && spaceRight < width + sideOffset + padding && spaceLeft > spaceRight) {
      resolved = "left";
    } else if (side === "left" && spaceLeft < width + sideOffset + padding && spaceRight > spaceLeft) {
      resolved = "right";
    }
  }

  // Radix limits a select/popover to the space available on the side it was placed, so a long
  // list scrolls inside the viewport instead of pushing the panel to the top edge. Cap it
  // before measuring the final height: a tall list measured uncapped used to clamp `top` to
  // the top padding and then open as a full-height panel over its trigger.
  if (options.availableHeightVar) {
    const availableHeight =
      resolved === "top"
        ? Math.max(0, rect.top - sideOffset - padding)
        : resolved === "bottom"
          ? Math.max(0, window.innerHeight - rect.bottom - sideOffset - padding)
          : Math.max(0, window.innerHeight - padding * 2);
    panel.style.setProperty(options.availableHeightVar, `${availableHeight}px`);
  }

  const size = { width, height: panel.offsetHeight };

  let top;
  let left;
  if (resolved === "right" || resolved === "left") {
    // A side placement keeps the panel beside the trigger and aligns it vertically.
    left = resolved === "right" ? rect.right + sideOffset : rect.left - size.width - sideOffset;
    if (align === "start") {
      top = rect.top + alignOffset;
    } else if (align === "end") {
      top = rect.bottom - size.height - alignOffset;
    } else {
      top = rect.top + (rect.height - size.height) / 2 + alignOffset;
    }
  } else {
    top = resolved === "bottom" ? rect.bottom + sideOffset : rect.top - size.height - sideOffset;
    if (align === "start") {
      left = rect.left + alignOffset;
    } else if (align === "end") {
      left = rect.right - size.width - alignOffset;
    } else {
      left = rect.left + (rect.width - size.width) / 2 + alignOffset;
    }
  }

  if (avoidCollisions || sticky) {
    const maxLeft = Math.max(padding, window.innerWidth - size.width - padding);
    const maxTop = Math.max(padding, window.innerHeight - size.height - padding);
    left = Math.min(Math.max(padding, left), maxLeft);
    top = Math.min(Math.max(padding, top), maxTop);
  }

  left = Math.round(left);
  top = Math.round(top);
  panel.style.left = `${left}px`;
  panel.style.top = `${top}px`;
  panel.dataset.positioned = "true";
  panel.style.visibility = "";
  panel.dataset.side = resolved;
  panel.dataset.align = align;
  placeArrow(panel, resolved, {
    anchorRect: rect,
    left,
    top,
    width: size.width,
    height: size.height,
  });

  if (options.originVar) {
    const originX =
      resolved === "left"
        ? 100
        : resolved === "right"
          ? 0
          : align === "start"
            ? 0
            : align === "end"
              ? 100
              : 50;
    const originY =
      resolved === "top"
        ? 100
        : resolved === "bottom"
          ? 0
          : align === "start"
            ? 0
            : align === "end"
              ? 100
              : 50;
    panel.style.setProperty(options.originVar, `${originX}% ${originY}%`);
  }

  if (options.availableHeightVar) {
    const availableHeight =
      resolved === "top"
        ? Math.max(0, rect.top - sideOffset - padding)
        : resolved === "bottom"
          ? Math.max(0, window.innerHeight - top - padding)
          : Math.max(0, window.innerHeight - padding * 2);
    panel.style.setProperty(options.availableHeightVar, `${availableHeight}px`);
  }

  if (options.anchorWidthVar) {
    panel.style.setProperty(options.anchorWidthVar, `${rect.width}px`);
  }

  if (options.availableWidthVar) {
    panel.style.setProperty(options.availableWidthVar, `${Math.max(0, window.innerWidth - left - padding)}px`);
  }
}

/** Keeps a panel that positions itself (context menu at the pointer) inside the viewport. */
function clampFixedPanel(el) {
  el.style.position = "fixed";
  // Use the coordinates the component wrote, not the animated rect: the enter transform scales
  // the panel around its origin and would otherwise skew the clamp by a few pixels.
  const rect = el.getBoundingClientRect();
  // The anchor coordinates are the component's inline style, not the previous clamp: repeated
  // reposition calls must not drift (or flip the slide direction) once the panel has been clamped.
  if (el.dataset.anchorTop === undefined) {
    el.dataset.anchorTop = el.style.top;
  }
  if (el.dataset.anchorLeft === undefined) {
    el.dataset.anchorLeft = el.style.left;
  }
  const anchorTop = Number.parseFloat(el.dataset.anchorTop);
  const anchorLeft = Number.parseFloat(el.dataset.anchorLeft);
  const baseLeft = Number.parseFloat(el.style.left);
  const baseTop = Number.parseFloat(el.style.top);
  const left0 = Number.isFinite(anchorLeft) ? anchorLeft : Number.isFinite(baseLeft) ? baseLeft : rect.left;
  const top0 = Number.isFinite(anchorTop) ? anchorTop : Number.isFinite(baseTop) ? baseTop : rect.top;
  const width = el.offsetWidth;
  const height = el.offsetHeight;
  const padding = 8;
  const left = Math.min(Math.max(padding, left0), Math.max(padding, window.innerWidth - width - padding));
  const top = Math.min(Math.max(padding, top0), Math.max(padding, window.innerHeight - height - padding));
  el.style.left = `${Math.round(left)}px`;
  el.style.top = `${Math.round(top)}px`;
  // A menu pulled up from the pointer opens upward, so its slide-in comes from the bottom edge;
  // the preset keys the slide direction off data-side. Set it once: changing it mid-animation
  // would make the panel jump into the opposite direction.
  if (!el.dataset.side) {
    el.dataset.side = top0 + height + padding > window.innerHeight ? "top" : "bottom";
  }
  el.dataset.positioned = "true";
  el.style.visibility = "";
}

/**
 * Places a select listbox. Radix has two modes: `popper` behaves like any floating panel, and
 * `item-aligned` (the shadcn default) overlays the list on the trigger so the checked item sits
 * where the trigger is. Both expose the `--radix-select-*` variables the shadcn class list reads.
 */
export function positionSelect(triggerId, panel, options = {}) {
  const anchor = triggerElement(triggerId, options.anchor);
  if (!anchor || !panel) {
    return;
  }

  const padding = 8;

  // The panel is already `position: fixed` from its first render (dp-shadcn.css takes the floating
  // slots out of flow), so it never stretches the trigger's container; zero the coordinates here
  // so the measurement below is not affected by the browser's static-position fallback.
  panel.style.position = "fixed";
  panel.style.visibility = "hidden";
  panel.style.left = "0px";
  panel.style.top = "0px";

  const triggerRect = anchor.getBoundingClientRect();
  // Measure the natural height: the previous open may have left the available-height limit set.
  panel.style.removeProperty("--radix-select-content-available-height");
  // Items are `w-full`; with an auto-width fixed panel that is circular and Chromium resolves it
  // to the viewport width (the panel then clamps itself to the left edge). Size it to its content
  // instead, exactly like Radix measures the listbox.
  panel.style.width = "max-content";
  panel.style.maxWidth = "calc(100vw - 16px)";
  if (!options.itemAligned) {
    panel.style.minWidth = `${Math.ceil(triggerRect.width)}px`;
  }

  if (options.itemAligned) {
    const panelRect = panel.getBoundingClientRect();
    const checked = panel.querySelector('[role="option"][data-state="checked"]');
    const textNode = checked?.lastElementChild;
    const itemTextRect = textNode?.getBoundingClientRect();
    const triggerPaddingLeft = Number.parseFloat(getComputedStyle(anchor).paddingLeft) || 0;

    // Radix lines the selected item's text up with the trigger's value text, not just the edges.
    const itemTextOffset = itemTextRect ? itemTextRect.left - panelRect.left : 0;
    const left = triggerRect.left + triggerPaddingLeft - itemTextOffset;
    const leftDelta = triggerRect.left - left;
    panel.style.minWidth = `${Math.ceil(triggerRect.width + leftDelta)}px`;

    const size = panel.getBoundingClientRect();
    const itemRect = checked ? checked.getBoundingClientRect() : null;
    const itemOffset = itemRect ? itemRect.top - size.top : 0;
    const top = Math.min(
      Math.max(padding, triggerRect.top - itemOffset),
      Math.max(padding, window.innerHeight - size.height - padding),
    );
    const clampedLeft = Math.min(
      Math.max(padding, left),
      Math.max(padding, window.innerWidth - size.width - padding),
    );

    panel.style.left = `${Math.round(clampedLeft)}px`;
    panel.style.top = `${Math.round(top)}px`;
    panel.style.setProperty(
      "--radix-select-content-available-height",
      `${Math.max(0, window.innerHeight - top - padding)}px`,
    );
    panel.style.setProperty("--radix-select-content-transform-origin", "center top");
    panel.dataset.side = "bottom";
  } else {
    positionFloating(triggerId, panel, {
      side: "bottom",
      align: options.align ?? "center",
      sideOffset: options.sideOffset ?? 4,
      originVar: "--radix-select-content-transform-origin",
      availableHeightVar: "--radix-select-content-available-height",
      anchor: options.anchor,
      avoidCollisions: options.avoidCollisions,
      collisionPadding: options.collisionPadding,
      sticky: options.sticky,
    });
  }

  panel.style.setProperty("--radix-select-trigger-width", `${Math.ceil(triggerRect.width)}px`);
  panel.style.setProperty("--radix-select-trigger-height", `${Math.ceil(triggerRect.height)}px`);
  panel.dataset.positioned = "true";
  panel.style.visibility = "";

  // A scroll button appearing shifts the viewport, which breaks the item alignment: position once
  // more with the final button visibility.
  if (syncSelectScrollButtons(panel) && options.itemAligned) {
    positionSelect(triggerId, panel, options);
  }
}

/** Radix mounts a scroll button only while the list can scroll in that direction. */
function syncSelectScrollButtons(panel) {
  const up = panel.querySelector('[data-slot="select-scroll-up-button"]');
  const down = panel.querySelector('[data-slot="select-scroll-down-button"]');
  let changed = false;
  if (up) {
    const visible = panel.scrollTop > 0;
    changed ||= (up.style.display !== "none") !== visible;
    // The class list carries `flex`, which wins over the `hidden` attribute: set display.
    up.style.display = visible ? "" : "none";
  }
  if (down) {
    const visible = panel.scrollTop + panel.clientHeight < panel.scrollHeight - 1;
    changed ||= (down.style.display !== "none") !== visible;
    down.style.display = visible ? "" : "none";
  }
  return changed;
}

const triggerTypeahead = new WeakMap();

/**
 * Radix menu typeahead: keystrokes accumulate for a second and jump focus to the next item whose
 * text starts with the search (`getNextMatch` from `@radix-ui/react-menu`). A repeated character
 * cycles through the items that start with it, and a single-character search never re-focuses the
 * item it started from.
 */
function menuTypeahead(entry, items, key) {
  const now = Date.now();
  if (!entry.menuSearch || now - entry.menuSearch.at > 1000) {
    entry.menuSearch = { text: "", at: now, timer: 0 };
  }

  const state = entry.menuSearch;
  const search = state.text + key;
  state.text = search;
  state.at = now;
  clearTimeout(state.timer);
  state.timer = setTimeout(() => {
    state.text = "";
  }, 1000);

  const current = items.indexOf(document.activeElement);
  const values = items.map((item) => (item.textContent ?? "").trim());
  const currentMatch = current >= 0 ? values[current] : undefined;
  const repeated = search.length > 1 && Array.from(search).every((character) => character === search[0]);
  const normalized = repeated ? search[0] : search;
  const start = Math.max(current, 0);
  let ordered = [...items.slice(start), ...items.slice(0, start)];
  if (normalized.length === 1) {
    ordered = ordered.filter((item) => (item.textContent ?? "").trim() !== currentMatch);
  }

  const needle = normalized.toLowerCase();
  const match = ordered.find(
    (item) =>
      (item.textContent ?? "").trim().toLowerCase().startsWith(needle) && item !== document.activeElement,
  );
  if (match) {
    nextTick(() => match.focus?.({ preventScroll: true }));
  }
}

const hoverBindings = new WeakMap();
let pointerInTransit = false;

function hoverTarget(el) {
  // Triggers are renderless wrappers (`display: contents`); the measurable box belongs to the
  // control the consumer passed as ChildContent.
  return el?.firstElementChild ?? el;
}

function notifyDotNet(binding, method, ...args) {
  try {
    const result = binding.dotnet?.invokeMethodAsync(method, ...args);
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    // The circuit may be gone (page unload, prerender): a lost notification must not throw.
  }
}

/** Runs a callback after the next frame (Radix's `setTimeout(fn)` focus hand-off). */
function nextTick(callback) {
  setTimeout(callback, 0);
}

function pointsFromRect(rect) {
  return [
    { x: rect.left, y: rect.top },
    { x: rect.right, y: rect.top },
    { x: rect.right, y: rect.bottom },
    { x: rect.left, y: rect.bottom },
  ];
}

/** The side of `rect` the pointer left through (Radix's `getExitSideFromRect`). */
function exitSideFromRect(point, rect) {
  const distances = {
    left: Math.abs(rect.left - point.x),
    right: Math.abs(rect.right - point.x),
    top: Math.abs(rect.top - point.y),
    bottom: Math.abs(rect.bottom - point.y),
  };
  return Object.keys(distances).reduce((best, side) => (distances[side] < distances[best] ? side : best), "left");
}

/** The two points just outside the exit edge (Radix's `getPaddedExitPoints`, 5 px bleed). */
function paddedExitPoints(point, side, padding = 5) {
  switch (side) {
    case "top":
      return [
        { x: point.x - padding, y: point.y + padding },
        { x: point.x + padding, y: point.y + padding },
      ];
    case "bottom":
      return [
        { x: point.x - padding, y: point.y - padding },
        { x: point.x + padding, y: point.y - padding },
      ];
    case "left":
      return [
        { x: point.x + padding, y: point.y - padding },
        { x: point.x + padding, y: point.y + padding },
      ];
    default:
      return [
        { x: point.x - padding, y: point.y - padding },
        { x: point.x - padding, y: point.y + padding },
      ];
  }
}

function isPointInPolygon(point, polygon) {
  const { x, y } = point;
  let inside = false;
  for (let index = 0, previous = polygon.length - 1; index < polygon.length; previous = index++) {
    const current = polygon[index];
    const last = polygon[previous];
    const intersects =
      current.y > y !== last.y > y && x < ((last.x - current.x) * (y - current.y)) / (last.y - current.y) + current.x;
    if (intersects) {
      inside = !inside;
    }
  }
  return inside;
}

/** The convex hull of the padded exit points and the target rect (Radix's grace area). */
function convexHull(points) {
  const sorted = points.slice().sort((left, right) =>
    left.x < right.x ? -1 : left.x > right.x ? 1 : left.y < right.y ? -1 : left.y > right.y ? 1 : 0,
  );
  if (sorted.length <= 1) {
    return sorted;
  }

  const build = (input) => {
    const result = [];
    for (const point of input) {
      while (result.length >= 2) {
        const last = result[result.length - 1];
        const before = result[result.length - 2];
        if ((last.x - before.x) * (point.y - before.y) >= (last.y - before.y) * (point.x - before.x)) {
          result.pop();
        } else {
          break;
        }
      }
      result.push(point);
    }
    result.pop();
    return result;
  };

  const upper = build(sorted);
  const lower = build(sorted.slice().reverse());
  return upper.concat(lower);
}

/** The area the pointer may travel through between the trigger and the content. */
function graceArea(exitPoint, exitTarget, enterTarget) {
  const rect = exitTarget.getBoundingClientRect();
  const side = exitSideFromRect(exitPoint, rect);
  return convexHull([...paddedExitPoints(exitPoint, side), ...pointsFromRect(enterTarget.getBoundingClientRect())]);
}

/**
 * Hover/focus behaviour for triggers that render a `display: contents` wrapper (tooltips and hover
 * cards): the wrapper has no box, so the listeners go on the control the consumer passed.
 *
 * A tooltip binding is identified by the content id: Radix opens on the first pointer move, keeps
 * the tooltip open while the pointer travels to the content through a grace area, and closes once
 * the pointer leaves that area. `syncHoverContent` attaches the content listeners once the panel
 * renders and reports the content hover to .NET.
 */
export function bindHoverTrigger(el, dotnet, options = {}) {
  if (options.contentId == null) {
    bindSimpleHoverTrigger(el, dotnet);
    return;
  }

  const target = hoverTarget(el);
  if (!target) {
    return;
  }

  const existing = hoverBindings.get(el);
  if (existing) {
    // The same trigger element can be reused by a later component instance (Blazor reuses nodes):
    // only the reference and the measured control change, the listeners stay attached.
    existing.dotnet = dotnet;
    existing.target = target;
    existing.interactive = options.interactive !== false;
    return;
  }

  const binding = {
    el,
    target,
    dotnet,
    contentId: options.contentId,
    interactive: options.interactive !== false,
    content: null,
    onContentEnter: null,
    onContentLeave: null,
    pointerDown: false,
    lastPointerType: null,
    moveOpened: false,
    grace: null,
    stopGrace() {
      if (!binding.grace) {
        return;
      }
      document.removeEventListener("pointermove", binding.grace);
      binding.grace = null;
      pointerInTransit = false;
    },
    startGrace(event, from, to) {
      binding.stopGrace();
      if (!event || !to) {
        return;
      }
      const area = graceArea({ x: event.clientX, y: event.clientY }, from, to);
      pointerInTransit = true;
      binding.grace = (move) => {
        if (from.contains(move.target) || to.contains(move.target) || binding.target?.contains(move.target)) {
          binding.stopGrace();
          return;
        }
        if (!isPointInPolygon({ x: move.clientX, y: move.clientY }, area)) {
          binding.stopGrace();
          notifyDotNet(binding, "RequestClose");
        }
      };
      document.addEventListener("pointermove", binding.grace);
    },
    attach(content) {
      if (binding.content === content) {
        return;
      }
      binding.stopGrace();
      if (binding.content) {
        binding.content.removeEventListener("pointerenter", binding.onContentEnter);
        binding.content.removeEventListener("pointerleave", binding.onContentLeave);
      }
      binding.content = content;
      if (!content) {
        notifyDotNet(binding, "SetContentHovered", false);
        return;
      }
      binding.onContentEnter = () => {
        binding.stopGrace();
        notifyDotNet(binding, "SetContentHovered", true);
      };
      binding.onContentLeave = (event) => {
        notifyDotNet(binding, "SetContentHovered", false);
        if (event.pointerType !== "touch") {
          binding.startGrace(event, content, target);
        }
      };
      content.addEventListener("pointerenter", binding.onContentEnter);
      content.addEventListener("pointerleave", binding.onContentLeave);
      // Radix dispatches `tooltip.open`; every other open tooltip closes.
      for (const other of hoverBindings.values()) {
        if (
          other !== binding &&
          other.content &&
          other.content !== content &&
          other.content.getAttribute("data-state") === "open"
        ) {
          notifyDotNet(other, "RequestDismiss");
        }
      }
    },
  };

  hoverBindings.set(el, binding);

  target.addEventListener("pointermove", (binding.onPointerMove = (event) => {
    if (event.pointerType === "touch" || pointerInTransit) {
      return;
    }
    if (!binding.moveOpened) {
      binding.moveOpened = true;
      notifyDotNet(binding, "RequestOpen");
    }
    binding.stopGrace();
  }));
  target.addEventListener("pointerleave", (binding.onPointerLeave = (event) => {
    binding.moveOpened = false;
    if (event.pointerType === "touch") {
      return;
    }
    // A non-interactive tooltip closes as soon as the pointer leaves the trigger: the content is
    // not part of the hover bridge.
    if (binding.interactive === false) {
      notifyDotNet(binding, "RequestClose");
      return;
    }
    if (binding.content) {
      binding.startGrace(event, target, binding.content);
    } else {
      notifyDotNet(binding, "RequestClose");
    }
  }));
  target.addEventListener("pointerdown", (binding.onPointerDown = (event) => {
    binding.lastPointerType = event.pointerType;
    if (event.pointerType === "touch") {
      // Touch has no hover gesture: a tap focuses the control and `focusin` opens the panel.
      // Dismissing on the press would cancel the only gesture that can show it.
      return;
    }

    binding.pointerDown = true;
    // Radix closes on pointer down and opens on focus only when the focus is not a pointer press.
    notifyDotNet(binding, "RequestDismiss");
    binding.onPointerUp = () => {
      binding.pointerDown = false;
      binding.onPointerUp = null;
    };
    document.addEventListener("pointerup", binding.onPointerUp, { once: true });
  }));
  target.addEventListener("focusin", (binding.onFocusIn = () => {
    if (!binding.pointerDown) {
      notifyDotNet(binding, "RequestOpen");
    }
  }));
  target.addEventListener("focusout", (binding.onFocusOut = () => notifyDotNet(binding, "RequestDismiss")));
  target.addEventListener("click", (binding.onClick = (event) => {
    // A touch tap already opened the panel through `focusin`; closing on the same tap would make
    // tooltips and hover cards impossible to open on a phone. An outside tap moves focus, which
    // closes it through `focusout`.
    if (binding.lastPointerType === "touch" || event?.pointerType === "touch") {
      return;
    }

    notifyDotNet(binding, "RequestDismiss");
  }));
}

/** Attaches (or detaches) the content half of a tooltip's hover bridge. */
export function syncHoverContent(triggerId) {
  const wrapper = triggerId ? document.getElementById(triggerId) : null;
  const binding = wrapper ? hoverBindings.get(wrapper) : null;
  if (!binding) {
    return;
  }

  const content = binding.contentId ? document.getElementById(binding.contentId) : null;
  binding.attach(content && content.getAttribute("data-state") === "open" ? content : null);
}

/** Hover card behaviour: open on enter, close on leave (the content is a dismissable panel). */
function bindSimpleHoverTrigger(el, dotnet) {
  const target = hoverTarget(el);
  if (!target) {
    return;
  }

  const existing = hoverBindings.get(el);
  if (existing) {
    // A later component instance on the same node: the reference is the only thing that changes
    // (the old WeakSet could not do this, so a re-created hover card went silent).
    existing.dotnet = dotnet;
    existing.target = target;
    return;
  }

  const binding = {
    el,
    target,
    dotnet,
    contentId: null,
    content: null,
    stopGrace() {},
    attach() {},
  };

  binding.onPointerEnter = () => notifyDotNet(binding, "RequestOpen");
  binding.onPointerLeave = () => notifyDotNet(binding, "RequestClose");
  binding.onFocusIn = () => notifyDotNet(binding, "RequestOpen");
  binding.onFocusOut = () => notifyDotNet(binding, "RequestClose");

  target.addEventListener("pointerenter", binding.onPointerEnter);
  target.addEventListener("pointerleave", binding.onPointerLeave);
  target.addEventListener("focusin", binding.onFocusIn);
  target.addEventListener("focusout", binding.onFocusOut);

  hoverBindings.set(el, binding);
}

/**
 * Releases a trigger binding: the listeners on the measured control, the content listeners of the
 * tooltip bridge, the `document` grace-area listener and the pending `pointerup` one-shot. Safe for
 * a trigger that was never bound or was already released.
 */
export function unbindHoverTrigger(el) {
  const binding = el ? hoverBindings.get(el) : null;
  if (!binding) {
    return;
  }

  const target = binding.target;
  binding.stopGrace?.();
  if (binding.onPointerUp) {
    document.removeEventListener("pointerup", binding.onPointerUp);
    binding.onPointerUp = null;
  }
  if (binding.content) {
    binding.content.removeEventListener("pointerenter", binding.onContentEnter);
    binding.content.removeEventListener("pointerleave", binding.onContentLeave);
    binding.content = null;
  }

  for (const [name, handler] of [
    ["pointerenter", binding.onPointerEnter],
    ["pointerleave", binding.onPointerLeave],
    ["pointermove", binding.onPointerMove],
    ["pointerdown", binding.onPointerDown],
    ["focusin", binding.onFocusIn],
    ["focusout", binding.onFocusOut],
    ["click", binding.onClick],
  ]) {
    if (handler) {
      target?.removeEventListener(name, handler);
    }
  }

  binding.dotnet = null;
  hoverBindings.delete(el);
}

/**
 * Closed-select keyboard behaviour: Arrow keys open the list, typing picks an item without
 * opening it (Radix's typeahead), both without scrolling the page.
 */
function onSelectTriggerKeyDown(event) {
  if (event.key === "ArrowDown" || event.key === "ArrowUp") {
    event.preventDefault();
    if (event.currentTarget.getAttribute("aria-expanded") !== "true") {
      event.currentTarget.click();
    }
    return;
  }

  if (event.key.length !== 1 || event.ctrlKey || event.metaKey || event.altKey) {
    return;
  }

  const trigger = event.currentTarget;
  const content = document.getElementById(trigger.getAttribute("aria-controls"));
  if (!content) {
    return;
  }

  const items = Array.from(content.querySelectorAll('[role="option"]')).filter(
    (item) => !item.hasAttribute("data-disabled") && item.getAttribute("aria-disabled") !== "true",
  );
  if (items.length === 0) {
    return;
  }

  const state = triggerTypeahead.get(trigger) ?? { text: "", at: 0 };
  const now = Date.now();
  // A repeated character cycles through the values that start with it.
  state.text =
    now - state.at > 500 || state.text === event.key ? event.key : state.text + event.key;
  state.at = now;
  triggerTypeahead.set(trigger, state);

  const search = state.text.toLowerCase();
  const checked = items.find((item) => item.getAttribute("data-state") === "checked");
  const start = items.indexOf(checked);
  const ordered = [...items.slice(start + 1), ...items.slice(0, start + 1)];
  const match = ordered.find((item) => (item.textContent ?? "").trim().toLowerCase().startsWith(search));
  match?.click();
}

/** Attaches the closed-select keyboard behaviour to a trigger button. */
export function bindSelectTrigger(el) {
  if (!el || el.dataset.selectTriggerBound === "true") {
    return;
  }
  el.dataset.selectTriggerBound = "true";
  el.addEventListener("keydown", onSelectTriggerKeyDown);
}

function closestDismissable(target) {
  for (const entry of dismissables) {
    if (entry.el.contains(target)) {
      return entry;
    }
  }
  return null;
}

function onDismissablePointerDown(event) {
  if (dismissables.size === 0) {
    return;
  }

  const layer = topLayer();
  // A modal above the dismissables owns the pointer; clicking its overlay must not leak through
  // and close a popover that sits underneath it.
  if (!layer || layer.kind !== "dismissable") {
    return;
  }

  const entry = layer.entry;
  if (entry.el.contains(event.target)) {
    return;
  }

  const trigger = entry.triggerId ? document.getElementById(entry.triggerId) : null;
  if (trigger && trigger.contains(event.target)) {
    return;
  }

  if (entry.closeOnOverlayClick === false) {
    return;
  }

  const insideOther = Array.from(dismissables).some(
    (candidate) => candidate !== entry && candidate.el.contains(event.target),
  );
  if (insideOther) {
    return;
  }

  entry.dismissedByPointer = true;
  notifyDotNet(entry, "DismissAsync");
}

/** Focuses the first item of a submenu once Blazor has rendered it (a frame or a SignalR hop). */
function focusSubmenuAsync(trigger) {
  const contentId = trigger.getAttribute("aria-controls");
  let attempts = 0;
  const tick = () => {
    const content = contentId ? document.getElementById(contentId) : null;
    if (content && content.dataset.state === "open") {
      content.querySelector('[role="menuitem"]:not([data-disabled])')?.focus({ preventScroll: true });
      return;
    }
    if (attempts++ < 20) {
      setTimeout(tick, 25);
    }
  };
  tick();
}

/** Arrow/Home/End, Enter/Space and typeahead over a select listbox. */
function handleListboxKeyDown(entry, event) {
  const panel = entry.el;
  const items = Array.from(panel.querySelectorAll('[role="option"]')).filter(
    (item) => !item.hasAttribute("data-disabled") && item.getAttribute("aria-disabled") !== "true",
  );
  if (items.length === 0) {
    return;
  }

  const active = document.activeElement;
  const index = items.indexOf(active);
  let next = -1;

  switch (event.key) {
    case "ArrowDown":
      next = index + 1;
      break;
    case "ArrowUp":
      next = index <= 0 ? items.length - 1 : index - 1;
      break;
    case "Home":
      next = 0;
      break;
    case "End":
      next = items.length - 1;
      break;
    case "Enter":
    case " ":
      event.preventDefault();
      (index >= 0 ? items[index] : items[0]).click();
      return;
    case "Tab":
      // Radix keeps focus inside an open select listbox; Escape is the way out.
      event.preventDefault();
      return;
    default:
      if (event.key.length === 1 && !event.ctrlKey && !event.metaKey && !event.altKey) {
        event.preventDefault();
        typeaheadSelect(entry, items, event.key);
      }
      return;
  }

  event.preventDefault();
  const item = items[(next + items.length) % items.length];
  item?.focus({ preventScroll: true });
  item?.scrollIntoView({ block: "nearest" });
}

function typeaheadSelect(entry, items, key) {
  const now = Date.now();
  if (!entry.typeahead || now - entry.typeahead.at > 500) {
    entry.typeahead = { text: "", at: now };
  }
  // Repeated characters cycle through the items that start with that character.
  entry.typeahead.text = entry.typeahead.text === key ? key : entry.typeahead.text + key;
  entry.typeahead.at = now;

  const search = entry.typeahead.text.toLowerCase();
  const start = items.indexOf(document.activeElement);
  const ordered = [...items.slice(start + 1), ...items.slice(0, start + 1)];
  const match = ordered.find((item) => (item.textContent ?? "").trim().toLowerCase().startsWith(search));
  match?.focus({ preventScroll: true });
  match?.scrollIntoView({ block: "nearest" });
}

function onDismissableKeyDown(event) {
  if (dismissables.size === 0) {
    return;
  }

  const layer = topLayer();
  if (!layer || layer.kind !== "dismissable") {
    return;
  }

  const entry = layer.entry;
  const panel = entry.el;

  if (event.key === "Escape") {
    if (entry.closeOnEscape === false) {
      return;
    }
    event.preventDefault();
    notifyDotNet(entry, "DismissAsync");
    return;
  }

  if (!panel.contains(document.activeElement) && !panel.contains(event.target)) {
    return;
  }

  if (panel.getAttribute("role") === "listbox") {
    handleListboxKeyDown(entry, event);
    return;
  }

  if (panel.getAttribute("role") !== "menu") {
    return;
  }

  const items = Array.from(
    panel.querySelectorAll('[role="menuitem"],[role="menuitemcheckbox"],[role="menuitemradio"]'),
  ).filter((item) => !item.hasAttribute("data-disabled") && !item.disabled);

  if (items.length === 0) {
    return;
  }

  const index = items.indexOf(document.activeElement);
  let next = -1;

  switch (event.key) {
    case "ArrowDown":
      next = index + 1;
      break;
    case "ArrowUp":
      next = index <= 0 ? (entry.loop === false ? 0 : items.length - 1) : index - 1;
      break;
    case "Home":
      next = 0;
      break;
    case "End":
      next = items.length - 1;
      break;
    case "ArrowRight": {
      // ArrowRight opens a submenu and moves into it, like Radix.
      const active = document.activeElement;
      if (active?.matches?.('[data-slot$="sub-trigger"]')) {
        event.preventDefault();
        active.click();
        focusSubmenuAsync(active);
      }
      return;
    }
    case "ArrowLeft": {
      // ArrowLeft leaves a submenu and returns focus to its trigger.
      const submenu = panel.closest('[data-slot$="sub-content"]');
      if (submenu) {
        event.preventDefault();
        const trigger = Array.from(
          document.querySelectorAll('[data-slot$="sub-trigger"]'),
        ).find((candidate) => candidate.getAttribute("aria-controls") === submenu.id);
        notifyDotNet(entry, "DismissAsync");
        trigger?.focus({ preventScroll: true });
      }
      return;
    }
    default:
      // Typeahead: a printable character jumps to an item whose text starts with the search.
      if (
        event.key.length === 1 &&
        !event.ctrlKey &&
        !event.metaKey &&
        !event.altKey
      ) {
        event.preventDefault();
        menuTypeahead(entry, items, event.key);
      }
      return;
  }

  event.preventDefault();
  const target = entry.loop === false ? Math.max(0, Math.min(items.length - 1, next)) : next;
  items[(target + items.length) % items.length]?.focus();
}

/**
 * Opens a non-modal floating panel (popover, dropdown menu).
 * Escape and an outside pointerdown dismiss it; menus additionally get Arrow/Home/End navigation.
 */
export function openDismissable(el, dotnet, options = {}) {
  if (!el) {
    return;
  }

  const listbox = options.listbox === true;
  const fixedPosition = options.fixedPosition === true;
  // A fresh open starts from the component's own coordinates; placement data from a previous
  // mount must not leak into the new open.
  delete el.dataset.anchorTop;
  delete el.dataset.anchorLeft;
  delete el.dataset.side;
  delete el.dataset.positioned;
  const entry = {
    el,
    dotnet,
    triggerId: options.triggerId,
    focus: options.focus,
    loop: options.loop !== false,
    modal: options.modal === true,
    closeOnEscape: options.closeOnEscape !== false,
    closeOnOverlayClick: options.closeOnOverlayClick !== false,
    autoFocus: options.autoFocus !== false,
    reposition: () =>
      fixedPosition
        ? clampFixedPanel(el)
        : listbox
          ? positionSelect(options.triggerId, el, {
              itemAligned: options.itemAligned,
              align: options.align,
              sideOffset: options.sideOffset,
              anchor: options.anchor,
              avoidCollisions: options.avoidCollisions,
              collisionPadding: options.collisionPadding,
              sticky: options.sticky,
            })
          : positionFloating(options.triggerId, el, {
              side: options.side,
              align: options.align,
              sideOffset: options.sideOffset,
              alignOffset: options.alignOffset,
              originVar: options.originVar,
              availableHeightVar: options.availableHeightVar,
              anchorWidthVar: options.anchorWidthVar,
              availableWidthVar: options.availableWidthVar,
              anchor: options.anchor,
              avoidCollisions: options.avoidCollisions,
              collisionPadding: options.collisionPadding,
              sticky: options.sticky,
            }),
  };
  entry.layer = { kind: "dismissable", el, entry };
  pushLayer(entry.layer);

  if (listbox) {
    entry.onScroll = () => syncSelectScrollButtons(el);
    entry.onClick = (event) => {
      const button = event.target.closest?.(
        '[data-slot="select-scroll-up-button"],[data-slot="select-scroll-down-button"]',
      );
      if (!button) {
        return;
      }
      event.preventDefault();
      const direction = button.dataset.slot === "select-scroll-up-button" ? -1 : 1;
      el.scrollBy({ top: direction * el.clientHeight * 0.8 });
    };
    el.addEventListener("scroll", entry.onScroll, true);
    el.addEventListener("click", entry.onClick);
  }

  dismissables.add(entry);
  el.style.visibility = "hidden";
  if (entry.modal) {
    lockScroll();
  }
  document.addEventListener("pointerdown", onDismissablePointerDown, true);
  document.addEventListener("keydown", onDismissableKeyDown, true);
  window.addEventListener("resize", entry.reposition);
  // Scroll events do not bubble, so the capture listener also sees the panel's own lists scrolling
  // (the country catalog, any long select). Re-placing then is wrong: the item-aligned placement
  // measures the checked row against the trigger, so it would follow the scrolled row and drag the
  // whole panel away from the trigger. Only an outer scroll (page, ancestor container) moves it.
  entry.onWindowScroll = (event) => {
    const target = event.target;
    if (target instanceof Node && el.contains(target)) {
      return;
    }
    entry.reposition();
  };
  window.addEventListener("scroll", entry.onWindowScroll, true);

  if (typeof ResizeObserver !== "undefined") {
    let scheduled = false;
    entry.onResize = () => {
      // The observer reports the element once as soon as it starts observing; the opening
      // requestAnimationFrame below places the panel anyway, so that first report is skipped.
      if (!entry.positioned || scheduled) {
        return;
      }
      scheduled = true;
      requestAnimationFrame(() => {
        scheduled = false;
        entry.reposition();
      });
    };
    entry.resizeObserver = new ResizeObserver(entry.onResize);
    entry.resizeObserver.observe(el);
  }

  requestAnimationFrame(() => {
    entry.reposition();
    entry.positioned = true;
    if (options.focus === false || entry.autoFocus === false) {
      return;
    }

    if (options.focus === "panel") {
      el.focus?.({ preventScroll: true });
      return;
    }

    // Radix focuses the checked option of a select, or the first valid one.
    if (listbox) {
      const items = Array.from(el.querySelectorAll('[role="option"]')).filter(
        (item) => !item.hasAttribute("data-disabled") && item.getAttribute("aria-disabled") !== "true",
      );
      const item =
        items.find((candidate) => candidate.getAttribute("data-state") === "checked") ?? items[0];
      if (item) {
        item.focus({ preventScroll: true });
        item.scrollIntoView({ block: "nearest" });
        return;
      }
    }

    // Radix focuses the first menu item, not the menu container: the container has no outline
    // style in the shadcn class list, so focusing it would paint the browser's focus ring.
    if (el.matches('[role="menu"]')) {
      const item = el.querySelector(
        '[role="menuitem"]:not([data-disabled]),[role="menuitemcheckbox"]:not([data-disabled]),[role="menuitemradio"]:not([data-disabled])',
      );
      if (item) {
        item.focus({ preventScroll: true });
        return;
      }
    }

    focusFirst(el);
  });
}

/** Releases one panel: listeners, observers, timers and (optionally) the focus return. */
function teardownDismissable(entry, restoreFocus) {
  dismissables.delete(entry);
  removeLayer(entry.layer);
  if (entry.modal) {
    unlockScroll();
  }
  window.removeEventListener("resize", entry.reposition);
  window.removeEventListener("scroll", entry.onWindowScroll, true);
  entry.resizeObserver?.disconnect();
  if (entry.menuSearch) {
    clearTimeout(entry.menuSearch.timer);
    entry.menuSearch = null;
  }
  if (entry.onScroll) {
    entry.el.removeEventListener("scroll", entry.onScroll, true);
  }
  if (entry.onClick) {
    entry.el.removeEventListener("click", entry.onClick);
  }
  // Radix returns focus to the trigger after Escape or a selection; after an outside pointer
  // press the user's click decides where focus goes. A composite trigger (the combobox input
  // group) is not focusable itself, so use its first focusable control.
  // Tooltips and hover cards use focus: "none": they are non-interactive and must not pull
  // focus back to the trigger, because the trigger's focus listener would immediately reopen
  // the panel (the pointer already left it).
  if (restoreFocus && !entry.dismissedByPointer && entry.focus !== "none") {
    const trigger = triggerElement(entry.triggerId);
    const target = trigger?.matches?.("input, textarea, button, a, [tabindex]")
      ? trigger
      : trigger?.querySelector?.("input, textarea, button, a, [tabindex]");
    target?.focus?.({ preventScroll: true });
  }
  if (dismissables.size === 0) {
    document.removeEventListener("pointerdown", onDismissablePointerDown, true);
    document.removeEventListener("keydown", onDismissableKeyDown, true);
  }
}

/** Closes a dismissable panel. Safe to call twice (Dispose + outside click can race). `id` matches
 *  the panel that may already have left the DOM; a call without an id closes the topmost panel,
 *  the same rule `closeModal` uses. */
export function closeDismissable(id) {
  const entries = Array.from(dismissables);
  if (entries.length === 0) {
    return;
  }

  const targets =
    typeof id === "string" ? entries.filter((entry) => entry.el.id === id) : [entries[entries.length - 1]];

  if (targets.length === 0) {
    // The id no longer describes a bound panel (the element was replaced): release the entries
    // whose panel left the DOM so neither the entry nor its listeners outlive it.
    for (const stale of entries.filter((entry) => !entry.el.isConnected)) {
      teardownDismissable(stale, false);
    }
    return;
  }

  for (const entry of targets) {
    teardownDismissable(entry, true);
  }
}

/** Moves focus into a panel (used by popovers that contain no focusable element). */
export function focusPanel(el) {
  el?.focus?.({ preventScroll: true });
}

const commandBindings = new WeakMap();

/** Arrow Left/Right move between menubar triggers (and switch the open menu, like Radix). */
export function bindMenubar(el) {
  if (!el || el.dataset.menubarBound === "true") {
    return;
  }
  el.dataset.menubarBound = "true";

  el.addEventListener("keydown", (event) => {
    if (event.key !== "ArrowLeft" && event.key !== "ArrowRight") {
      return;
    }

    const triggers = Array.from(el.querySelectorAll('[data-slot="menubar-trigger"]'));
    const focusedTrigger = document.activeElement?.closest?.('[data-slot="menubar-trigger"]');
    const openTrigger = triggers.find((trigger) => trigger.getAttribute("data-state") === "open");
    const current = focusedTrigger ?? openTrigger;
    const index = triggers.indexOf(current);
    if (index < 0) {
      return;
    }

    event.preventDefault();
    const step = event.key === "ArrowRight" ? 1 : -1;
    const next = triggers[(index + step + triggers.length) % triggers.length];
    next.focus({ preventScroll: true });
    if (openTrigger) {
      next.click();
    }
  });
}

/**
 * Command palette behaviour (cmdk): client-side filtering, the highlighted item, arrow/Home/End
 * navigation, Enter to choose, and the empty state. The components are static markup; everything
 * that changes on every keystroke stays in the browser.
 */
export function bindCommand(el) {
  if (!el || commandBindings.has(el)) {
    return;
  }

  const state = { input: null, items: [], groups: [], empty: null };
  commandBindings.set(el, state);

  state.onInput = () => applyCommandFilter(el);
  state.onKeyDown = (event) => handleCommandKeyDown(el, event);
  state.onPointerMove = (event) => {
    const item = event.target.closest?.("[cmdk-item]");
    if (!item || !el.contains(item)) {
      return;
    }
    selectCommandItem(el, item);
  };

  el.addEventListener("input", state.onInput);
  el.addEventListener("keydown", state.onKeyDown);
  el.addEventListener("pointermove", state.onPointerMove);

  // Blazor can re-render the item list after the query was typed (async results, manual
  // ShouldFilter). Nothing recalculates the filter otherwise, so `CommandEmpty` would stay on top
  // of fresh results. The observer is confined to this root and is collected with it.
  state.observer = new MutationObserver(() => applyCommandFilter(el));
  state.observer.observe(el, { childList: true, subtree: true });

  applyCommandFilter(el);
}

function commandParts(el) {
  return {
    input: el.querySelector("[cmdk-input]"),
    items: Array.from(el.querySelectorAll("[cmdk-item]")),
    groups: Array.from(el.querySelectorAll("[cmdk-group]")),
    empty: el.querySelector("[cmdk-empty]"),
  };
}

function setCommandVisible(element, visible) {
  const display = visible ? "" : "none";
  if (element.style.display !== display) {
    element.style.display = display;
  }
  if (element.hidden === visible) {
    element.hidden = !visible;
  }
}

function commandItemValue(item) {
  const value = item.getAttribute("data-value");
  return (value ?? item.textContent ?? "").trim().toLowerCase();
}

function applyCommandFilter(el) {
  const { input, items, groups, empty } = commandParts(el);
  const search = (input?.value ?? "").trim().toLowerCase();
  const filtering = el.dataset.shouldFilter !== "false" && search.length > 0;

  for (const item of items) {
    const value = commandItemValue(item);
    const keywords = (item.getAttribute("data-keywords") ?? "").toLowerCase();
    const matches = !filtering || value.includes(search) || (keywords.length > 0 && keywords.includes(search));
    setCommandVisible(item, matches);
    if (!matches) {
      item.setAttribute("aria-selected", "false");
      item.dataset.selected = "false";
    }
  }

  for (const group of groups) {
    const hasVisibleItem = Array.from(group.querySelectorAll("[cmdk-item]")).some(
      (item) => item.style.display !== "none",
    );
    setCommandVisible(group, hasVisibleItem);
  }

  if (empty) {
    setCommandVisible(empty, !items.some((item) => item.style.display !== "none"));
  }

  // cmdk always highlights the first enabled item after the filter changes.
  const enabled = enabledCommandItems(el);
  selectCommandItem(el, enabled[0] ?? null);
}

function enabledCommandItems(el) {
  return Array.from(el.querySelectorAll("[cmdk-item]")).filter(
    (item) =>
      item.style.display !== "none" &&
      item.getAttribute("data-disabled") !== "true" &&
      item.getAttribute("aria-disabled") !== "true",
  );
}

function selectedCommandItem(el) {
  return el.querySelector('[cmdk-item][data-selected="true"]');
}

function selectCommandItem(el, item) {
  if (
    item &&
    (item.getAttribute("data-disabled") === "true" || item.getAttribute("aria-disabled") === "true")
  ) {
    return;
  }

  const previous = selectedCommandItem(el);
  if (previous && previous !== item) {
    previous.dataset.selected = "false";
    previous.setAttribute("aria-selected", "false");
  }

  const input = el.querySelector("[cmdk-input]");
  if (!item) {
    input?.removeAttribute("aria-activedescendant");
    return;
  }

  item.dataset.selected = "true";
  item.setAttribute("aria-selected", "true");
  if (input && item.id) {
    input.setAttribute("aria-activedescendant", item.id);
  }
  item.scrollIntoView({ block: "nearest" });
}

function handleCommandKeyDown(el, event) {
  if (event.key === "Enter") {
    const selected = selectedCommandItem(el);
    const items = enabledCommandItems(el);
    const target = selected ?? items[0];
    if (target) {
      event.preventDefault();
      target.click();
    }
    return;
  }

  const items = enabledCommandItems(el);
  if (items.length === 0) {
    return;
  }

  const current = items.indexOf(selectedCommandItem(el));
  const loop = el.dataset.loop === "true";
  let next;

  switch (event.key) {
    case "ArrowDown":
      next = current < 0 ? 0 : current + 1;
      break;
    case "ArrowUp":
      next = current < 0 ? items.length - 1 : current - 1;
      break;
    case "Home":
      next = 0;
      break;
    case "End":
      next = items.length - 1;
      break;
    case "PageDown":
      next = Math.min(items.length - 1, current + 8);
      break;
    case "PageUp":
      next = Math.max(0, current - 8);
      break;
    default:
      return;
  }

  event.preventDefault();
  if (next < 0) {
    next = loop ? items.length - 1 : 0;
  } else if (next >= items.length) {
    next = loop ? 0 : items.length - 1;
  }

  selectCommandItem(el, items[next]);
}

/**
 * Sizes an accordion panel. Radix measures the content and exposes the height as
 * `--radix-accordion-content-height`; doing the same keeps the CSS (and therefore the class
 * list) identical to shadcn/ui, and the height transition runs on the real content height.
 */
export function syncAccordion(el, open) {
  if (!el) {
    return;
  }

  const height = el.scrollHeight;
  el.style.setProperty("--radix-accordion-content-height", `${height}px`);
  el.style.height = open ? `${height}px` : "0px";
}

/**
 * Clicking an input-group addon (its padding, an icon or text) focuses the group's control, the
 * same behaviour the React addon gets from its onClick handler. A click on a nested button is
 * left alone.
 */
export function bindInputGroupAddon(el) {
  if (!el || el.dataset.inputGroupAddonBound === "true") {
    return;
  }

  el.dataset.inputGroupAddonBound = "true";
  el.addEventListener("click", (event) => {
    if (event.target?.closest?.("button")) {
      return;
    }

    el.parentElement?.querySelector("input, textarea")?.focus();
  });
}

const sidebarBindings = new Map();

/** Binds Ctrl/Cmd+shortcut and the mobile breakpoint of a SidebarProvider. */
export function bindSidebarProvider(id, dotnet, options = {}) {
  unbindSidebarProvider(id);

  const breakpoint = options.breakpoint ?? 768;
  const shortcut = (options.shortcut ?? "b").toLowerCase();
  const mql = window.matchMedia(`(max-width: ${breakpoint - 1}px)`);
  const binding = { dotnet, mql };

  // Both listeners live on `window`/`matchMedia` and outlive the component when a detach call is
  // lost (a closed circuit), so every notification goes through the guarded helper: a disposed
  // DotNetObjectReference must not turn each viewport resize into an unhandled rejection.
  binding.onBreakpoint = () => notifyDotNet(binding, "SetMobileFromJs", window.innerWidth < breakpoint);
  binding.onKeyDown = (event) => {
    if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === shortcut) {
      event.preventDefault();
      notifyDotNet(binding, "ToggleSidebarFromJs");
    }
  };

  mql.addEventListener("change", binding.onBreakpoint);
  window.addEventListener("keydown", binding.onKeyDown);
  sidebarBindings.set(id, binding);
  binding.onBreakpoint();
}

/** Removes the bindings of a SidebarProvider. Safe when nothing was bound. */
export function unbindSidebarProvider(id) {
  const binding = sidebarBindings.get(id);
  if (!binding) {
    return;
  }

  binding.mql.removeEventListener("change", binding.onBreakpoint);
  window.removeEventListener("keydown", binding.onKeyDown);
  binding.dotnet = null;
  sidebarBindings.delete(id);
}

/** Persists the desktop open state like the React provider. */
export function setSidebarCookie(value) {
  document.cookie = `sidebar_state=${value}; path=/; max-age=604800`;
}

const sliderBindings = new WeakMap();

/** Value of a slider pointer position, Radix's `getValueFromPointer`. */
function sliderValueFromPointer(root, event, options) {
  const track = root.querySelector('[data-slot="slider-track"]') ?? root;
  const rect = track.getBoundingClientRect();
  const vertical = options.orientation === "vertical";
  const ratio = vertical
    ? 1 - (event.clientY - rect.top) / (rect.height || 1)
    : (event.clientX - rect.left) / (rect.width || 1);
  return options.min + Math.min(1, Math.max(0, ratio)) * (options.max - options.min);
}

/** Radix's step snapping: round to the step grid and to the step's own decimal count. */
function sliderSnap(value, options) {
  const clamped = Math.min(options.max, Math.max(options.min, value));
  const step = options.step > 0 ? options.step : 1;
  const decimals = (String(step).split(".")[1] ?? "").length;
  const snapped = Math.round((clamped - options.min) / step) * step + options.min;
  return Number(snapped.toFixed(decimals));
}

function sliderPercent(value, options) {
  if (options.max <= options.min) {
    return 0;
  }
  return Math.min(100, Math.max(0, ((value - options.min) / (options.max - options.min)) * 100));
}

function sliderClosestIndex(values, value) {
  let index = 0;
  let distance = Infinity;
  values.forEach((candidate, position) => {
    const next = Math.abs(candidate - value);
    if (next < distance) {
      distance = next;
      index = position;
    }
  });
  return index;
}

/** Paints the thumbs and the range from the drag's own values, so the drag is smooth. */
function paintSlider(root, values, options) {
  const vertical = options.orientation === "vertical";
  const percentage = (value) => `${Math.round(sliderPercent(value, options) * 1000) / 1000}%`;
  Array.from(root.querySelectorAll('[data-slot="slider-thumb"]')).forEach((thumb, index) => {
    const value = values[index];
    if (value === undefined) {
      return;
    }
    thumb.setAttribute("aria-valuenow", String(value));
    const position = `calc(${percentage(value)} - 0.375rem)`;
    if (vertical) {
      thumb.style.bottom = position;
    } else {
      thumb.style.left = position;
    }
  });

  const range = root.querySelector('[data-slot="slider-range"]');
  if (range && values.length > 0) {
    const start = sliderPercent(Math.min(...values), options);
    const end = 100 - sliderPercent(Math.max(...values), options);
    if (vertical) {
      range.style.bottom = `${start}%`;
      range.style.top = `${end}%`;
      range.style.height = "";
    } else {
      range.style.left = `${start}%`;
      range.style.right = `${end}%`;
      range.style.width = "";
    }
  }
}

/**
 * Multi-thumb slider: Radix computes the value from the pointer and moves the closest thumb. The
 * trigger is the root element (the thumbs are plain `role="slider"` spans); the values are painted
 * optimistically while the component re-renders, and .NET keeps them sorted like Radix does.
 */
export function bindSlider(root, dotnet, options = {}) {
  if (!root) {
    return;
  }

  let state = sliderBindings.get(root);
  if (!state) {
    state = {
      dotnet,
      options: null,
      values: [],
      dragging: false,
      index: -1,
      frame: 0,
      pendingIndex: -1,
      pendingValue: null,
    };
    sliderBindings.set(root, state);

    // The drag paints the thumbs itself, so .NET only has to hear one value per animation frame:
    // a pointer-move stream is 60-120 events per second and each callback is a SignalR round trip
    // on Blazor Server. The last value of the frame wins; the pointerup flushes it immediately.
    state.flush = () => {
      if (state.frame && typeof cancelAnimationFrame === "function") {
        cancelAnimationFrame(state.frame);
      }
      state.frame = 0;
      if (state.pendingIndex < 0) {
        return;
      }

      const index = state.pendingIndex;
      const value = state.pendingValue;
      state.pendingIndex = -1;
      state.pendingValue = null;
      notifyDotNet(state, "SetThumbValueFromJs", index, value);
    };

    state.schedule = () => {
      if (state.frame) {
        return;
      }
      if (typeof requestAnimationFrame !== "function") {
        state.flush();
        return;
      }
      state.frame = requestAnimationFrame(() => {
        state.frame = 0;
        state.flush();
      });
    };

    state.update = (raw) => {
      if (!state.dragging || state.index < 0 || !state.options) {
        return;
      }
      const next = state.values.slice();
      next[state.index] = sliderSnap(raw, state.options);
      const moved = next[state.index];
      next.sort((left, right) => left - right);
      state.values = next;
      state.index = next.indexOf(moved);
      paintSlider(root, next, state.options);
      state.pendingIndex = state.index;
      state.pendingValue = moved;
      state.schedule();
    };

    state.onPointerDown = (event) => {
      if (!state.options || state.options.disabled || root.dataset.disabled === "true" || event.button !== 0) {
        return;
      }
      const value = sliderValueFromPointer(root, event, state.options);
      state.index = sliderClosestIndex(state.values, value);
      state.dragging = true;
      try {
        root.setPointerCapture(event.pointerId);
      } catch {
        // The pointer may already be gone (synthetic events); dragging still works without capture.
      }
      root.querySelectorAll('[data-slot="slider-thumb"]')[state.index]?.focus({ preventScroll: true });
      event.preventDefault();
      state.update(value);
    };
    state.onPointerMove = (event) => {
      if (state.dragging) {
        state.update(sliderValueFromPointer(root, event, state.options));
      }
    };
    state.onEndDrag = (event) => {
      if (!state.dragging) {
        return;
      }
      state.dragging = false;
      try {
        root.releasePointerCapture(event.pointerId);
      } catch {
        // Nothing captured (see above).
      }
      // The drag is over: do not wait for the next frame to report the value it stopped on.
      state.flush();
    };

    root.addEventListener("pointerdown", state.onPointerDown);
    root.addEventListener("pointermove", state.onPointerMove);
    root.addEventListener("pointerup", state.onEndDrag);
    root.addEventListener("pointercancel", state.onEndDrag);
  }

  state.dotnet = dotnet;
  state.options = {
    min: Number(options.min ?? 0),
    max: Number(options.max ?? 100),
    step: Number(options.step ?? 1),
    orientation: options.orientation === "vertical" ? "vertical" : "horizontal",
    disabled: options.disabled === true,
  };
  if (!state.dragging) {
    state.values = Array.isArray(options.values) ? options.values.map(Number) : [];
  }
}

/** Releases the drag listeners and the pending report of one slider root. */
export function unbindSlider(root) {
  const state = root ? sliderBindings.get(root) : null;
  if (!state) {
    return;
  }

  if (state.frame && typeof cancelAnimationFrame === "function") {
    cancelAnimationFrame(state.frame);
  }
  state.frame = 0;
  state.pendingIndex = -1;
  state.pendingValue = null;
  state.dragging = false;

  root.removeEventListener("pointerdown", state.onPointerDown);
  root.removeEventListener("pointermove", state.onPointerMove);
  root.removeEventListener("pointerup", state.onEndDrag);
  root.removeEventListener("pointercancel", state.onEndDrag);

  state.dotnet = null;
  sliderBindings.delete(root);
}

const otpBindings = new WeakMap();
const otpMarkerCharacters = "#A*";

/** The slot markers of a segment mask (`#`, `A`, `*`), or null for a plain OTP input. */
function otpMaskMarkers(input) {
  const pattern = input?.dataset?.pattern;
  if (!pattern) {
    return null;
  }

  const markers = [];
  for (const character of pattern) {
    if (otpMarkerCharacters.includes(character)) {
      markers.push(character);
    }
  }
  return markers.length > 0 ? markers : null;
}

/** True when a slot marker accepts one character (`#` digit, `A` letter, `*` both). */
function otpMaskAccepts(marker, character) {
  if (marker === "#") {
    return character >= "0" && character <= "9";
  }
  if (marker === "A") {
    return /\p{L}/u.test(character);
  }
  if (marker === "*") {
    return /[\p{L}\p{N}]/u.test(character);
  }
  return false;
}

/**
 * Collapses raw input (typing, paste, autofill) to the compact value of a segment mask: separator
 * literals, whitespace and characters the target slot does not accept are dropped. The caret is
 * mapped to the same number of accepted characters.
 */
function otpNormalizeValue(value, markers, caret) {
  const raw = String(value ?? "");
  const target = caret === null || caret === undefined ? raw.length : caret;
  let out = "";
  let logical = 0;
  let mapped = null;
  for (let index = 0; index < raw.length; index += 1) {
    if (index === target) {
      mapped = out.length;
    }
    if (logical >= markers.length) {
      continue;
    }
    const character = raw[index];
    if (/\s/.test(character)) {
      continue;
    }
    if (!otpMaskAccepts(markers[logical], character)) {
      continue;
    }
    out += character;
    logical += 1;
  }
  if (mapped === null) {
    mapped = Math.min(target, out.length);
  }
  return { value: out, caret: Math.min(mapped, out.length) };
}

/** DOM slot position -> logical slot index (the mask may put literals between the slots). */
function otpIndexMap(input) {
  const raw = input?.dataset?.indexMap;
  if (!raw) {
    return null;
  }
  const map = raw
    .split(",")
    .map((value) => Number.parseInt(value, 10))
    .filter((value) => Number.isInteger(value));
  return map.length > 0 ? map : null;
}

/** The slots of an OTP input, in DOM order (their order is the value order). */
function otpSlots(input) {
  const container = input?.parentElement;
  return container ? Array.from(container.querySelectorAll('[data-slot="input-otp-slot"]')) : [];
}

/**
 * input-otp's selection model: a collapsed caret never sits between characters, it always covers
 * one slot, and typing over it replaces that character. Repeated on every `selectionchange`, like
 * the package's document listener.
 */
function normalizeOtpSelection(input, previous) {
  const max = input.maxLength > 0 ? input.maxLength : 0;
  const value = input.value;
  let start = input.selectionStart;
  let end = input.selectionEnd;
  let direction = input.selectionDirection;

  if (start === null || end === null || value.length === 0) {
    return { start, end, direction };
  }

  const collapsed = start === end;
  const atEndBelowMax = start === value.length && value.length < max;
  if (!collapsed || atEndBelowMax) {
    return { start, end, direction };
  }

  let nextStart = -1;
  let nextEnd = -1;
  let nextDirection = direction;
  if (start === 0) {
    nextStart = 0;
    nextEnd = 1;
    nextDirection = "forward";
  } else if (start === max) {
    nextStart = start - 1;
    nextEnd = start;
    nextDirection = "backward";
  } else if (max > 1 && value.length > 1) {
    let offset = 0;
    if (previous.start !== null && previous.end !== null) {
      nextDirection = start < previous.end ? "backward" : "forward";
      const previousCollapsed = previous.start === previous.end && previous.start < max;
      if (nextDirection === "backward" && !previousCollapsed) {
        offset = -1;
      }
    }
    nextStart = offset + start;
    nextEnd = offset + start + 1;
  }

  if (nextStart < 0 || nextEnd < 0 || nextStart === nextEnd) {
    return { start, end, direction };
  }

  return { start: nextStart, end: nextEnd, direction: nextDirection };
}

function applyOtpSelection(input, start, end, direction) {
  if (start === null || end === null) {
    return;
  }
  try {
    input.setSelectionRange(start, end, direction ?? "none");
  } catch {
    // A detached or non-text input: nothing to select.
  }
}

/** The slot under a pointer position (input-otp maps the click through its character layout). */
function otpSlotIndexAt(input, x, y) {
  const slots = otpSlots(input);
  let index = -1;
  let distance = Infinity;
  slots.forEach((slot, position) => {
    const rect = slot.getBoundingClientRect();
    const deltaX = x - (rect.left + rect.width / 2);
    const deltaY = y - (rect.top + rect.height / 2);
    const next = deltaX * deltaX + deltaY * deltaY;
    if (next < distance) {
      distance = next;
      index = position;
    }
  });
  return index;
}

/**
 * OTP selection bridge: keeps the real input's caret on a slot, reports the range to .NET (the
 * slots paint `data-active` and the fake caret), and restores the range once Blazor has written the
 * value back.
 */
export function bindInputOtp(input, dotnet) {
  if (!input) {
    return;
  }

  let state = otpBindings.get(input);
  if (state) {
    state.dotnet = dotnet;
    return;
  }

  state = { dotnet, start: null, end: null, direction: null, pointer: null };
  otpBindings.set(input, state);

  const report = (start, end, direction) => {
    state.start = start;
    state.end = end;
    state.direction = direction;
    if (start !== null && end !== null) {
      notifyDotNet(state, "SetSelection", start, end);
    }
  };

  const sync = (normalize) => {
    if (document.activeElement !== input) {
      report(null, null, null);
      return;
    }

    const previous = { start: state.start, end: state.end };
    const raw = {
      start: input.selectionStart,
      end: input.selectionEnd,
      direction: input.selectionDirection,
    };
    const next = normalize ? normalizeOtpSelection(input, previous) : raw;
    if (normalize && next.start !== null && (next.start !== raw.start || next.end !== raw.end)) {
      applyOtpSelection(input, next.start, next.end, next.direction);
    }
    report(next.start, next.end, next.direction);
  };

  const restore = () => {
    if (document.activeElement === input) {
      applyOtpSelection(input, state.start, state.end, state.direction);
    }
  };

  input.addEventListener("focus", () => {
    const max = input.maxLength > 0 ? input.maxLength : 0;
    const length = input.value.length;
    // input-otp selects the next empty slot, or the last character when the value is full.
    applyOtpSelection(input, Math.min(length, Math.max(0, max - 1)), length, "none");
    sync(false);
  });
  state.onSelectionChange = () => {
    if (!input.isConnected) {
      document.removeEventListener("selectionchange", state.onSelectionChange, true);
      return;
    }
    if (document.activeElement === input) {
      sync(true);
    }
  };
  document.addEventListener("selectionchange", state.onSelectionChange, true);
  input.addEventListener("input", () => {
    const markers = otpMaskMarkers(input);
    if (markers) {
      const normalized = otpNormalizeValue(input.value, markers, input.selectionEnd);
      if (normalized.value !== input.value) {
        input.value = normalized.value;
        applyOtpSelection(input, normalized.caret, normalized.caret, "none");
      }
    }
    sync(true);
    // Blazor writes the mirrored value after the event; re-apply the slot range once it landed.
    nextTick(restore);
    setTimeout(restore, 50);
  });
  input.addEventListener("keydown", (event) => {
    const markers = otpMaskMarkers(input);
    if (!markers || event.altKey || event.ctrlKey || event.metaKey) {
      return;
    }

    const start = input.selectionStart;
    const end = input.selectionEnd;
    if (start === null || end === null) {
      return;
    }

    if (event.key === "ArrowLeft" || event.key === "ArrowRight") {
      const backwards = event.key === "ArrowLeft";
      let target = start === end ? start + (backwards ? -1 : 1) : backwards ? start : end;
      target = Math.max(0, Math.min(markers.length, target));
      if (target < input.value.length) {
        // Inside the value the caret always covers a slot, like input-otp.
        applyOtpSelection(input, target, target + 1, backwards ? "backward" : "forward");
      } else {
        applyOtpSelection(input, target, target, "none");
      }
      event.preventDefault();
      sync(false);
      return;
    }

    if ((event.key === "Backspace" || event.key === "Delete") && start === end) {
      // The separators are paint-only, so a collapsed caret deletes the neighbouring logical
      // character directly instead of walking over a literal.
      const index = event.key === "Backspace" ? start - 1 : start;
      if (index < 0 || index >= input.value.length) {
        return;
      }

      event.preventDefault();
      const next = input.value.slice(0, index) + input.value.slice(index + 1);
      input.value = next;
      const caret = Math.min(index, next.length);
      applyOtpSelection(input, caret, caret, "none");
      sync(false);
      input.dispatchEvent(new Event("input", { bubbles: true }));
    }
  });
  input.addEventListener("pointerdown", (event) => {
    state.pointer = { x: event.clientX, y: event.clientY, pointerType: event.pointerType, button: event.button };
  });
  input.addEventListener("pointerup", (event) => {
    const pointer = state.pointer;
    state.pointer = null;
    if (!pointer || (pointer.pointerType === "mouse" && pointer.button !== 0)) {
      return;
    }
    const domIndex = otpSlotIndexAt(input, pointer.x, pointer.y);
    if (domIndex < 0) {
      return;
    }
    const map = otpIndexMap(input);
    const index = map && domIndex < map.length ? map[domIndex] : domIndex;
    // A click selects the slot's character; an empty trailing slot keeps the caret on that slot.
    if (index >= input.value.length) {
      applyOtpSelection(input, index, index, "none");
    } else {
      applyOtpSelection(input, index, index + 1, "none");
    }
    sync(false);
  });
  input.addEventListener("blur", () => report(null, null, null));
}

/**
 * Releases the binding of one OTP input: the `selectionchange` listener is the only one on
 * `document`, so every unmounted input would otherwise keep a listener (and the input) alive.
 * The listeners on the input itself die with the element. Safe for an unbound input.
 */
export function unbindInputOtp(input) {
  const state = input ? otpBindings.get(input) : null;
  if (!state) {
    return;
  }

  if (state.onSelectionChange) {
    document.removeEventListener("selectionchange", state.onSelectionChange, true);
    state.onSelectionChange = null;
  }

  state.dotnet = null;
  otpBindings.delete(input);
}

const navigationMenuListeners = new WeakMap();
const navigationMenuDismissals = new WeakMap();
const navigationMenuViewports = new WeakMap();
const navigationMenuIndicators = new WeakMap();

/** Focusable candidates of a navigation-menu content, mirroring Radix's `getTabbableCandidates`. */
function navigationMenuFocusables(root) {
  return focusables(root);
}

/** Binds the nav-wide keyboard and dismissal listeners once per root element. */
function bindNavigationMenu(root) {
  if (root.dataset.navigationMenuBound === "true") {
    return;
  }
  root.dataset.navigationMenuBound = "true";

  const onKeyDown = (event) => onNavigationMenuKeyDown(root, event);
  const onPointerDown = (event) => dismissNavigationMenu(root, event, "pointer");
  const onFocusOut = (event) => dismissNavigationMenu(root, event, "focus");

  root.addEventListener("keydown", onKeyDown);
  document.addEventListener("pointerdown", onPointerDown, true);
  document.addEventListener("focusout", onFocusOut, true);
  navigationMenuListeners.set(root, { onKeyDown, onPointerDown, onFocusOut });
}

/** Removes the listeners of a nav root that left the document. */
function unbindNavigationMenu(root) {
  const listeners = navigationMenuListeners.get(root);
  if (!listeners) {
    return;
  }

  root.removeEventListener("keydown", listeners.onKeyDown);
  document.removeEventListener("pointerdown", listeners.onPointerDown, true);
  document.removeEventListener("focusout", listeners.onFocusOut, true);
  navigationMenuListeners.delete(root);
  delete root.dataset.navigationMenuBound;
}

/**
 * Radix's focus-group and entry-key behaviour: arrow keys move focus between the triggers
 * (swapped for RTL), Home/End jump to the ends, and ArrowDown on an open trigger moves focus into
 * its content. Enter/Space have their native button click cancelled, so the component's own
 * keydown handler is the single toggle.
 */
function onNavigationMenuKeyDown(root, event) {
  const trigger =
    event.target instanceof Element
      ? event.target.closest('[data-slot="navigation-menu-trigger"]')
      : null;
  if (!trigger) {
    return;
  }

  if (event.key === "Enter" || event.key === " ") {
    event.preventDefault();
    return;
  }

  if (event.key === "ArrowDown") {
    if (trigger.getAttribute("aria-expanded") !== "true") {
      return;
    }

    const content = document.getElementById(trigger.getAttribute("aria-controls") ?? "");
    const candidates = content ? navigationMenuFocusables(content) : [];
    // Radix always consumes the entry key while the item is open, even when there is nothing to
    // focus (the key must not scroll the page).
    event.preventDefault();
    if (candidates.length > 0) {
      candidates[0].focus({ preventScroll: true });
    }
    return;
  }

  const triggers = Array.from(root.querySelectorAll('[data-slot="navigation-menu-trigger"]')).filter(
    (item) => !item.disabled,
  );
  const index = triggers.indexOf(trigger);
  if (index < 0) {
    return;
  }

  const rtl = getComputedStyle(root).direction === "rtl";
  let next;
  switch (event.key) {
    case "Home":
      next = 0;
      break;
    case "End":
      next = triggers.length - 1;
      break;
    case "ArrowRight":
      next = index + (rtl ? -1 : 1);
      break;
    case "ArrowLeft":
      next = index + (rtl ? 1 : -1);
      break;
    case "ArrowUp":
      next = index - 1;
      break;
    default:
      return;
  }

  if (next < 0 || next >= triggers.length || next === index) {
    return;
  }

  event.preventDefault();
  triggers[next].focus({ preventScroll: true });
}

/**
 * Dismisses the open item when a pointer goes down outside the trigger/viewport/content, or when
 * focus leaves the nav. The trigger's own click handler is the single writer of the open value
 * (Radix's `onItemSelect`); a programmatic click closes it without moving focus.
 */
function dismissNavigationMenu(root, event, kind) {
  if (!root.isConnected) {
    unbindNavigationMenu(root);
    return;
  }

  const trigger = root.querySelector('[data-slot="navigation-menu-trigger"][aria-expanded="true"]');
  if (!trigger) {
    return;
  }

  if (kind === "pointer") {
    const target = event.target;
    if (!(target instanceof Element)) {
      return;
    }
    // Radix excludes the triggers and the root viewport from the outside press.
    if (
      target.closest(
        '[data-slot="navigation-menu-trigger"],[data-slot="navigation-menu-viewport"],[data-slot="navigation-menu-content"]',
      )
    ) {
      return;
    }
  } else {
    const related = event.relatedTarget;
    if (related instanceof Node && root.contains(related)) {
      return;
    }
  }

  // A pointer press also moves focus, so `pointerdown` and `focusout` report the same gesture:
  // dismiss once per gesture and let Blazor's next render remove the expanded trigger.
  const now = Date.now();
  const state = navigationMenuDismissals.get(root) ?? { at: 0 };
  if (now - state.at < 100) {
    return;
  }
  state.at = now;
  navigationMenuDismissals.set(root, state);
  trigger.click();
}

/** Sizes the viewport to the active content, keeping the last size while the viewport closes. */
function syncNavigationMenuViewport(viewport, content) {
  if (!viewport) {
    return;
  }

  let state = navigationMenuViewports.get(viewport);
  if (!state) {
    state = { content: null, observer: null };
    navigationMenuViewports.set(viewport, state);
  }

  const measure = () => {
    if (!content || !content.isConnected) {
      return;
    }
    // offsetWidth/offsetHeight are layout sizes: they ignore the enter animation's scale, so the
    // viewport does not resize while the content scales in (Radix measures the same way).
    viewport.style.setProperty("--radix-navigation-menu-viewport-width", `${content.offsetWidth}px`);
    viewport.style.setProperty("--radix-navigation-menu-viewport-height", `${content.offsetHeight}px`);
  };

  if (state.content !== content) {
    state.observer?.disconnect();
    state.observer = null;
    state.content = content;
    if (content && typeof ResizeObserver !== "undefined") {
      let frame = 0;
      state.observer = new ResizeObserver(() => {
        cancelAnimationFrame(frame);
        frame = requestAnimationFrame(measure);
      });
      state.observer.observe(content);
    }
  }

  measure();
}

/** Positions the indicator under the active trigger, like Radix's `NavigationMenuIndicatorImpl`. */
function positionNavigationMenuIndicator(indicator, trigger) {
  if (!indicator || !trigger) {
    return;
  }

  const parent = indicator.offsetParent ?? indicator.parentElement;
  if (!parent) {
    return;
  }

  // `left`/`width` are measured against the offsetParent's padding box; Radix does the same with
  // offsetLeft/offsetTop on the trigger, which may live in the list's position:relative track.
  const target = trigger.getBoundingClientRect();
  const box = parent.getBoundingClientRect();
  const x = target.left - (box.left + parent.clientLeft);
  const y = target.top - (box.top + parent.clientTop);
  const horizontal = indicator.getAttribute("data-orientation") !== "vertical";

  indicator.style.position = "absolute";
  if (horizontal) {
    indicator.style.left = "0px";
    indicator.style.width = `${trigger.offsetWidth}px`;
    indicator.style.transform = `translateX(${x}px)`;
    indicator.style.setProperty("--radix-navigation-menu-indicator-translate-x", `${x}px`);
  } else {
    indicator.style.top = "0px";
    indicator.style.height = `${trigger.offsetHeight}px`;
    indicator.style.transform = `translateY(${y}px)`;
    indicator.style.setProperty("--radix-navigation-menu-indicator-translate-y", `${y}px`);
  }
}

/** Observes the active trigger's size and the track layout so the indicator follows resizes. */
function observeNavigationMenuIndicator(root, indicator, trigger) {
  if (!indicator) {
    return;
  }

  const track = root.querySelector('[data-slot="navigation-menu-list"]')?.parentElement ?? root;
  let state = navigationMenuIndicators.get(root);
  if (!state) {
    state = { indicator: null, trigger: null, track: null, observer: null };
    navigationMenuIndicators.set(root, state);
  }

  if (state.indicator !== indicator || state.trigger !== trigger || state.track !== track) {
    state.observer?.disconnect();
    state.observer = null;
    state.indicator = indicator;
    state.trigger = trigger;
    state.track = track;
    if (typeof ResizeObserver !== "undefined") {
      let frame = 0;
      state.observer = new ResizeObserver(() => {
        cancelAnimationFrame(frame);
        frame = requestAnimationFrame(() => positionNavigationMenuIndicator(indicator, trigger));
      });
      state.observer.observe(track);
      if (trigger) {
        state.observer.observe(trigger);
      }
    }
  }

  positionNavigationMenuIndicator(indicator, trigger);
}

/**
 * Navigation-menu helper: sizes the viewport from the active content (`offsetWidth`/`offsetHeight`)
 * and positions the indicator under the active trigger, both with a `ResizeObserver` so resizes are
 * followed. `viewport`, `content`, `indicator` and `trigger` are elements the component knows about;
 * anything omitted is looked up inside the nav, and a missing part is a no-op.
 */
export function syncNavigationMenu(viewport, content, indicator, trigger) {
  const anchor = viewport ?? indicator ?? trigger;
  const root = anchor?.closest?.('[data-slot="navigation-menu"]') ?? null;
  if (!root) {
    return;
  }

  bindNavigationMenu(root);

  const expandedTrigger = root.querySelector(
    '[data-slot="navigation-menu-trigger"][aria-expanded="true"]',
  );
  // A trigger passed by the caller (e.g. the bind-only call from a trigger's first render) only
  // counts as active while it is actually expanded.
  const activeTrigger =
    trigger && trigger.getAttribute?.("aria-expanded") === "true" ? trigger : expandedTrigger;
  const activeIndicator = indicator ?? root.querySelector('[data-slot="navigation-menu-indicator"]');
  const activeContent =
    content ??
    viewport?.querySelector('[data-slot="navigation-menu-content"][data-state="open"]') ??
    viewport?.querySelector('[data-slot="navigation-menu-content"]') ??
    null;

  syncNavigationMenuViewport(viewport, activeContent);
  observeNavigationMenuIndicator(root, activeIndicator, activeTrigger);
}

/**
 * Moves DOM focus to the calendar day button for an ISO date (`yyyy-MM-dd`). The calendar keeps a
 * roving tabindex, but focus does not follow a re-render by itself: without this the next Enter
 * would activate the day the user just left.
 */
export function focusCalendarDay(root, date) {
  const button = root?.querySelector?.(`[data-date="${date}"]`);
  button?.focus?.({ preventScroll: true });
}
