// DB.Blazor.ShadcnUI - Tabs overflow measurement and pointer reordering.
//
// The component cannot measure a browser list or follow a pointer without a round-trip, so this
// module owns both pieces of DOM work:
//
// * Overflow: when `OverflowMode=More` and no `MaxVisibleTabs` fallback is set, measure the natural
//   trigger widths, write `data-overflow` on the root/list and report the hidden display indices
//   through `DotNet.invokeMethodAsync("OnOverflowChangedAsync", hiddenIndices)`.
// * Reorder: drag a trigger with the pointer and report the final display indices through
//   `DotNet.invokeMethodAsync("OnReorderAsync", oldIndex, newIndex)`. .NET applies the order and
//   keeps the selection; the keyboard path (Alt+Arrow) lives in TabsTrigger.
//
// There is no global namespace and no dependency: the file is an ES module.

const bindings = new WeakMap();

const ROOT_SELECTOR = '[data-slot="tabs"]';
const LIST_SELECTOR = '[data-slot="tabs-list"]';
const TRIGGER_SELECTOR = '[data-slot="tabs-trigger"]';
const CLOSE_SELECTOR = '[data-slot="tabs-close"]';
const MORE_SELECTOR = '[data-slot="tabs-more"]';

function listOf(root) {
  return root?.querySelector?.(LIST_SELECTOR) ?? null;
}

function orderOf(element) {
  const order = Number(element?.getAttribute?.("data-order"));
  return Number.isFinite(order) ? order : 0;
}

function orderedTriggers(root) {
  const list = listOf(root);
  if (!list) {
    return [];
  }

  return Array.from(list.querySelectorAll(TRIGGER_SELECTOR))
    .sort((left, right) => orderOf(left) - orderOf(right));
}

function sameIndices(left, right) {
  if (left.length !== right.length) {
    return false;
  }

  return left.every((value, index) => value === right[index]);
}

function notify(dotnet, method, ...args) {
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function") {
    return;
  }

  try {
    const result = dotnet.invokeMethodAsync(method, ...args);
    // A dropped drag after the circuit is gone is not an error worth surfacing.
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

function setOverflowMarker(root, hidden) {
  const value = hidden.length > 0 ? "more" : "none";
  root?.setAttribute?.("data-overflow", value);
  listOf(root)?.setAttribute?.("data-overflow", value);
}

/**
 * Measures the natural width of every trigger and returns the display indices that do not fit.
 * The list's flex sizing is temporarily neutralized so the result does not depend on the current
 * overflow state. Call this only for `OverflowMode=More` without `MaxVisibleTabs`.
 *
 * @param {Element} root the `data-slot="tabs"` element.
 * @returns {number[]} hidden display indices, in ascending order.
 */
export function measureTabs(root) {
  const list = listOf(root);
  if (!list || list.clientWidth <= 0) {
    return [];
  }

  const triggers = orderedTriggers(root);
  if (triggers.length === 0) {
    return [];
  }

  const saved = triggers.map((trigger) => ({
    trigger,
    flex: trigger.style.flex,
    display: trigger.style.display,
    hidden: trigger.hidden,
    hiddenClass: trigger.classList.contains("hidden"),
  }));

  try {
    for (const entry of saved) {
      entry.trigger.style.flex = "0 0 auto";
      entry.trigger.style.display = "";
      entry.trigger.classList.remove("hidden");
      entry.trigger.hidden = false;
    }

    const listStyle = getComputedStyle(list);
    const gap = Number.parseFloat(listStyle.columnGap || listStyle.gap) || 0;
    const available = list.clientWidth;
    const more = list.querySelector(MORE_SELECTOR);
    const moreWidth = more ? more.getBoundingClientRect().width : 32;
    const widths = triggers.map((trigger) => trigger.getBoundingClientRect().width);
    const total = widths.reduce((sum, width, index) => sum + width + (index > 0 ? gap : 0), 0);

    if (total <= available) {
      return [];
    }

    const reserve = Math.max(moreWidth, 24) + gap;
    let used = 0;
    let visible = 0;

    for (const width of widths) {
      const next = used + width + (visible > 0 ? gap : 0);
      if (next + reserve > available) {
        break;
      }

      used = next;
      visible += 1;
    }

    visible = Math.max(1, visible);

    // The selected tab is never hidden; the "More" menu would otherwise hold the active tab.
    const activeIndex = triggers.findIndex((trigger) => trigger.getAttribute("aria-selected") === "true");
    if (activeIndex >= visible) {
      visible = Math.min(triggers.length, activeIndex + 1);
    }

    if (visible >= triggers.length) {
      return [];
    }

    return triggers.slice(visible).map((trigger) => orderOf(trigger));
  } finally {
    for (const entry of saved) {
      entry.trigger.style.flex = entry.flex;
      entry.trigger.style.display = entry.display;
      entry.trigger.hidden = entry.hidden;
      if (entry.hiddenClass) {
        entry.trigger.classList.add("hidden");
      }
    }
  }
}

/**
 * Binds one tab set. Calling it again re-binds from scratch.
 *
 * @param {Element} root the `data-slot="tabs"` element.
 * @param {object} dotnet the `DotNetObjectReference` of the `Tabs` component.
 * @param {object} options `{ reorderable, overflowMode, maxVisibleTabs, orientation }`.
 */
export function bindTabs(root, dotnet, options = {}) {
  if (!root || typeof root.addEventListener !== "function") {
    return;
  }

  unbindTabs(root);

  const list = listOf(root);
  const reorderable = options.reorderable === true;
  const measureOverflow = options.overflowMode === "more"
    && (options.maxVisibleTabs === null || options.maxVisibleTabs === undefined);
  const horizontal = options.orientation !== "vertical";
  let hidden = [];
  let frame = 0;
  let drag = null;
  let suppressClick = false;

  const scheduleMeasure = () => {
    if (!measureOverflow) {
      return;
    }

    if (typeof requestAnimationFrame !== "function") {
      applyMeasure();
      return;
    }

    if (frame) {
      cancelAnimationFrame?.(frame);
    }

    frame = requestAnimationFrame(() => {
      frame = 0;
      applyMeasure();
    });
  };

  const applyMeasure = () => {
    const next = measureTabs(root);
    setOverflowMarker(root, next);
    if (!sameIndices(hidden, next)) {
      hidden = next;
      notify(dotnet, "OnOverflowChangedAsync", next);
    }
  };

  const onPointerDown = (event) => {
    if (!reorderable || (event.button !== undefined && event.button !== 0)) {
      return;
    }

    const target = event.target;
    if (typeof target?.closest !== "function" || target.closest(CLOSE_SELECTOR)) {
      return;
    }

    const trigger = target.closest(TRIGGER_SELECTOR);
    if (!trigger || trigger.getAttribute("aria-hidden") === "true" || trigger.disabled) {
      return;
    }

    drag = {
      trigger,
      pointerId: event.pointerId,
      startX: event.clientX,
      startY: event.clientY,
      oldIndex: orderOf(trigger),
      newIndex: orderOf(trigger),
      started: false,
    };

    trigger.setPointerCapture?.(event.pointerId);
  };

  const onPointerMove = (event) => {
    if (!drag || (event.pointerId !== undefined && event.pointerId !== drag.pointerId)) {
      return;
    }

    const deltaX = event.clientX - drag.startX;
    const deltaY = event.clientY - drag.startY;
    const distance = Math.abs(horizontal ? deltaX : deltaY);
    if (!drag.started && distance < 6) {
      return;
    }

    drag.started = true;
    event.preventDefault();

    drag.trigger.style.position = "relative";
    drag.trigger.style.zIndex = "30";
    drag.trigger.style.transform = horizontal
      ? `translateX(${deltaX}px)`
      : `translateY(${deltaY}px)`;
    drag.trigger.dataset.dragging = "true";
    root.dataset.dragging = "true";

    const pointer = horizontal ? event.clientX : event.clientY;
    const others = orderedTriggers(root).filter((trigger) => trigger !== drag.trigger);
    const visibleOthers = others.filter((trigger) => trigger.getAttribute("aria-hidden") !== "true");
    const before = visibleOthers.find((other) => {
      const rect = other.getBoundingClientRect();
      const midpoint = horizontal ? rect.left + (rect.width / 2) : rect.top + (rect.height / 2);
      return pointer < midpoint;
    });

    if (before) {
      const beforeIndex = orderOf(before);
      drag.newIndex = beforeIndex > drag.oldIndex ? beforeIndex - 1 : beforeIndex;
    } else {
      drag.newIndex = others.length;
    }

    drag.newIndex = Math.max(0, Math.min(drag.newIndex, others.length));
    for (const other of others) {
      other.removeAttribute?.("data-drop-target");
    }

    const targetTrigger = (before ?? visibleOthers[visibleOthers.length - 1]) ?? others[others.length - 1];
    targetTrigger?.setAttribute?.("data-drop-target", "true");
  };

  const resetDrag = () => {
    if (!drag) {
      return;
    }

    const { trigger, pointerId } = drag;
    trigger.style.position = "";
    trigger.style.zIndex = "";
    trigger.style.transform = "";
    delete trigger.dataset.dragging;
    delete root.dataset.dragging;
    trigger.removeAttribute?.("data-drop-target");
    for (const other of orderedTriggers(root)) {
      other.removeAttribute?.("data-drop-target");
    }

    if (trigger.hasPointerCapture?.(pointerId)) {
      trigger.releasePointerCapture?.(pointerId);
    }

    drag = null;
  };

  const finishPointer = (event) => {
    if (!drag) {
      return;
    }

    const { started, oldIndex, newIndex } = drag;
    resetDrag();

    if (!started) {
      return;
    }

    event.preventDefault();
    suppressClick = true;
    window.setTimeout?.(() => {
      suppressClick = false;
    }, 0);
    notify(dotnet, "OnReorderAsync", oldIndex, newIndex);
    scheduleMeasure();
  };

  const cancelPointer = () => {
    if (!drag) {
      return;
    }

    resetDrag();
  };

  const onClickCapture = (event) => {
    if (!suppressClick) {
      return;
    }

    event.preventDefault();
    event.stopPropagation();
    suppressClick = false;
  };

  const target = list ?? root;
  target.addEventListener("pointerdown", onPointerDown);
  target.addEventListener("pointermove", onPointerMove);
  target.addEventListener("pointerup", finishPointer);
  target.addEventListener("pointercancel", cancelPointer);
  target.addEventListener("click", onClickCapture, true);
  window.addEventListener?.("resize", scheduleMeasure);

  let observer = null;
  if (measureOverflow && typeof ResizeObserver === "function" && list) {
    observer = new ResizeObserver(scheduleMeasure);
    observer.observe(list);
    observer.observe(root);
  }

  bindings.set(root, {
    target,
    onPointerDown,
    onPointerMove,
    finishPointer,
    cancelPointer,
    onClickCapture,
    scheduleMeasure,
    observer,
  });

  scheduleMeasure();
}

/**
 * Removes the listeners and any in-flight drag of a tab set. Safe to call for an element that was
 * never bound.
 *
 * @param {Element} root the `data-slot="tabs"` element.
 */
export function unbindTabs(root) {
  const binding = root ? bindings.get(root) : null;
  if (!binding) {
    return;
  }

  const { target } = binding;
  target.removeEventListener("pointerdown", binding.onPointerDown);
  target.removeEventListener("pointermove", binding.onPointerMove);
  target.removeEventListener("pointerup", binding.finishPointer);
  target.removeEventListener("pointercancel", binding.cancelPointer);
  target.removeEventListener("click", binding.onClickCapture, true);
  window.removeEventListener?.("resize", binding.scheduleMeasure);
  binding.observer?.disconnect?.();

  for (const trigger of root.querySelectorAll(TRIGGER_SELECTOR)) {
    trigger.style.position = "";
    trigger.style.zIndex = "";
    trigger.style.transform = "";
    delete trigger.dataset.dragging;
    trigger.removeAttribute("data-drop-target");
  }

  delete root.dataset.dragging;
  bindings.delete(root);
}

/** The root selector, exported so tests and hosts do not duplicate the string. */
export const TABS_ROOT_SELECTOR = ROOT_SELECTOR;
