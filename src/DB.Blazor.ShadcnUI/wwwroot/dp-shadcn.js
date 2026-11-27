// DB.Blazor.ShadcnUI — the only JavaScript the components need.
//
// Everything else is CSS and Blazor. This module owns the four behaviours a component model
// without portals cannot express on its own:
//   1. modal dialogs   — focus trap, Escape, scroll lock, focus restore;
//   2. dismissable panels (popover / dropdown menu) — outside click, Escape, menu key navigation;
//   3. floating placement — fixed positioning with flip + viewport clamping, `data-side`
//      for the slide-in animations, and the `--radix-*-transform-origin` variable the shadcn
//      class list consumes;
//   4. scroll locking shared by every open modal.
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

  if (event.key === "Escape") {
    event.preventDefault();
    modal.dotnet?.invokeMethodAsync("DismissAsync");
    return;
  }

  if (event.key !== "Tab") {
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

/** Opens a modal panel: focus trap, Escape, scroll lock, focus restore on close. */
export function openModal(el, dotnet) {
  if (!el) {
    return;
  }

  modalStack.push({ el, dotnet, previous: document.activeElement });
  lockScroll();
  document.addEventListener("keydown", onModalKeyDown, true);
  requestAnimationFrame(() => focusFirst(el));
}

/** Closes a modal panel and restores focus to the element that opened it. `id` is the panel's DOM
 *  id: the element may already be gone by the time Blazor detaches it, so the stack is matched by
 *  id (or, without one, by the topmost entry). */
export function closeModal(id) {
  let index = typeof id === "string" ? modalStack.findIndex((entry) => entry.el.id === id) : -1;
  if (index < 0) {
    index = modalStack.length - 1;
  }
  if (index < 0) {
    return;
  }

  const [entry] = modalStack.splice(index, 1);
  if (modalStack.length === 0) {
    document.removeEventListener("keydown", onModalKeyDown, true);
    unlockScroll();
  }

  entry.previous?.focus?.({ preventScroll: true });
}

function triggerElement(triggerId) {
  const trigger = triggerId ? document.getElementById(triggerId) : null;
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

/**
 * Places a floating panel next to its trigger.
 * `originVar` is the CSS variable the shadcn class list reads (e.g.
 * `--radix-popover-content-transform-origin`), so `origin-(--radix-…)` keeps working.
 */
export function positionFloating(triggerId, panel, options = {}) {
  const anchor = triggerElement(triggerId);
  if (!anchor || !panel) {
    return;
  }

  const side = options.side ?? "bottom";
  const align = options.align ?? "center";
  const sideOffset = options.sideOffset ?? 4;
  const alignOffset = options.alignOffset ?? 0;
  const padding = 8;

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
  // offsetWidth/offsetHeight are layout sizes: they ignore the enter animation's scale, so the
  // placement is final on the first frame instead of jumping when the animation ends.
  const size = { width: panel.offsetWidth, height: panel.offsetHeight };

  let resolved = side;
  const spaceTop = rect.top;
  const spaceBottom = window.innerHeight - rect.bottom;
  const spaceLeft = rect.left;
  const spaceRight = window.innerWidth - rect.right;
  if (side === "bottom" && spaceBottom < size.height + sideOffset + padding && spaceTop > spaceBottom) {
    resolved = "top";
  } else if (side === "top" && spaceTop < size.height + sideOffset + padding && spaceBottom > spaceTop) {
    resolved = "bottom";
  } else if (side === "right" && spaceRight < size.width + sideOffset + padding && spaceLeft > spaceRight) {
    resolved = "left";
  } else if (side === "left" && spaceLeft < size.width + sideOffset + padding && spaceRight > spaceLeft) {
    resolved = "right";
  }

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

  left = Math.min(Math.max(padding, left), window.innerWidth - size.width - padding);
  top = Math.min(Math.max(padding, top), window.innerHeight - size.height - padding);

  panel.style.left = `${Math.round(left)}px`;
  panel.style.top = `${Math.round(top)}px`;
  panel.dataset.positioned = "true";
  panel.style.visibility = "";
  panel.dataset.side = resolved;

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
    panel.style.setProperty(options.availableHeightVar, `${Math.max(0, window.innerHeight - top - padding)}px`);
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
  const anchor = triggerElement(triggerId);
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
 * Hover/focus behaviour for triggers that render a `display: contents` wrapper (tooltips and hover
 * cards): the wrapper has no box, so the listeners go on the control the consumer passed.
 */
export function bindHoverTrigger(el, dotnet) {
  const target = el?.firstElementChild ?? el;
  if (!target || target.dataset.hoverTriggerBound === "true") {
    return;
  }
  target.dataset.hoverTriggerBound = "true";

  target.addEventListener("pointerenter", () => dotnet?.invokeMethodAsync("RequestOpen"));
  target.addEventListener("pointerleave", () => dotnet?.invokeMethodAsync("RequestClose"));
  target.addEventListener("focusin", () => dotnet?.invokeMethodAsync("RequestOpen"));
  target.addEventListener("focusout", () => dotnet?.invokeMethodAsync("RequestClose"));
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
  for (const entry of Array.from(dismissables)) {
    if (entry.el.contains(event.target)) {
      continue;
    }

    const trigger = entry.triggerId ? document.getElementById(entry.triggerId) : null;
    if (trigger && trigger.contains(event.target)) {
      continue;
    }

    entry.dismissedByPointer = true;
    entry.dotnet?.invokeMethodAsync("DismissAsync");
  }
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

  const entries = Array.from(dismissables);
  const entry = entries[entries.length - 1];
  const panel = entry.el;

  if (event.key === "Escape") {
    event.preventDefault();
    entry.dotnet?.invokeMethodAsync("DismissAsync");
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
      next = index <= 0 ? items.length - 1 : index - 1;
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
        entry.dotnet?.invokeMethodAsync("DismissAsync");
        trigger?.focus({ preventScroll: true });
      }
      return;
    }
    default:
      return;
  }

  event.preventDefault();
  items[(next + items.length) % items.length]?.focus();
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
    reposition: () =>
      fixedPosition
        ? clampFixedPanel(el)
        : listbox
          ? positionSelect(options.triggerId, el, {
              itemAligned: options.itemAligned,
              align: options.align,
              sideOffset: options.sideOffset,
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
            }),
  };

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
  document.addEventListener("pointerdown", onDismissablePointerDown, true);
  document.addEventListener("keydown", onDismissableKeyDown, true);
  window.addEventListener("resize", entry.reposition);
  window.addEventListener("scroll", entry.reposition, true);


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
    if (options.focus === false) {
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

/** Closes a dismissable panel. Safe to call twice (Dispose + outside click can race). `id` matches
 *  the panel that may already have left the DOM. */
export function closeDismissable(id) {
  const matches = (entry) =>
    (typeof id === "string" && entry.el.id === id) || (id === undefined && dismissables.size > 0);

  const targets = Array.from(dismissables).filter(matches);
  if (typeof id === "string" && targets.length === 0) {
    return;
  }

  for (const entry of targets) {
    dismissables.delete(entry);
    window.removeEventListener("resize", entry.reposition);
    window.removeEventListener("scroll", entry.reposition, true);
    entry.resizeObserver?.disconnect();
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
    if (!entry.dismissedByPointer && entry.focus !== "none") {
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

  const onBreakpoint = () => {
    dotnet.invokeMethodAsync("SetMobileFromJs", window.innerWidth < breakpoint);
  };
  const onKeyDown = (event) => {
    if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === shortcut) {
      event.preventDefault();
      dotnet.invokeMethodAsync("ToggleSidebarFromJs");
    }
  };

  mql.addEventListener("change", onBreakpoint);
  window.addEventListener("keydown", onKeyDown);
  sidebarBindings.set(id, { mql, onBreakpoint, onKeyDown });
  onBreakpoint();
}

/** Removes the bindings of a SidebarProvider. Safe when nothing was bound. */
export function unbindSidebarProvider(id) {
  const binding = sidebarBindings.get(id);
  if (!binding) {
    return;
  }

  binding.mql.removeEventListener("change", binding.onBreakpoint);
  window.removeEventListener("keydown", binding.onKeyDown);
  sidebarBindings.delete(id);
}

/** Persists the desktop open state like the React provider. */
export function setSidebarCookie(value) {
  document.cookie = `sidebar_state=${value}; path=/; max-age=604800`;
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
