// DB.Blazor.ShadcnUI — the NumberTicker count-up engine.
//
// Magic UI drives the ticker with Motion's `useSpring` (damping 60, stiffness 100); the port keeps
// the same idea with a requestAnimationFrame loop and an explicit duration so Blazor can expose a
// deterministic `Duration`/`Easing` pair. The visible text is written locally, never through
// interop: only the small options object crosses the boundary once per parameter change.
//
// The module is an ES module with no global namespace and no dependency. The animated value is
// `aria-hidden`; the component's `aria-label` carries the final, formatted value for assistive
// technology. `prefers-reduced-motion: reduce` skips the animation entirely.

const bindings = new WeakMap();

const VALUE_SELECTOR = "[data-slot='number-ticker-value']";

function finite(value, fallback) {
  const number = Number(value);
  return Number.isFinite(number) ? number : fallback;
}

function clamp(value, min, max) {
  return Math.min(Math.max(value, min), max);
}

function ease(progress, easing) {
  const t = clamp(progress, 0, 1);
  switch (easing) {
    case "ease-in":
      return t * t * t;
    case "ease-out":
      return 1 - Math.pow(1 - t, 3);
    case "ease-in-out":
      return t < 0.5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2;
    default:
      return t;
  }
}

function format(value, options) {
  const digits = clamp(Math.trunc(finite(options.decimals, 0)), 0, 20);
  const rounded = Number(value.toFixed(digits));

  try {
    return new Intl.NumberFormat(options.locale || "en-US", {
      minimumFractionDigits: digits,
      maximumFractionDigits: digits,
      useGrouping: true,
    }).format(rounded);
  } catch {
    return rounded.toFixed(digits);
  }
}

function reducedMotion() {
  return typeof window !== "undefined"
    && typeof window.matchMedia === "function"
    && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
}

function createState(root, element) {
  return {
    root,
    element,
    options: null,
    frame: 0,
    observer: null,
    timeout: 0,
    started: false,
    current: null,
    run: 0,
  };
}

function cancel(state) {
  state.run += 1;
  if (state.frame) {
    cancelAnimationFrame(state.frame);
    state.frame = 0;
  }
  if (state.timeout) {
    clearTimeout(state.timeout);
    state.timeout = 0;
  }
}

function setState(root, value) {
  if (root) {
    root.setAttribute("data-state", value);
  }
}

function start(state) {
  const { root, element } = state;
  const options = state.options;
  if (!root || !element || !options) {
    return;
  }

  cancel(state);

  const target = finite(options.target, 0);
  const startValue = finite(options.start, 0);
  const from = Number.isFinite(state.current) ? state.current : startValue;

  if (!options.animate || reducedMotion() || options.duration <= 0) {
    state.current = target;
    element.textContent = format(target, options);
    setState(root, "done");
    return;
  }

  const run = state.run;
  const duration = Math.max(options.duration, 1);
  const startedAt = performance.now();

  setState(root, "animating");

  const tick = (now) => {
    if (run !== state.run) {
      return;
    }

    const progress = clamp((now - startedAt) / duration, 0, 1);
    const value = from + (target - from) * ease(progress, options.easing);
    state.current = value;
    element.textContent = format(value, options);

    if (progress < 1) {
      state.frame = requestAnimationFrame(tick);
      return;
    }

    state.frame = 0;
    state.current = target;
    element.textContent = format(target, options);
    setState(root, "done");
  };

  state.frame = requestAnimationFrame(tick);
}

function observeOnce(state) {
  const options = state.options;
  if (!options || !options.animateOnView || typeof IntersectionObserver !== "function" || !state.root) {
    return false;
  }

  state.observer = new IntersectionObserver((entries) => {
    const entry = entries[0];
    if (!entry || !entry.isIntersecting || state.started) {
      return;
    }

    state.started = true;
    state.observer?.disconnect();
    state.observer = null;
    state.timeout = setTimeout(() => start(state), Math.max(options.delay, 0));
  }, { rootMargin: "0px" });

  state.observer.observe(state.root);
  return true;
}

/**
 * Binds the ticker to a rendered root. Calling it again with new options restarts the animation
 * from the currently displayed value, which is what a live `Value` change looks like upstream.
 *
 * @param {HTMLElement} root The `[data-slot='number-ticker']` element.
 * @param {object} options target/start/decimals/locale/duration/delay/easing/animate/animateOnView.
 */
export function bindNumberTicker(root, options) {
  if (!root) {
    return;
  }

  const element = root.querySelector(VALUE_SELECTOR);
  if (!element) {
    return;
  }

  let state = bindings.get(root);
  if (!state) {
    state = createState(root, element);
    bindings.set(root, state);
  }

  state.options = options ?? {};
  state.started = false;
  state.observer?.disconnect();
  state.observer = null;

  if (observeOnce(state)) {
    setState(root, "idle");
    return;
  }

  state.started = true;
  start(state);
}

/**
 * Stops the loop/observer for a root; safe to call for a root that was never bound.
 *
 * @param {HTMLElement} root The `[data-slot='number-ticker']` element.
 */
export function unbindNumberTicker(root) {
  const state = root ? bindings.get(root) : null;
  if (!state) {
    return;
  }

  cancel(state);
  state.observer?.disconnect();
  state.observer = null;
  bindings.delete(root);
}
