// DB.Blazor.ShadcnUI — section observer for the ScrollSpy family.
//
// DiceUI's scroll-spy observes every section with one IntersectionObserver, picks the topmost
// intersecting entry and reports the active value to .NET. This module keeps that behaviour and
// adds only what a Blazor component needs: the item/value table arrives from .NET, the active
// value goes back through `DotNet.invokeMethodAsync("OnActiveIdChanged", value)`, and a click can
// scroll the container with `scrollTo(root, id)`.
//
// The file is an ES module: no global namespace, no dependency, idempotent bind/unbind.

// Weak on purpose: a binding whose unbind never arrived (a closed circuit) must stay collectable.
const bindings = new WeakMap();

// A scroll position this close to the end counts as "at the end": fractional scrollTop values and
// zoom rounding drift make an exact comparison unreliable.
const SCROLL_END_TOLERANCE = 2;

function toNumber(value, fallback) {
  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : fallback;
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

function elementFor(id, container) {
  if (typeof id !== "string" || id.length === 0) {
    return null;
  }

  const element = document.getElementById(id);
  if (element) {
    return element;
  }

  if (!container || typeof container.querySelector !== "function") {
    return null;
  }

  try {
    const escaped =
      typeof CSS !== "undefined" && typeof CSS.escape === "function"
        ? CSS.escape(id)
        : id.replace(/["\\]/g, "\\$&");
    return container.querySelector(`#${escaped}`);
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
    // The circuit may be gone by the time the observer fires; that is not an error worth surfacing.
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

function prefersReducedMotion() {
  return (
    typeof window !== "undefined" &&
    typeof window.matchMedia === "function" &&
    window.matchMedia("(prefers-reduced-motion: reduce)").matches
  );
}

function topWithin(element, container) {
  const rect = element.getBoundingClientRect();
  if (!container) {
    return rect.top;
  }
  return rect.top - container.getBoundingClientRect().top;
}

/**
 * True when the scroll target has been scrolled all the way down. The last section cannot always
 * reach the reading line (a short final section, or a section shorter than the container), so the
 * bottom edge is the only signal that the reader has reached the end of the content.
 *
 * @param {Element|null} container the scroll container, or `null` for the viewport.
 */
function isAtScrollEnd(container) {
  let position;
  let size;
  let total;
  if (container) {
    position = container.scrollTop;
    size = container.clientHeight;
    total = container.scrollHeight;
  } else {
    const root = document.scrollingElement ?? document.documentElement;
    position = window.scrollY;
    size = window.innerHeight || root.clientHeight;
    total = root.scrollHeight;
  }

  // An element that does not overflow has no scroll range: it is always at its (only) position,
  // but that is not a reason to activate the last section.
  return total > size + SCROLL_END_TOLERANCE && position + size >= total - SCROLL_END_TOLERANCE;
}

/**
 * Binds one scroll spy: observes the item sections, reports the active value and handles the
 * smooth scroll a link click asks for. Calling it twice re-binds from scratch.
 *
 * @param {Element} root the `data-slot="scroll-spy"` nav element.
 * @param {object} dotnet the `DotNetObjectReference` of the `ScrollSpy`.
 * @param {object} options `{ items: [{ id, value, disabled }], containerSelector, offset,
 *   rootMargin, smoothScroll }`.
 */
export function bindScrollSpy(root, dotnet, options = {}) {
  if (!root || typeof root.addEventListener !== "function") {
    return;
  }

  unbindScrollSpy(root);

  const container = resolveContainer(options.containerSelector);
  const offset = toNumber(options.offset, 0);
  const rootMargin =
    typeof options.rootMargin === "string" && options.rootMargin.length > 0
      ? options.rootMargin
      : "0px 0px -60% 0px";
  const smooth = options.smoothScroll !== false;
  const items = Array.isArray(options.items) ? options.items : [];

  const values = new Map();
  const observed = [];
  for (const item of items) {
    if (!item || item === true || item.disabled === true) {
      continue;
    }
    const element = elementFor(item.id, container);
    if (!element) {
      continue;
    }
    values.set(element, typeof item.value === "string" && item.value.length > 0 ? item.value : item.id);
    observed.push(element);
  }

  const state = {
    container,
    values,
    observed,
    offset,
    smooth,
    active: null,
    ratios: new Map(),
    frame: 0,
    suppressUntil: 0,
    endTimer: 0,
  };

  const commit = (element) => {
    if (!element) {
      return;
    }

    const value = state.values.get(element);
    if (!value || value === state.active) {
      return;
    }

    state.active = value;
    notify(dotnet, "OnActiveIdChanged", value);
  };

  const reveal = () => {
    if (Date.now() < state.suppressUntil || state.observed.length === 0) {
      return;
    }

    // At the bottom the last section is flush with the end of the scroll range and may sit below
    // the reading line forever; report it anyway, or the reader who scrolled to the very end is
    // still told they are in the section before it.
    if (state.observed.length > 1 && isAtScrollEnd(container)) {
      commit(state.observed[state.observed.length - 1]);
      return;
    }

    let candidate = null;
    let candidateTop = Number.POSITIVE_INFINITY;
    for (const element of state.observed) {
      const ratio = state.ratios.get(element) ?? 0;
      if (ratio <= 0) {
        continue;
      }
      const top = topWithin(element, container);
      if (top < candidateTop) {
        candidate = element;
        candidateTop = top;
      }
    }

    // No section crosses the top line (the first/last section can sit outside the observer's
    // narrowed root): fall back to the last section whose top already passed the reading line.
    if (!candidate) {
      for (const element of state.observed) {
        const top = topWithin(element, container);
        if (top <= offset + 1 && top > -Number.MAX_SAFE_INTEGER) {
          if (!candidate || top > candidateTop) {
            candidate = element;
            candidateTop = top;
          }
        }
      }
    }

    // Still nothing: the viewport is above the first section, so the first link is the honest one.
    commit(candidate ?? state.observed[0]);
  };

  const scheduleReveal = () => {
    if (state.frame) {
      return;
    }
    state.frame = requestAnimationFrame(() => {
      state.frame = 0;
      reveal();
    });
  };

  let observer = null;
  if (typeof IntersectionObserver === "function") {
    observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          state.ratios.set(entry.target, entry.isIntersecting ? entry.intersectionRatio || 0.01 : 0);
        }
        scheduleReveal();
      },
      {
        root: container,
        rootMargin,
        threshold: [0, 0.1, 0.25, 0.5, 0.75, 1],
      },
    );

    for (const element of observed) {
      observer.observe(element);
    }
  }

  const onScroll = () => {
    // The observer may not fire when the container stops between thresholds; keep the fallback.
    scheduleReveal();
  };

  const scrollTarget = container ?? window;
  scrollTarget.addEventListener("scroll", onScroll, { passive: true });
  window.addEventListener("resize", onScroll, { passive: true });

  bindings.set(root, {
    state,
    observer,
    onScroll,
    scrollTarget,
  });

  reveal();
}

/**
 * Scrolls the bound container (or the viewport) to the section with `id`, applying the offset and
 * the preferred scroll behaviour. The observer stays quiet until the programmatic scroll settles.
 *
 * @param {Element} root the bound `data-slot="scroll-spy"` element.
 * @param {string} id the section element id.
 */
export function scrollTo(root, id) {
  const binding = root ? bindings.get(root) : null;
  if (!binding) {
    return;
  }

  const { state } = binding;
  const element = elementFor(id, state.container);
  if (!element) {
    return;
  }

  const behavior = state.smooth && !prefersReducedMotion() ? "smooth" : "auto";
  state.suppressUntil = Date.now() + 800;

  if (state.container) {
    const containerRect = state.container.getBoundingClientRect();
    const elementRect = element.getBoundingClientRect();
    const top = elementRect.top - containerRect.top + state.container.scrollTop - state.offset;
    state.container.scrollTo({ top: Math.max(0, top), behavior });
  } else {
    const top = element.getBoundingClientRect().top + window.scrollY - state.offset;
    window.scrollTo({ top: Math.max(0, top), behavior });
  }

  // The smooth scroll has no completion event everyone agrees on; re-arm the observer after a
  // short settle window and let it confirm the section the browser actually landed on.
  clearTimeout(state.endTimer);
  state.endTimer = setTimeout(() => {
    state.suppressUntil = 0;
    reveal();
  }, 900);
}

/**
 * Removes the observer and the listeners of a scroll spy. Safe to call for an element that was
 * never bound (or was already unbound).
 *
 * @param {Element} root the bound element.
 */
export function unbindScrollSpy(root) {
  const binding = root ? bindings.get(root) : null;
  if (!binding) {
    return;
  }

  binding.observer?.disconnect();
  binding.scrollTarget.removeEventListener("scroll", binding.onScroll);
  window.removeEventListener("resize", binding.onScroll);

  if (binding.state.frame) {
    cancelAnimationFrame(binding.state.frame);
    binding.state.frame = 0;
  }
  if (binding.state.endTimer) {
    clearTimeout(binding.state.endTimer);
    binding.state.endTimer = 0;
  }

  bindings.delete(root);
}
