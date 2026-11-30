// DB.Blazor.ShadcnUI — text-selection tracking for the ActionBar family.
//
// DiceUI's action bar floats a toolbar over the current selection. The browser side owns the
// measurement: one listener set (selectionchange/mouseup/keyup/scroll) computes the selection
// rectangle with `Range.getBoundingClientRect()` and reports it to .NET once per changed selection.
// The toolbar's fixed coordinates are written here — never per mousemove and never through a .NET
// round-trip — and Escape/scroll/empty-selection dismissal is decided here too.
//
// The file is an ES module: no global namespace, no dependency, idempotent bind/unbind.

const bindings = new WeakMap();

const DEFAULT_MARGIN = 8;

function toNumber(value, fallback) {
  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : fallback;
}

function clamp(value, min, max) {
  if (max < min) {
    return min;
  }
  return Math.min(max, Math.max(min, value));
}

function resolveContainer(selector) {
  if (typeof selector !== "string" || selector.length === 0) {
    return null;
  }

  try {
    return document.querySelector(selector);
  } catch {
    return null;
  }
}

function notify(dotnet, method, ...args) {
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function") {
    return;
  }

  try {
    const result = dotnet.invokeMethodAsync(method, ...args);
    // The circuit may be gone by the time the selection changes; that is not an error worth surfacing.
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

function readOptions(options) {
  const value = options ?? {};
  return {
    offset: toNumber(value.offset, 8),
    hideOnScroll: value.hideOnScroll !== false,
    modal: value.modal === true,
    position: value.position === "bottom" ? "bottom" : "top",
    observeTextSelection: value.observeTextSelection !== false,
  };
}

/**
 * Places the fixed toolbar next to the reported selection rectangle. Flips to the other side when
 * the preferred side would leave the viewport and clamps the horizontal centre to the viewport.
 *
 * @param {Element} root the `data-slot="action-bar"` element.
 * @param {{x:number,y:number,width:number,height:number}} rect the selection rectangle.
 * @param {object} options the same options the binding received.
 */
export function positionActionBar(root, rect, options = {}) {
  if (!root || !rect || typeof root.getBoundingClientRect !== "function") {
    return;
  }

  const { offset, position } = readOptions(options);
  const bar = root.getBoundingClientRect();
  const width = bar.width || root.offsetWidth || 0;
  const height = bar.height || root.offsetHeight || 0;

  const selectionTop = toNumber(rect.y, 0);
  const selectionLeft = toNumber(rect.x, 0);
  const selectionWidth = toNumber(rect.width, 0);
  const selectionHeight = toNumber(rect.height, 0);
  const viewportWidth = window.innerWidth;
  const viewportHeight = window.innerHeight;

  let top;
  if (position === "bottom") {
    top = selectionTop + selectionHeight + offset;
    if (top + height > viewportHeight - DEFAULT_MARGIN) {
      top = selectionTop - height - offset;
    }
  } else {
    top = selectionTop - height - offset;
    if (top < DEFAULT_MARGIN) {
      top = selectionTop + selectionHeight + offset;
    }
  }

  top = clamp(top, DEFAULT_MARGIN, viewportHeight - height - DEFAULT_MARGIN);
  const left = clamp(
    selectionLeft + selectionWidth / 2 - width / 2,
    DEFAULT_MARGIN,
    viewportWidth - width - DEFAULT_MARGIN,
  );

  root.style.position = "fixed";
  root.style.left = `${Math.round(left)}px`;
  root.style.top = `${Math.round(top)}px`;
  root.style.bottom = "auto";
  root.style.transform = "none";
}

function selectionKey(text, rect) {
  return [
    text,
    Math.round(rect.x),
    Math.round(rect.y),
    Math.round(rect.width),
    Math.round(rect.height),
  ].join("|");
}

/**
 * Binds one action bar: listens for a text selection, reports it to .NET and positions the bar.
 *
 * @param {Element} root the `data-slot="action-bar"` element (may be replaced when it reopens).
 * @param {object} dotnet the `DotNetObjectReference` of the `ActionBar`.
 * @param {object} options `{ containerSelector, offset, hideOnScroll, modal, position,
 *   observeTextSelection }`.
 */
export function bindActionBar(root, dotnet, options = {}) {
  if (!root || typeof document === "undefined") {
    return;
  }

  unbindActionBar(root);

  const container = resolveContainer(options.containerSelector);
  const state = {
    dotnet,
    options: readOptions(options),
    container,
    root,
    visible: false,
    lastKey: null,
    suppressedKey: null,
    interactingAt: 0,
    frame: 0,
    prevFocus: document.activeElement instanceof HTMLElement ? document.activeElement : null,
  };

  const readSelection = () => {
    const selection = document.getSelection();
    if (!selection || selection.rangeCount === 0 || selection.isCollapsed) {
      return null;
    }

    const text = selection.toString().replace(/\s+/g, " ").trim();
    if (!text) {
      return null;
    }

    const range = selection.getRangeAt(0);
    if (container && !container.contains(range.commonAncestorContainer)) {
      return null;
    }

    const rect = range.getBoundingClientRect();
    if (!(rect.width > 0) && !(rect.height > 0)) {
      return null;
    }

    return {
      text,
      start: range.startOffset,
      end: range.endOffset,
      rect: {
        x: rect.x || rect.left,
        y: rect.y || rect.top,
        width: rect.width,
        height: rect.height,
      },
    };
  };

  const clear = () => {
    if (state.options.modal) {
      return;
    }

    if (!state.visible) {
      return;
    }

    state.visible = false;
    state.lastKey = null;
    notify(dotnet, "OnSelectionCleared");
  };

  const evaluate = () => {
    state.frame = 0;

    if (Date.now() - state.interactingAt < 400) {
      return;
    }

    const selection = readSelection();
    if (!selection) {
      clear();
      return;
    }

    const key = selectionKey(selection.text, selection.rect);
    if (key === state.lastKey) {
      return;
    }

    state.lastKey = key;
    if (key === state.suppressedKey) {
      return;
    }

    state.visible = true;
    const active = document.activeElement;
    if (active instanceof HTMLElement && !state.root.contains(active)) {
      state.prevFocus = active;
    }

    if (state.root.isConnected) {
      positionActionBar(state.root, selection.rect, state.options);
    }

    notify(
      dotnet,
      "OnSelectionChanged",
      selection.text,
      selection.start,
      selection.end,
      selection.rect.x,
      selection.rect.y,
      selection.rect.width,
      selection.rect.height,
    );
  };

  const schedule = () => {
    if (state.frame) {
      return;
    }

    // `selectionchange` fires before the range is final in some browsers; defer one frame.
    state.frame = requestAnimationFrame(() => {
      evaluate();
    });
  };

  const onSelectionChange = () => {
    if (Date.now() - state.interactingAt < 400) {
      return;
    }
    schedule();
  };

  const onScroll = () => {
    if (!state.options.hideOnScroll || state.options.modal || !state.visible) {
      return;
    }

    state.visible = false;
    state.lastKey = null;
    notify(dotnet, "OnSelectionCleared");
  };

  const onKeyDown = (event) => {
    if (event.key !== "Escape" || !state.visible) {
      return;
    }

    state.suppressedKey = state.lastKey;
    state.visible = false;
    notify(dotnet, "OnEscape");
  };

  const onRootMouseDown = () => {
    // Clicking a toolbar button collapses the selection in most browsers. Ignore that change for a
    // short window so the action still runs before the bar disappears.
    state.interactingAt = Date.now();
  };

  const interactionTarget = container ?? document;
  document.addEventListener("selectionchange", onSelectionChange);
  interactionTarget.addEventListener("mouseup", schedule);
  interactionTarget.addEventListener("keyup", schedule);
  document.addEventListener("scroll", onScroll, true);
  document.addEventListener("keydown", onKeyDown);
  root.addEventListener("mousedown", onRootMouseDown);

  bindings.set(root, {
    state,
    schedule,
    onSelectionChange,
    onScroll,
    onKeyDown,
    onRootMouseDown,
    interactionTarget,
  });

  if (state.options.observeTextSelection) {
    schedule();
  }
}

/**
 * Hides the bar in the DOM and, when it owned focus, returns focus to the element that was focused
 * before the selection. Idempotent; also used when .NET closes the bar.
 *
 * @param {Element} root the bound element.
 * @param {boolean} restoreFocus whether to return focus out of the toolbar.
 */
export function hideActionBar(root, restoreFocus = true) {
  const binding = root ? bindings.get(root) : null;
  if (!binding) {
    return;
  }

  const { state } = binding;
  state.visible = false;
  state.lastKey = null;

  if (
    restoreFocus &&
    root.contains(document.activeElement) &&
    state.prevFocus &&
    state.prevFocus.isConnected &&
    typeof state.prevFocus.focus === "function"
  ) {
    state.prevFocus.focus({ preventScroll: true });
  }
}

/**
 * Removes every listener of an action bar. Safe to call for an element that was never bound.
 *
 * @param {Element} root the bound element.
 */
export function unbindActionBar(root) {
  const binding = root ? bindings.get(root) : null;
  if (!binding) {
    return;
  }

  document.removeEventListener("selectionchange", binding.onSelectionChange);
  binding.interactionTarget.removeEventListener("mouseup", binding.schedule);
  binding.interactionTarget.removeEventListener("keyup", binding.schedule);
  document.removeEventListener("scroll", binding.onScroll, true);
  document.removeEventListener("keydown", binding.onKeyDown);
  root.removeEventListener("mousedown", binding.onRootMouseDown);

  if (binding.state.frame) {
    cancelAnimationFrame(binding.state.frame);
    binding.state.frame = 0;
  }

  bindings.delete(root);
}
