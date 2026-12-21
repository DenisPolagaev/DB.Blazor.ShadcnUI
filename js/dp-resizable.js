// DB.Blazor.ShadcnUI — pointer resizing for the Resizable family.
//
// `react-resizable-panels` has no Blazor equivalent, so the family ships this one small module
// instead. It owns the single behaviour a component model cannot express: a live pointer drag.
// The drag writes `flex-grow` straight onto the panels (no .NET round-trip per frame) and reports
// the final percentages once, on pointerup, through
// `DotNet.invokeMethodAsync("OnResize", groupId, sizes)`.
//
// The layout is the same one the React library uses: the group is a flex container, every panel
// is `flex-grow: <percent>; flex-basis: 0`, so nothing is measured in pixels and the group stays
// responsive. There is no global namespace and no dependency: the file is an ES module.

// Weak on purpose: the key is a DOM element, and a group whose `unbindResizableGroup` call never
// arrived (a closed circuit) must still be collectable.
const bindings = new WeakMap();

const PANEL_SLOT = "resizable-panel";
const HANDLE_SLOT = "resizable-handle";
const HANDLE_SELECTOR = '[data-slot="resizable-handle"], [role="separator"], .cn-resizable-handle';

function directChildren(root, matches) {
  if (!root || !root.children) {
    return [];
  }

  const result = [];
  for (let index = 0; index < root.children.length; index += 1) {
    const child = root.children[index];
    if (matches(child)) {
      result.push(child);
    }
  }
  return result;
}

function panelsOf(root) {
  return directChildren(
    root,
    (el) => el.getAttribute("data-slot") === PANEL_SLOT || el.hasAttribute("data-panel-id"),
  );
}

function handlesOf(root) {
  return directChildren(
    root,
    (el) =>
      el.getAttribute("data-slot") === HANDLE_SLOT ||
      el.getAttribute("role") === "separator" ||
      el.classList.contains("cn-resizable-handle"),
  );
}

function toNumber(value) {
  const parsed = Number.parseFloat(value);
  return Number.isFinite(parsed) ? parsed : null;
}

function clamp(value, min, max) {
  return Math.min(max, Math.max(min, value));
}

function round(value) {
  return Math.round(value * 1000) / 1000;
}

/**
 * The bounds of one panel, as sent by .NET: `min`/`max` are the hard percentages and
 * `collapsedSize` is where a collapsible panel snaps once the drag passes `min`.
 */
function boundsOf(limit) {
  const min = Number.isFinite(limit?.min) ? Math.max(0, limit.min) : 0;
  const max = Number.isFinite(limit?.max) ? Math.max(min, limit.max) : 100;
  const collapsedSize = Number.isFinite(limit?.collapsedSize) ? limit.collapsedSize : 0;

  return {
    min,
    max,
    collapsed: clamp(collapsedSize, 0, min),
    collapsible: limit?.collapsible === true,
  };
}

/** Clamps a percentage to a panel's bounds; a collapsible panel collapses below `min`. */
function clampForDrag(bounds, value) {
  if (bounds.collapsible && value < bounds.min) {
    return bounds.collapsed;
  }
  return clamp(value, bounds.min, bounds.max);
}

/**
 * Moves the divider between panel `index` and `index + 1` by `delta` percentage points of the
 * group. The pair keeps its combined size, so the two panels stay complementary: the neighbour
 * absorbs whatever the dragged side gives up (or takes back what it loses).
 */
function resizePair(sizes, index, delta, limits) {
  const total = sizes[index] + sizes[index + 1];
  if (!(total > 0)) {
    return null;
  }

  const first = boundsOf(limits?.[index]);
  const second = boundsOf(limits?.[index + 1]);

  let firstSize = clampForDrag(first, sizes[index] + delta);
  let secondSize = clampForDrag(second, total - firstSize);
  firstSize = clampForDrag(first, total - secondSize);
  secondSize = Math.max(0, total - firstSize);

  return [firstSize, secondSize];
}

function readSizes(panels, fallback) {
  const equal = panels.length > 0 ? 100 / panels.length : 100;

  return panels.map((panel, index) => {
    const inline = toNumber(panel.style?.flexGrow);
    if (inline !== null) {
      return inline;
    }

    const provided = Array.isArray(fallback) ? toNumber(fallback[index]) : null;
    return provided ?? equal;
  });
}

function initialSizes(panels, fallback) {
  if (Array.isArray(fallback) && fallback.length === panels.length) {
    const values = fallback.map((value) => toNumber(value));
    if (values.every((value) => value !== null)) {
      return values;
    }
  }

  return readSizes(panels, fallback);
}

function applySizes(panels, sizes) {
  panels.forEach((panel, index) => {
    const size = sizes[index];
    if (typeof size !== "number" || !Number.isFinite(size)) {
      return;
    }

    panel.style.flexGrow = String(round(size));
    panel.style.flexBasis = "0";
  });
}

function syncHandle(handle, limit, size) {
  if (!handle) {
    return;
  }

  const min = Number.isFinite(limit?.min) ? Math.max(0, limit.min) : 0;
  const max = Number.isFinite(limit?.max) ? Math.max(min, limit.max) : 100;

  handle.setAttribute("aria-valuemin", String(Math.round(min)));
  handle.setAttribute("aria-valuemax", String(Math.round(max)));
  handle.setAttribute("aria-valuenow", String(Math.round(size)));
}

function syncHandles(handles, limits, sizes) {
  handles.forEach((handle, index) => {
    if (index >= sizes.length - 1) {
      return;
    }
    syncHandle(handle, limits?.[index], sizes[index]);
  });
}

function isRtl(element) {
  if (typeof window === "undefined" || typeof window.getComputedStyle !== "function") {
    return false;
  }

  return window.getComputedStyle(element).direction === "rtl";
}

function notify(dotnet, groupId, sizes) {
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function") {
    return;
  }

  try {
    const result = dotnet.invokeMethodAsync("OnResize", groupId, sizes.map(round));
    // The circuit may be gone by the time the drag ends; that is not an error worth surfacing.
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

/**
 * Binds one panel group: applies the effective sizes, keeps the separators' ARIA values in sync
 * and attaches the pointer drag. Calling it twice re-binds from scratch.
 *
 * @param {Element} element the group element.
 * @param {object} dotnet the `DotNetObjectReference` of the `ResizablePanelGroup`.
 * @param {object} options `{ groupId, orientation, panels: [{ id, min, max, collapsible,
 *   collapsedSize }], defaultSizes: number[] }`.
 */
export function bindResizableGroup(element, dotnet, options = {}) {
  if (!element || typeof element.addEventListener !== "function") {
    return;
  }

  unbindResizableGroup(element);

  const orientation = options.orientation === "vertical" ? "vertical" : "horizontal";
  const groupId = typeof options.groupId === "string" ? options.groupId : "";
  const limits = Array.isArray(options.panels) ? options.panels : [];
  const defaults = Array.isArray(options.defaultSizes) ? options.defaultSizes : [];

  const panels = panelsOf(element);
  const handles = handlesOf(element);

  // Nothing to size: an empty group, or a group whose panels are not rendered yet.
  if (panels.length === 0) {
    return;
  }

  let sizes = initialSizes(panels, defaults);
  let drag = null;
  let frame = 0;
  let pendingPosition = null;

  const pointerPosition = (event) => (orientation === "horizontal" ? event.clientX : event.clientY);
  const extentOf = (rect) => (orientation === "horizontal" ? rect.width : rect.height);

  const onPointerDown = (event) => {
    if (event.button !== undefined && event.button !== 0) {
      return;
    }

    const target = event.target;
    const handle = typeof target?.closest === "function" ? target.closest(HANDLE_SELECTOR) : null;
    if (!handle || handle.parentElement !== element) {
      return;
    }

    const index = handles.indexOf(handle);
    if (index < 0 || index >= panels.length - 1) {
      return;
    }

    if (handle.getAttribute("aria-disabled") === "true" || handle.dataset?.disabled === "true") {
      return;
    }

    const rect = element.getBoundingClientRect();
    if (!(extentOf(rect) > 0)) {
      // A hidden or zero-size group cannot compute a delta; do not start a drag.
      return;
    }

    event.preventDefault();
    sizes = readSizes(panels, sizes);
    drag = {
      index,
      handle,
      start: pointerPosition(event),
      rect,
      startSizes: sizes.slice(),
      work: sizes.slice(),
      pointerId: event.pointerId,
    };
    element.addEventListener("pointermove", onPointerMove);

    handle.setPointerCapture?.(event.pointerId);
    handle.dataset.resizing = "true";
    element.dataset.resizing = "true";
  };

  const applyPendingMove = () => {
    frame = 0;
    if (!drag || pendingPosition === null) {
      return;
    }

    const position = pendingPosition;
    pendingPosition = null;
    const extent = extentOf(drag.rect);
    if (!(extent > 0)) {
      return;
    }

    let delta = position - drag.start;
    if (orientation === "horizontal" && isRtl(element)) {
      delta = -delta;
    }

    const pair = resizePair(drag.startSizes, drag.index, (delta / extent) * 100, limits);
    if (!pair) {
      return;
    }

    const work = drag.work;
    work[drag.index] = pair[0];
    work[drag.index + 1] = pair[1];
    sizes = work;

    applySizes(panels, work);
    syncHandle(drag.handle, limits?.[drag.index], work[drag.index]);
  };

  const onPointerMove = (event) => {
    if (!drag || (event.pointerId !== undefined && event.pointerId !== drag.pointerId)) {
      return;
    }

    event.preventDefault();
    pendingPosition = pointerPosition(event);
    if (typeof requestAnimationFrame !== "function") {
      applyPendingMove();
      return;
    }

    if (!frame) {
      frame = requestAnimationFrame(applyPendingMove);
    }
  };

  const flushPendingMove = () => {
    if (frame && typeof cancelAnimationFrame === "function") {
      cancelAnimationFrame(frame);
      frame = 0;
    }

    if (pendingPosition !== null) {
      applyPendingMove();
    }
  };

  const cancelPendingMove = () => {
    if (frame && typeof cancelAnimationFrame === "function") {
      cancelAnimationFrame(frame);
      frame = 0;
    }

    pendingPosition = null;
  };

  const finishDrag = (event) => {
    if (!drag) {
      return;
    }

    flushPendingMove();
    const { handle } = drag;
    drag = null;
    element.removeEventListener("pointermove", onPointerMove);

    if (handle.hasPointerCapture?.(event.pointerId)) {
      handle.releasePointerCapture?.(event.pointerId);
    }
    delete handle.dataset.resizing;
    delete element.dataset.resizing;

    applySizes(panels, sizes);
    syncHandles(handles, limits, sizes);
    notify(dotnet, groupId, sizes);
  };

  handles.forEach((handle) => {
    handle.style.touchAction = "none";
    handle.style.cursor = orientation === "horizontal" ? "col-resize" : "row-resize";
  });

  // The resize keys are handled in .NET; preventing their default here keeps the page from
  // scrolling under a focused separator. Only the handle itself counts, so a control placed in
  // the handle's content keeps its own keyboard behaviour.
  const handledKeys =
    orientation === "horizontal"
      ? new Set(["ArrowLeft", "ArrowRight", "Home", "End", "Enter", " "])
      : new Set(["ArrowUp", "ArrowDown", "Home", "End", "Enter", " "]);

  const onKeyDown = (event) => {
    const target = event.target;
    const handle = typeof target?.closest === "function" ? target.closest(HANDLE_SELECTOR) : null;
    if (!handle || handle !== target || handle.parentElement !== element) {
      return;
    }

    if (handle.getAttribute("aria-disabled") === "true" || !handledKeys.has(event.key)) {
      return;
    }

    event.preventDefault();
  };

  applySizes(panels, sizes);
  syncHandles(handles, limits, sizes);

  element.addEventListener("pointerdown", onPointerDown);
  element.addEventListener("pointerup", finishDrag);
  element.addEventListener("pointercancel", finishDrag);
  element.addEventListener("keydown", onKeyDown);

  bindings.set(element, { onPointerDown, onPointerMove, finishDrag, onKeyDown, handles, cancelPendingMove });
}

/**
 * Removes the pointer drag of a group and the inline `touch-action`/`cursor` it added. Safe to
 * call for an element that was never bound.
 *
 * @param {Element} element the group element.
 */
export function unbindResizableGroup(element) {
  const binding = element ? bindings.get(element) : null;
  if (!binding) {
    return;
  }

  binding.cancelPendingMove?.();
  element.removeEventListener("pointerdown", binding.onPointerDown);
  element.removeEventListener("pointermove", binding.onPointerMove);
  element.removeEventListener("pointerup", binding.finishDrag);
  element.removeEventListener("pointercancel", binding.finishDrag);
  element.removeEventListener("keydown", binding.onKeyDown);

  binding.handles.forEach((handle) => {
    handle.style.touchAction = "";
    handle.style.cursor = "";
    delete handle.dataset.resizing;
  });
  delete element.dataset.resizing;

  bindings.delete(element);
}
