// DB.Blazor.ShadcnUI - the dialog drag/resize/auto-focus module.
//
// The DialogContent markup is the source of truth: the module only attaches behaviour to the
// elements that are already rendered.
//
// Contract (called from DialogContent.razor.cs):
//   bindDialog(panel, dotnet, { draggable, resizable, autoFocus, closeOnEscape, modal, reportBounds })
//   unbindDialog(panel)
//
// The drag handle is `[data-slot="dialog-drag-handle"]`; resize handles are
// `[data-slot="dialog-resize-handle"][data-axis="e|s|se|w|n|..."]`. Positions and sizes are written
// as inline styles, so the panel keeps the rectangle the user left it at. Every pointer move is
// clamped to the viewport. When `reportBounds` is true the final rectangle is sent to
// `[JSInvokable] OnDialogBoundsChanged(x, y, width, height)`.
//
// The module tolerates a prerendered page and a disconnected circuit: a missing panel or a failed
// interop call is simply ignored.

const dialogBindings = new WeakMap();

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

const MIN_WIDTH = 240;
const MIN_HEIGHT = 160;

/** Clamps a value into [min, max], tolerating a max below min (a panel wider than the viewport). */
function clamp(value, min, max) {
  return Math.min(Math.max(value, min), Math.max(min, max));
}

/** The viewport size with a document-level fallback for very old engines. */
function viewportSize(panel) {
  const view = panel.ownerDocument?.defaultView ?? (typeof window !== "undefined" ? window : null);
  return {
    width: view?.innerWidth ?? panel.ownerDocument?.documentElement?.clientWidth ?? 0,
    height: view?.innerHeight ?? panel.ownerDocument?.documentElement?.clientHeight ?? 0,
  };
}

/** The first visible focusable element of the panel, or the panel itself. */
function focusFirst(panel) {
  const target = Array.from(panel.querySelectorAll(FOCUSABLE)).find(
    (element) => !element.hasAttribute("inert") && element.getClientRects().length > 0,
  );
  (target ?? panel).focus?.({ preventScroll: true });
}

/** Sends the settled rectangle to Blazor; failures (a closed circuit) are not errors. */
function reportBounds(binding) {
  if (!binding.reportBounds || binding.disposed) {
    return;
  }

  const rect = binding.panel.getBoundingClientRect();
  try {
    const promise = binding.dotnet?.invokeMethodAsync?.(
      "OnDialogBoundsChanged",
      rect.left,
      rect.top,
      rect.width,
      rect.height,
    );
    promise?.catch?.(() => {});
  } catch {
    // The circuit is gone: the visual state is already in the DOM.
  }
}

/** Freezes the current rectangle into inline styles so left/top/width/height can be changed freely. */
function freezeGeometry(panel) {
  const rect = panel.getBoundingClientRect();
  panel.style.left = `${rect.left}px`;
  panel.style.top = `${rect.top}px`;
  panel.style.right = "auto";
  panel.style.bottom = "auto";
  panel.style.width = `${rect.width}px`;
  panel.style.height = `${rect.height}px`;
  panel.style.margin = "0";
  panel.style.translate = "none";
  panel.style.transform = "none";
  panel.style.maxWidth = "none";
  panel.style.maxHeight = "none";
  return rect;
}

/** Starts a pointer drag or resize; `mode` is "drag" or the resize axis ("e", "s", "se", ...). */
function startGesture(binding, event, mode) {
  if (binding.disposed || event.button !== 0) {
    return;
  }

  const panel = binding.panel;
  const rect = freezeGeometry(panel);
  const view = viewportSize(panel);
  const origin = { x: event.clientX, y: event.clientY, left: rect.left, top: rect.top };
  const startSize = { width: rect.width, height: rect.height };
  const axis = mode === "drag" ? "" : mode;
  const handle = event.currentTarget;

  event.preventDefault();
  handle?.setPointerCapture?.(event.pointerId);

  const onMove = (moveEvent) => {
    if (binding.disposed) {
      finish();
      return;
    }

    moveEvent.preventDefault();
    const dx = moveEvent.clientX - origin.x;
    const dy = moveEvent.clientY - origin.y;

    if (mode === "drag") {
      panel.style.left = `${Math.round(clamp(origin.left + dx, 0, view.width - startSize.width))}px`;
      panel.style.top = `${Math.round(clamp(origin.top + dy, 0, view.height - startSize.height))}px`;
      return;
    }

    let left = origin.left;
    let top = origin.top;
    let width = startSize.width;
    let height = startSize.height;

    if (axis.includes("e")) {
      width = clamp(startSize.width + dx, MIN_WIDTH, view.width - left);
    } else if (axis.includes("w")) {
      left = clamp(origin.left + dx, 0, origin.left + startSize.width - MIN_WIDTH);
      width = origin.left + startSize.width - left;
    }

    if (axis.includes("s")) {
      height = clamp(startSize.height + dy, MIN_HEIGHT, view.height - top);
    } else if (axis.includes("n")) {
      top = clamp(origin.top + dy, 0, origin.top + startSize.height - MIN_HEIGHT);
      height = origin.top + startSize.height - top;
    }

    panel.style.left = `${Math.round(left)}px`;
    panel.style.top = `${Math.round(top)}px`;
    panel.style.width = `${Math.round(width)}px`;
    panel.style.height = `${Math.round(height)}px`;
  };

  const finish = () => {
    document.removeEventListener("pointermove", onMove, true);
    document.removeEventListener("pointerup", finish, true);
    document.removeEventListener("pointercancel", finish, true);
    try {
      handle?.releasePointerCapture?.(event.pointerId);
    } catch {
      // Capture was already released or never granted.
    }

    if (!binding.disposed) {
      reportBounds(binding);
    }
  };

  document.addEventListener("pointermove", onMove, true);
  document.addEventListener("pointerup", finish, true);
  document.addEventListener("pointercancel", finish, true);
}

/** Attaches a pointerdown listener and remembers how to remove it. */
function bindHandle(binding, handle, mode) {
  if (!handle) {
    return;
  }

  handle.style.touchAction = "none";
  const onPointerDown = (event) => startGesture(binding, event, mode);
  handle.addEventListener("pointerdown", onPointerDown);
  binding.cleanup.push(() => handle.removeEventListener("pointerdown", onPointerDown));
}

/**
 * Binds drag, resize, initial focus and (for a non-modal panel) Escape to the given panel. Safe to
 * call more than once: the previous binding on the same panel is released first.
 */
export function bindDialog(panel, dotnet, options) {
  if (!panel) {
    return;
  }

  unbindDialog(panel);

  const binding = {
    panel,
    dotnet,
    reportBounds: options?.reportBounds === true,
    disposed: false,
    cleanup: [],
    onKeyDown: null,
  };
  dialogBindings.set(panel, binding);

  if (options?.autoFocus === true) {
    const run = () => {
      if (!binding.disposed && panel.isConnected) {
        focusFirst(panel);
      }
    };

    if (typeof requestAnimationFrame === "function") {
      requestAnimationFrame(() => requestAnimationFrame(run));
    } else {
      setTimeout(run, 0);
    }
  }

  if (options?.draggable === true) {
    bindHandle(binding, panel.querySelector('[data-slot="dialog-drag-handle"]'), "drag");
  }

  if (options?.resizable === true) {
    for (const handle of panel.querySelectorAll('[data-slot="dialog-resize-handle"]')) {
      bindHandle(binding, handle, handle.getAttribute("data-axis") ?? "se");
    }
  }

  // A modal panel already listens for Escape in dp-shadcn.js; only a non-modal one needs its own.
  if (options?.modal === false && options?.closeOnEscape === true) {
    binding.onKeyDown = (event) => {
      if (event.key !== "Escape" || binding.disposed) {
        return;
      }

      event.preventDefault();
      try {
        const promise = binding.dotnet?.invokeMethodAsync?.("DismissAsync");
        promise?.catch?.(() => {});
      } catch {
        // The circuit is gone.
      }
    };
    document.addEventListener("keydown", binding.onKeyDown, true);
  }
}

/** Releases every listener of the panel. Safe when the panel was never bound. */
export function unbindDialog(panel) {
  if (!panel) {
    return;
  }

  const binding = dialogBindings.get(panel);
  if (!binding) {
    return;
  }

  dialogBindings.delete(panel);
  binding.disposed = true;
  binding.dotnet = null;

  for (const cleanup of binding.cleanup) {
    cleanup();
  }

  binding.cleanup.length = 0;

  if (binding.onKeyDown) {
    document.removeEventListener("keydown", binding.onKeyDown, true);
    binding.onKeyDown = null;
  }
}
