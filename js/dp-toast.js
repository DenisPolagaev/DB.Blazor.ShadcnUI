// Pointer swipe-to-dismiss for <Toaster> (the Sonner interaction the service-based port does not
// get from a library). The module delegates from the toaster root, so no per-toast binding is
// required when the queue renders or replaces rows.

const bindings = new WeakMap();
const SWIPE_DISTANCE = 60;
const SWIPE_VELOCITY = 0.4;
const INTERACTIVE_SELECTOR = "button, a, input, textarea, select, label, [data-toast-swipe-ignore]";

/**
 * Binds the root toaster element. Calling it again updates the options and the .NET reference.
 */
export function bindToaster(root, dotnet, options = {}) {
  if (!root || !dotnet) {
    return;
  }

  const existing = bindings.get(root);
  if (existing) {
    existing.dotnet = dotnet;
    existing.options = options ?? {};
    return;
  }

  const binding = { root, dotnet, options: options ?? {}, active: null };

  const onPointerDown = (event) => {
    if (event.button !== undefined && event.button !== 0) {
      return;
    }
    if (binding.options.swipeToDismiss === false) {
      return;
    }
    const target = event.target;
    const toast = target?.closest?.('[data-slot="sonner-toast"]');
    if (!toast || toast.dataset.dismissible === "false") {
      return;
    }
    if (target?.closest?.(INTERACTIVE_SELECTOR)) {
      return;
    }

    binding.active = {
      toast,
      pointerId: event.pointerId,
      startX: event.clientX,
      startY: event.clientY,
      startTime: performance.now(),
      dx: 0,
      dy: 0,
      axis: null,
    };
    try {
      toast.setPointerCapture?.(event.pointerId);
    } catch {
      // Pointer capture is an enhancement; the root still sees the events when supported.
    }
  };

  const onPointerMove = (event) => {
    const active = binding.active;
    if (!active || event.pointerId !== active.pointerId) {
      return;
    }
    const dx = event.clientX - active.startX;
    const dy = event.clientY - active.startY;
    if (!active.axis && (Math.abs(dx) > 6 || Math.abs(dy) > 6)) {
      active.axis = Math.abs(dx) >= Math.abs(dy) ? "x" : "y";
    }
    if (!active.axis) {
      return;
    }
    active.dx = dx;
    active.dy = dy;
    const distance = Math.abs(active.axis === "x" ? dx : dy);
    active.toast.style.transition = "none";
    active.toast.style.transform = `translate(${dx}px, ${dy}px)`;
    active.toast.style.opacity = String(Math.max(0, 1 - distance / 180));
  };

  const finish = (event, cancelled) => {
    const active = binding.active;
    if (!active || (event && event.pointerId !== active.pointerId)) {
      return;
    }
    binding.active = null;
    const { toast } = active;
    try {
      toast.releasePointerCapture?.(active.pointerId);
    } catch {
      // Ignore a released pointer.
    }
    toast.style.transition = "";
    const distance = active.axis === "x" ? active.dx : active.dy;
    const elapsed = Math.max(1, performance.now() - active.startTime);
    const velocity = Math.abs(distance) / elapsed;
    const dismissed =
      !cancelled &&
      active.axis !== null &&
      (Math.abs(distance) >= SWIPE_DISTANCE || (Math.abs(distance) >= 24 && velocity >= SWIPE_VELOCITY));

    toast.style.transform = "";
    toast.style.opacity = "";

    if (dismissed) {
      const id = toast.dataset.toastId;
      if (id && typeof binding.dotnet.invokeMethodAsync === "function") {
        binding.dotnet.invokeMethodAsync("OnToastSwiped", id).catch(() => {});
      }
    }
  };

  const onPointerUp = (event) => finish(event, false);
  const onPointerCancel = (event) => finish(event, true);

  root.addEventListener("pointerdown", onPointerDown);
  root.addEventListener("pointermove", onPointerMove);
  root.addEventListener("pointerup", onPointerUp);
  root.addEventListener("pointercancel", onPointerCancel);
  binding.listeners = { onPointerDown, onPointerMove, onPointerUp, onPointerCancel };
  bindings.set(root, binding);
}

export function unbindToaster(root) {
  const binding = root ? bindings.get(root) : null;
  if (!binding) {
    return;
  }
  const { onPointerDown, onPointerMove, onPointerUp, onPointerCancel } = binding.listeners;
  root.removeEventListener("pointerdown", onPointerDown);
  root.removeEventListener("pointermove", onPointerMove);
  root.removeEventListener("pointerup", onPointerUp);
  root.removeEventListener("pointercancel", onPointerCancel);
  bindings.delete(root);
}
