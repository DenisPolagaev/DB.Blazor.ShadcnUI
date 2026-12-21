// DB.Blazor.ShadcnUI — the color picker's browser half.
//
// The saturation/brightness area is a pointer surface: a press, a drag and a release map a point in
// the element's box to two percentages and report them to .NET. Keyboard input stays in Blazor
// (the element is focusable and handles the arrow keys there), so this module only keeps the drag.
// The EyeDropper API is Chromium-only; the component asks `isEyeDropperSupported()` once and hides
// its button when the browser has no native picker.
//
// Contract (called from ColorPicker):
//   bindColorPicker(area, dotnet)
//   unbindColorPicker(area)
//   isEyeDropperSupported()
//   openEyeDropper() -> "#rrggbb" | null
//
// The binding lives in a WeakMap keyed by the element, so a removed picker is collectable. A second
// bind replaces the first, which keeps a re-opened popover from stacking listeners.

const bindings = new WeakMap();

function clamp(value) {
  return Math.min(100, Math.max(0, value));
}

function report(binding, event) {
  const rect = binding.area.getBoundingClientRect();
  if (!rect.width || !rect.height) {
    return;
  }

  const x = (event.clientX - rect.left) / rect.width;
  const y = (event.clientY - rect.top) / rect.height;
  const saturation = Math.round(clamp(x * 100));
  const brightness = Math.round(clamp((1 - y) * 100));

  if (typeof binding.dotnet?.invokeMethodAsync === "function") {
    try {
      const result = binding.dotnet.invokeMethodAsync("OnColorAreaChanged", saturation, brightness);
      result?.catch?.(() => {});
    } catch {
      // The circuit may disconnect between the pointer event and the interop call.
    }
  }
}

export function bindColorPicker(area, dotnet) {
  if (!area || typeof area.addEventListener !== "function") {
    return;
  }

  unbindColorPicker(area);

  const binding = {
    area,
    dotnet: dotnet ?? null,
    pointerId: null,
    frame: 0,
    pendingEvent: null,
    onPointerDown: null,
    onPointerMove: null,
    onPointerUp: null,
    onPointerCancel: null,
  };

  const flushReport = () => {
    if (binding.frame && typeof cancelAnimationFrame === "function") {
      cancelAnimationFrame(binding.frame);
      binding.frame = 0;
    }

    const event = binding.pendingEvent;
    binding.pendingEvent = null;
    if (event) {
      report(binding, event);
    }
  };

  const cancelReport = () => {
    if (binding.frame && typeof cancelAnimationFrame === "function") {
      cancelAnimationFrame(binding.frame);
      binding.frame = 0;
    }

    binding.pendingEvent = null;
  };

  binding.onPointerDown = (event) => {
    if (event.button !== undefined && event.button !== 0) {
      return;
    }

    binding.pointerId = event.pointerId ?? null;
    try {
      area.setPointerCapture?.(event.pointerId);
    } catch {
      // A synthetic or already-cancelled pointer cannot be captured; the drag still works.
    }

    cancelReport();
    event.preventDefault();
    report(binding, event);
  };

  binding.onPointerMove = (event) => {
    if (binding.pointerId === null) {
      return;
    }

    if (event.pointerId !== undefined && event.pointerId !== binding.pointerId) {
      return;
    }

    event.preventDefault();
    binding.pendingEvent = event;
    if (typeof requestAnimationFrame !== "function") {
      flushReport();
      return;
    }

    if (!binding.frame) {
      binding.frame = requestAnimationFrame(() => {
        binding.frame = 0;
        const pending = binding.pendingEvent;
        binding.pendingEvent = null;
        if (pending) {
          report(binding, pending);
        }
      });
    }
  };

  binding.onPointerUp = (event) => {
    if (binding.pointerId === null) {
      return;
    }

    flushReport();
    binding.pointerId = null;
    try {
      area.releasePointerCapture?.(event.pointerId);
    } catch {
      // Nothing to release.
    }
  };

  binding.onPointerCancel = binding.onPointerUp;

  bindings.set(area, binding);
  area.addEventListener("pointerdown", binding.onPointerDown);
  area.addEventListener("pointermove", binding.onPointerMove);
  area.addEventListener("pointerup", binding.onPointerUp);
  area.addEventListener("pointercancel", binding.onPointerCancel);
}

export function unbindColorPicker(area) {
  const binding = area ? bindings.get(area) : null;
  if (!binding) {
    return;
  }

  bindings.delete(area);
  if (binding.frame && typeof cancelAnimationFrame === "function") {
    cancelAnimationFrame(binding.frame);
    binding.frame = 0;
  }
  binding.pendingEvent = null;
  try {
    area.removeEventListener("pointerdown", binding.onPointerDown);
    area.removeEventListener("pointermove", binding.onPointerMove);
    area.removeEventListener("pointerup", binding.onPointerUp);
    area.removeEventListener("pointercancel", binding.onPointerCancel);
  } catch {
    // The element is already detached.
  }

  binding.dotnet = null;
}

export function isEyeDropperSupported() {
  return typeof window !== "undefined" && typeof window.EyeDropper === "function";
}

export async function openEyeDropper() {
  if (!isEyeDropperSupported()) {
    return null;
  }

  const result = await new window.EyeDropper().open();
  return result?.sRGBHex ?? null;
}
