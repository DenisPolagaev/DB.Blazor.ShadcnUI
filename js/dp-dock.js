// DB.Blazor.ShadcnUI — pointer magnifier for the Dock component.
//
// Magic UI passes a MotionValue of the pointer x and derives every icon's size with a transform and
// `useSpring({ mass: 0.1, stiffness: 150, damping: 12 })`. This module does the same in plain DOM:
// one pointer listener on the dock, one spring per icon, and a single requestAnimationFrame loop
// that writes CSS custom properties. Blazor never sees a pointer move.
//
// The loop stops as soon as every spring settles, so an idle dock costs nothing. Coarse pointers,
// narrow viewports and `prefers-reduced-motion` keep the flat row; the CSS already lays it out as a
// scrollable toolbar.
//
// No global namespace, no dependency: an ES module.

const bindings = new WeakMap();

const ITEM_SELECTOR = '[data-slot="dock-item"]';
const TRIGGER_SELECTOR = '[data-slot="dock-trigger"]';
const MOBILE_MAX_WIDTH = 640;
const SPRING = { mass: 0.1, stiffness: 150, damping: 12 };
const SETTLE_DISTANCE = 0.0005;
const SETTLE_VELOCITY = 0.01;
const MAX_FRAME_SECONDS = 0.064;
// Explicit integration of Magic UI's spring is unstable once the step exceeds 2 * mass / damping
// (1/60 s here). Normal 60 Hz frame timestamps sit right on that boundary, which made hovering
// blow the scale and translation up instead of settling. Substep every frame to stay stable
// without changing the spring constants that define the feel.
const MAX_STEP_SECONDS = 1 / 240;

function finite(value, fallback) {
  const number = Number(value);
  return Number.isFinite(number) ? number : fallback;
}

function clamp(value, min, max) {
  return Math.min(Math.max(value, min), max);
}

function stateOf(root) {
  return root ? bindings.get(root) ?? null : null;
}

function matches(query) {
  return typeof window !== "undefined"
    && typeof window.matchMedia === "function"
    && window.matchMedia(query).matches;
}

function disabledNow() {
  return matches("(prefers-reduced-motion: reduce)")
    || matches("(pointer: coarse)")
    || (typeof window !== "undefined" && finite(window.innerWidth, MOBILE_MAX_WIDTH) < MOBILE_MAX_WIDTH);
}

function resetEntry(entry) {
  entry.scale = 1;
  entry.velocity = 0;
  entry.shift = 0;
  entry.shiftVelocity = 0;
  entry.target = 1;
  entry.targetShift = 0;
  entry.trigger.style.removeProperty("--cn-dock-scale");
  entry.trigger.style.removeProperty("--cn-dock-x");
  entry.trigger.style.removeProperty("--cn-dock-y");
}

function stepSpring(value, velocity, target, delta) {
  let nextValue = value;
  let nextVelocity = velocity;
  let remaining = delta;

  while (remaining > 0) {
    const step = Math.min(remaining, MAX_STEP_SECONDS);
    const acceleration = (-SPRING.stiffness * (nextValue - target) - SPRING.damping * nextVelocity) / SPRING.mass;
    nextVelocity += acceleration * step;
    nextValue += nextVelocity * step;
    remaining -= step;
  }

  if (Math.abs(nextValue - target) < SETTLE_DISTANCE && Math.abs(nextVelocity) < SETTLE_VELOCITY) {
    return { value: target, velocity: 0, moving: false };
  }

  return { value: nextValue, velocity: nextVelocity, moving: true };
}

function applyEntry(state, entry) {
  entry.trigger.style.setProperty("--cn-dock-scale", entry.scale.toFixed(4));
  if (state.orientation === "vertical") {
    entry.trigger.style.setProperty("--cn-dock-y", `${entry.shift.toFixed(2)}px`);
    entry.trigger.style.removeProperty("--cn-dock-x");
  } else {
    entry.trigger.style.setProperty("--cn-dock-x", `${entry.shift.toFixed(2)}px`);
    entry.trigger.style.removeProperty("--cn-dock-y");
  }
}

function frame(state, now) {
  state.raf = 0;
  if (state.disposed) {
    return;
  }

  const delta = clamp((now - state.last) / 1000, 0.001, MAX_FRAME_SECONDS);
  state.last = now;

  let moving = false;
  for (const entry of state.items) {
    const scale = stepSpring(entry.scale, entry.velocity, entry.target, delta);
    const shift = stepSpring(entry.shift, entry.shiftVelocity, entry.targetShift, delta);
    entry.scale = scale.value;
    entry.velocity = scale.velocity;
    entry.shift = shift.value;
    entry.shiftVelocity = shift.velocity;
    applyEntry(state, entry);
    moving = moving || scale.moving || shift.moving;
  }

  if (moving) {
    state.raf = window.requestAnimationFrame((next) => frame(state, next));
  }
}

function ensureFrame(state) {
  if (state.raf || state.disposed) {
    return;
  }

  state.last = typeof performance !== "undefined" ? performance.now() : Date.now();
  state.raf = window.requestAnimationFrame((now) => frame(state, now));
}

function updateTargets(state) {
  const pointer = state.pointer;
  for (const entry of state.items) {
    const bounds = entry.item.getBoundingClientRect();
    const center = state.orientation === "vertical"
      ? bounds.top + bounds.height / 2
      : bounds.left + bounds.width / 2;

    let influence = 0;
    if (pointer !== null && Number.isFinite(pointer)) {
      influence = clamp(1 - Math.abs(pointer - center) / state.distance, 0, 1);
    }

    entry.target = 1 + (state.maxScale - 1) * influence;

    if (state.magnetic && influence > 0) {
      const direction = pointer === center ? 0 : Math.sign(pointer - center);
      entry.targetShift = direction * (state.maxScale - 1) * state.iconSize * 0.25 * influence;
    } else {
      entry.targetShift = 0;
    }
  }
}

function focusTargets(state, focused) {
  for (const entry of state.items) {
    entry.target = entry.item === focused ? state.maxScale : 1;
    entry.targetShift = 0;
  }
}

function onPointerMove(state, event) {
  if (state.disabled) {
    return;
  }

  if (event.pointerType === "touch") {
    return;
  }

  state.focused = null;
  state.pointer = state.orientation === "vertical" ? event.clientY : event.clientX;
  updateTargets(state);
  ensureFrame(state);
}

function onPointerLeave(state) {
  if (state.disabled || state.pointer === null) {
    return;
  }

  state.pointer = null;
  if (state.focused) {
    focusTargets(state, state.focused);
  } else {
    updateTargets(state);
  }

  ensureFrame(state);
}

function onFocusIn(state, event) {
  if (state.disabled) {
    return;
  }

  const trigger = event.target && typeof event.target.closest === "function"
    ? event.target.closest(TRIGGER_SELECTOR)
    : null;
  const item = trigger ? trigger.closest(ITEM_SELECTOR) : null;
  if (!item) {
    return;
  }

  state.pointer = null;
  state.focused = item;
  focusTargets(state, item);
  ensureFrame(state);
}

function onFocusOut(state, event) {
  if (!state.focused) {
    return;
  }

  if (event.relatedTarget && state.root.contains(event.relatedTarget)) {
    return;
  }

  state.focused = null;
  updateTargets(state);
  ensureFrame(state);
}

function refreshEnvironment(state) {
  const disabled = disabledNow();

  if (disabled === state.disabled) {
    return;
  }

  state.disabled = disabled;
  state.root.dataset.dockMagnification = disabled ? "off" : "on";

  if (disabled) {
    state.pointer = null;
    state.focused = null;
    for (const entry of state.items) {
      resetEntry(entry);
    }
    if (state.raf) {
      window.cancelAnimationFrame(state.raf);
      state.raf = 0;
    }
    return;
  }

  updateTargets(state);
  ensureFrame(state);
}

/**
 * Binds one dock. Calling it twice re-binds from scratch.
 *
 * @param {Element} root the `data-slot="dock"` element.
 * @param {object} options the snapshotted component options.
 */
export function bindDock(root, options = {}) {
  if (!root || typeof root.querySelectorAll !== "function") {
    return;
  }

  unbindDock(root);

  const state = {
    root,
    items: [],
    orientation: options.orientation === "vertical" ? "vertical" : "horizontal",
    iconSize: Math.max(1, finite(options.iconSize, 40)),
    maxScale: Math.max(1, finite(options.maxScale, 1.5)),
    distance: Math.max(1, finite(options.distance, 140)),
    magnetic: options.magnetic === true,
    pointer: null,
    focused: null,
    disabled: false,
    raf: 0,
    last: 0,
    disposed: false,
    listeners: [],
  };

  for (const item of root.querySelectorAll(ITEM_SELECTOR)) {
    const trigger = item.querySelector(TRIGGER_SELECTOR);
    if (!trigger) {
      continue;
    }

    state.items.push({
      item,
      trigger,
      scale: 1,
      velocity: 0,
      shift: 0,
      shiftVelocity: 0,
      target: 1,
      targetShift: 0,
    });
  }

  state.disabled = disabledNow();
  root.dataset.dockMagnification = state.disabled ? "off" : "on";
  root.dataset.dockReady = "true";

  const listen = (target, type, handler, listenerOptions) => {
    const bound = (event) => handler(state, event);
    target.addEventListener(type, bound, listenerOptions);
    state.listeners.push(() => target.removeEventListener(type, bound, listenerOptions));
  };

  listen(root, "pointermove", onPointerMove, { passive: true });
  listen(root, "pointerleave", onPointerLeave, { passive: true });
  listen(root, "pointercancel", onPointerLeave, { passive: true });
  listen(root, "focusin", onFocusIn);
  listen(root, "focusout", onFocusOut);
  listen(window, "resize", () => refreshEnvironment(state), { passive: true });

  if (typeof window !== "undefined" && typeof window.matchMedia === "function") {
    const queries = [window.matchMedia("(prefers-reduced-motion: reduce)"), window.matchMedia("(pointer: coarse)")];
    for (const query of queries) {
      const handler = () => refreshEnvironment(state);
      if (typeof query.addEventListener === "function") {
        query.addEventListener("change", handler);
        state.listeners.push(() => query.removeEventListener("change", handler));
      } else if (typeof query.addListener === "function") {
        query.addListener(handler);
        state.listeners.push(() => query.removeListener(handler));
      }
    }
  }

  bindings.set(root, state);
}

/** Removes the listeners, cancels the frame and clears every custom property. */
export function unbindDock(root) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  state.disposed = true;
  for (const remove of state.listeners) {
    try {
      remove();
    } catch {
      /* a detached listener is harmless */
    }
  }

  if (state.raf && typeof window !== "undefined") {
    window.cancelAnimationFrame(state.raf);
  }
  state.raf = 0;

  for (const entry of state.items) {
    try {
      resetEntry(entry);
    } catch {
      /* the trigger may already be gone */
    }
  }

  delete root.dataset.dockReady;
  delete root.dataset.dockMagnification;
  bindings.delete(root);
}

/** The item/trigger selectors, exported so hosts and tests do not duplicate the strings. */
export const DOCK_ITEM_SELECTOR = ITEM_SELECTOR;
export const DOCK_TRIGGER_SELECTOR = TRIGGER_SELECTOR;
