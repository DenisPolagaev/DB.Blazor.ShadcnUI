// DB.Blazor.ShadcnUI — the NumberField scrub grip.
//
// diceui's `NumberField` drags its `ScrubArea` to change the value: pointer capture, one step per
// couple of pixels, `Shift` ×10, a resize cursor and an overlay that hides the label. A Blazor
// control cannot re-render the input from a `pointermove` — on Blazor Server that is a circuit round
// trip per pixel — so this module owns the pointer and pushes only the accumulated *step count* to
// .NET, which reuses the component's existing `StepAsync`. The arithmetic (clamp, round, `Step`,
// currency formatting) therefore stays in one place, in C#.
//
// The grip is a sibling of the input, never an overlay: it is a narrow flex child at the inline
// start of the group, so clicking the text still places the caret and selecting text still works.
//
// Contract (called from `NumberField.OnAfterRenderAsync`):
//   bindNumberFieldScrub(handle, dotnet, options)
//   releaseNumberFieldScrub(handle, dotnet?)
//
// Options: { stepPixels: 2, shiftMultiplier: 10, disabled: false }
//
// Behaviour:
//   - `pointerdown` captures the pointer on the grip and asks the document for the resize cursor and
//     a selection lock; a second button (or a disabled option) is ignored;
//   - `pointermove` accumulates the horizontal travel, flips it in an RTL container (dragging toward
//     the inline end always increases) and reports `direction × steps × (Shift ? 10 : 1)` once per
//     whole `stepPixels`; .NET clamps the result, so an overshoot never leaves the `Min`/`Max` range;
//   - `pointerup`/`pointercancel`/`lostpointercapture` release the capture and restore the cursor,
//     the selection and the `data-scrubbing` markers;
//   - state lives in a `WeakMap` keyed by the grip element, so an unbound grip can be collected and
//     binding the same grip twice cannot stack listeners.

const scrubBindings = new WeakMap();

/** True when the element inherits `direction: rtl` from the page or an ancestor. */
function isRtl(element) {
  const view = element?.ownerDocument?.defaultView;
  return Boolean(view?.getComputedStyle && view.getComputedStyle(element).direction === "rtl");
}

/** Reads the options object the Blazor side sends and drops everything that makes no sense. */
function normalizeOptions(options) {
  const source = options && typeof options === "object" ? options : {};
  return {
    stepPixels: Number.isFinite(source.stepPixels) ? Math.max(1, source.stepPixels) : 2,
    shiftMultiplier: Number.isFinite(source.shiftMultiplier)
      ? Math.max(1, Math.trunc(source.shiftMultiplier))
      : 10,
    disabled: source.disabled === true,
  };
}

/** The `data-slot="number-field"` root, used only for the `data-scrubbing` state marker. */
function rootOf(handle) {
  return typeof handle?.closest === "function" ? handle.closest('[data-slot="number-field"]') : null;
}

/** Pushes the signed step count to `NumberField.OnScrubAsync`; a dead circuit just drops it. */
function notifySteps(binding, steps) {
  if (!Number.isFinite(steps) || steps === 0) {
    return;
  }

  const { dotnet } = binding;
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function") {
    return;
  }

  try {
    const promise = dotnet.invokeMethodAsync("OnScrubAsync", steps);
    if (promise && typeof promise.catch === "function") {
      promise.catch(() => {});
    }
  } catch {
    // A prerendered page or a closed circuit has no receiver; the grip stays inert.
  }
}

/** Ends the drag: releases the capture and restores every style this module touched. */
function finishDrag(binding) {
  const { handle } = binding;
  const pointerId = binding.pointerId;

  binding.scrubbing = false;
  binding.pointerId = null;
  binding.accumulated = 0;

  const body = binding.body;
  if (body) {
    body.style.cursor = binding.previousCursor;
    body.style.userSelect = binding.previousUserSelect;
  }

  try {
    if (pointerId !== null && typeof handle.hasPointerCapture === "function") {
      if (handle.hasPointerCapture(pointerId)) {
        handle.releasePointerCapture(pointerId);
      }
    }
  } catch {
    // The composite element went away mid-drag (a re-render or a page teardown).
  }

  if (handle.dataset) {
    delete handle.dataset.scrubbing;
  }

  if (binding.root?.dataset) {
    delete binding.root.dataset.scrubbing;
  }
}

/**
 * Binds one grip for the lifetime of the component. Calling it again for the same element removes
 * the previous listeners first, so toggling `Scrub` or `Disabled` cannot stack handlers.
 */
export function bindNumberFieldScrub(handle, dotnet, options = {}) {
  if (!handle || typeof handle.addEventListener !== "function") {
    return;
  }

  releaseNumberFieldScrub(handle);

  const binding = {
    handle,
    dotnet: dotnet ?? null,
    options: normalizeOptions(options),
    rtl: isRtl(handle),
    root: rootOf(handle),
    body: handle.ownerDocument?.body ?? null,
    scrubbing: false,
    pointerId: null,
    lastX: 0,
    accumulated: 0,
    previousCursor: "",
    previousUserSelect: "",
    onPointerDown: null,
    onPointerMove: null,
    onPointerEnd: null,
  };

  binding.onPointerDown = (event) => {
    if (binding.options.disabled || (event.button !== undefined && event.button !== 0)) {
      return;
    }

    binding.scrubbing = true;
    binding.pointerId = event.pointerId;
    binding.lastX = event.clientX;
    binding.accumulated = 0;

    if (binding.body) {
      binding.previousCursor = binding.body.style.cursor;
      binding.previousUserSelect = binding.body.style.userSelect;
      binding.body.style.cursor = "ew-resize";
      binding.body.style.userSelect = "none";
    }

    try {
      handle.setPointerCapture?.(event.pointerId);
    } catch {
      // Capture is a nicety: without it the drag still works while the pointer stays on the grip.
    }

    if (handle.dataset) {
      handle.dataset.scrubbing = "true";
    }

    if (binding.root?.dataset) {
      binding.root.dataset.scrubbing = "true";
    }

    // Keep the pointer's default action (text selection, image drag) out of the scrub gesture.
    event.preventDefault?.();
  };

  binding.onPointerMove = (event) => {
    if (!binding.scrubbing || event.pointerId !== binding.pointerId) {
      return;
    }

    const stepPixels = binding.options.stepPixels;
    binding.accumulated += (event.clientX - binding.lastX) * (binding.rtl ? -1 : 1);
    binding.lastX = event.clientX;

    const steps = Math.trunc(Math.abs(binding.accumulated) / stepPixels);
    if (steps === 0) {
      return;
    }

    const direction = binding.accumulated > 0 ? 1 : -1;
    // Keep the sub-step remainder so slow drags still produce a step after ~2 px in total.
    binding.accumulated -= direction * steps * stepPixels;

    notifySteps(binding, direction * steps * (event.shiftKey ? binding.options.shiftMultiplier : 1));
    event.preventDefault?.();
  };

  binding.onPointerEnd = (event) => {
    if (!binding.scrubbing) {
      return;
    }

    if (event?.pointerId !== undefined && event.pointerId !== binding.pointerId) {
      return;
    }

    finishDrag(binding);
    event?.preventDefault?.();
  };

  // The grip owns the gesture, so `touch-action` must be off or the browser scrolls instead.
  handle.style.touchAction = "none";

  scrubBindings.set(handle, binding);

  handle.addEventListener("pointerdown", binding.onPointerDown);
  handle.addEventListener("pointermove", binding.onPointerMove);
  handle.addEventListener("pointerup", binding.onPointerEnd);
  handle.addEventListener("pointercancel", binding.onPointerEnd);
  handle.addEventListener("lostpointercapture", binding.onPointerEnd);
}

/** Removes every listener and ends an in-flight drag. A newer binding can keep an older one alive. */
export function releaseNumberFieldScrub(handle, dotnet) {
  const binding = handle ? scrubBindings.get(handle) : null;
  if (!binding) {
    return;
  }

  if (dotnet && binding.dotnet && binding.dotnet !== dotnet) {
    return;
  }

  if (binding.scrubbing) {
    finishDrag(binding);
  }

  scrubBindings.delete(handle);

  try {
    handle.removeEventListener("pointerdown", binding.onPointerDown);
    handle.removeEventListener("pointermove", binding.onPointerMove);
    handle.removeEventListener("pointerup", binding.onPointerEnd);
    handle.removeEventListener("pointercancel", binding.onPointerEnd);
    handle.removeEventListener("lostpointercapture", binding.onPointerEnd);
  } catch {
    // The element is already gone (prerender replacement, page teardown).
  }

  binding.dotnet = null;
  binding.root = null;
  binding.body = null;
}
