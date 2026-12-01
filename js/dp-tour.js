// DB.Blazor.ShadcnUI — target highlighting and card placement for the Tour family.
//
// The component owns the step state machine; this module owns the browser work a Blazor render
// cannot express: resolving the step selector, scrolling the target into view, cutting the overlay
// around it, positioning the card and its arrow, keeping both in place on resize/scroll, trapping
// Tab and reporting Escape/arrow keys and outside presses to .NET.
//
// There is no global namespace and no dependency: the file is an ES module. bindTour is idempotent
// (a second call re-binds from scratch) and unbindTour is safe for an element that was never bound.

const bindings = new WeakMap();

const CARD_SELECTOR = '[data-slot="tour-card"]';
const ARROW_SELECTOR = '[data-slot="tour-arrow"]';
const EDGE = 12;
const MARGIN = 8;

function notify(dotnet, method, ...args) {
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function") {
    return;
  }

  try {
    const result = dotnet.invokeMethodAsync(method, ...args);
    // A closed circuit while the tour is open is not an error worth surfacing.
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

function resolveTarget(selector) {
  if (typeof selector !== "string" || selector.length === 0) {
    return null;
  }

  try {
    return document.querySelector(selector);
  } catch {
    return null;
  }
}

function visibleRect(element) {
  if (!element || element.nodeType !== 1) {
    return null;
  }

  const style = window.getComputedStyle(element);
  if (style.display === "none" || style.visibility === "hidden") {
    return null;
  }

  const rect = element.getBoundingClientRect();
  return rect.width > 0 && rect.height > 0 ? rect : null;
}

function padded(rect, padding) {
  const pad = Number(padding);
  const amount = Number.isFinite(pad) && pad > 0 ? pad : 0;
  return {
    left: rect.left - amount,
    top: rect.top - amount,
    right: rect.right + amount,
    bottom: rect.bottom + amount,
    width: rect.width + amount * 2,
    height: rect.height + amount * 2,
  };
}

function clamp(value, minimum, maximum) {
  if (maximum < minimum) {
    return minimum;
  }
  return Math.min(Math.max(value, minimum), maximum);
}

function scrollIntoView(target) {
  const rect = visibleRect(target);
  if (!rect) {
    return;
  }

  const visible =
    rect.top >= 72 &&
    rect.left >= 0 &&
    rect.bottom <= (window.innerHeight || 0) - 72 &&
    rect.right <= (window.innerWidth || 0) - 0;

  if (!visible && typeof target.scrollIntoView === "function") {
    target.scrollIntoView({
      block: "center",
      inline: "nearest",
      behavior: prefersReducedMotion() ? "auto" : "smooth",
    });
  }
}

function chooseSide(requested, rect, card) {
  const viewportWidth = window.innerWidth || 0;
  const viewportHeight = window.innerHeight || 0;
  const spaces = {
    top: rect.top,
    bottom: viewportHeight - rect.bottom,
    left: rect.left,
    right: viewportWidth - rect.right,
  };
  const sizes = {
    top: card.height,
    bottom: card.height,
    left: card.width,
    right: card.width,
  };

  if (requested && requested !== "auto" && spaces[requested] !== undefined) {
    return requested;
  }

  const fits = ["bottom", "top", "right", "left"].filter(
    (side) => spaces[side] >= sizes[side] + EDGE + MARGIN,
  );
  if (fits.length > 0) {
    return fits.reduce((best, side) => (spaces[side] > spaces[best] ? side : best));
  }

  return ["bottom", "top", "right", "left"].reduce((best, side) =>
    spaces[side] > spaces[best] ? side : best,
  );
}

function placeCard(card, arrow, rect, requested) {
  const viewportWidth = window.innerWidth || 0;
  const viewportHeight = window.innerHeight || 0;
  const style = window.getComputedStyle(card);
  const width = card.offsetWidth || parseFloat(style.width) || 320;
  const height = card.offsetHeight || parseFloat(style.height) || 180;
  const cardRect = { width, height };

  let side = "bottom";
  let left = 0;
  let top = 0;

  if (rect) {
    side = chooseSide(requested, rect, cardRect);
    if (side === "top") {
      left = rect.left + rect.width / 2 - width / 2;
      top = rect.top - height - EDGE;
    } else if (side === "left") {
      left = rect.left - width - EDGE;
      top = rect.top + rect.height / 2 - height / 2;
    } else if (side === "right") {
      left = rect.right + EDGE;
      top = rect.top + rect.height / 2 - height / 2;
    } else {
      left = rect.left + rect.width / 2 - width / 2;
      top = rect.bottom + EDGE;
    }
  } else {
    left = (viewportWidth - width) / 2;
    top = (viewportHeight - height) / 2;
  }

  left = clamp(left, MARGIN, viewportWidth - width - MARGIN);
  top = clamp(top, MARGIN, viewportHeight - height - MARGIN);

  card.style.position = "fixed";
  card.style.left = `${Math.round(left)}px`;
  card.style.top = `${Math.round(top)}px`;
  card.style.visibility = "visible";
  card.dataset.side = side;

  if (!arrow) {
    return side;
  }

  const arrowSize = arrow.offsetWidth || 10;
  arrow.style.left = "";
  arrow.style.right = "";
  arrow.style.top = "";
  arrow.style.bottom = "";

  if (rect) {
    if (side === "top" || side === "bottom") {
      const center = rect.left + rect.width / 2 - left - arrowSize / 2;
      arrow.style.left = `${Math.round(clamp(center, MARGIN, width - arrowSize - MARGIN))}px`;
      arrow.style[side === "top" ? "bottom" : "top"] = `${-arrowSize / 2}px`;
    } else {
      const center = rect.top + rect.height / 2 - top - arrowSize / 2;
      arrow.style.top = `${Math.round(clamp(center, MARGIN, height - arrowSize - MARGIN))}px`;
      arrow.style[side === "left" ? "right" : "left"] = `${-arrowSize / 2}px`;
    }
  }

  return side;
}

function maskFor(rect) {
  if (!rect) {
    return "none";
  }

  const viewportWidth = window.innerWidth || 0;
  const viewportHeight = window.innerHeight || 0;
  const x = Math.max(0, Math.min(rect.left, viewportWidth));
  const y = Math.max(0, Math.min(rect.top, viewportHeight));
  const width = Math.max(0, Math.min(rect.width, viewportWidth - x));
  const height = Math.max(0, Math.min(rect.height, viewportHeight - y));

  // A single polygon that covers the viewport and skips the target rectangle. Four points for the
  // outside and four for the hole; the leading/trailing edges meet at the top-left corner.
  return `polygon(0 0, 0 100%, ${x}px 100%, ${x}px ${y}px, ${x + width}px ${y}px, ${x + width}px ${y + height}px, ${x}px ${y + height}px, ${x}px 100%, 100% 100%, 100% 0)`;
}

function tabbable(card) {
  if (!card || typeof card.querySelectorAll !== "function") {
    return [];
  }

  return Array.from(
    card.querySelectorAll(
      'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])',
    ),
  ).filter((element) => !element.hidden && element.getAttribute("aria-hidden") !== "true");
}

/**
 * Binds one tour card to its step. Calling it twice re-binds from scratch.
 *
 * @param {Element} card the `data-slot="tour-card"` element.
 * @param {Element|null} overlay the `data-slot="tour-overlay"` element, or null/absent.
 * @param {object} dotnet the `DotNetObjectReference` of the `Tour` component.
 * @param {object} options `{ index, dismissible, overlay, steps: [{ selector, placement, padding,
 *   disableInteraction }] }`.
 */
export function bindTour(card, overlay, dotnet, options = {}) {
  if (!card || typeof card.addEventListener !== "function") {
    return;
  }

  unbindTour(card);

  const steps = Array.isArray(options.steps) ? options.steps : [];
  const index = Number.isInteger(options.index) ? options.index : 0;
  const step = steps[index];
  const dismissible = options.dismissible !== false;
  const overlayElement = overlay && overlay.nodeType === 1 ? overlay : null;

  const state = {
    card,
    overlay: overlayElement,
    dotnet,
    step,
    dismissible,
    suppressOutsideUntil: Date.now() + 250,
    frame: 0,
    disposed: false,
  };

  const target = resolveTarget(step?.selector);
  if (!target && step?.selector) {
    notify(dotnet, "OnTargetMissingAsync", step.selector);
  }

  if (target) {
    scrollIntoView(target);
  }

  const reposition = () => {
    if (state.disposed) {
      return;
    }

    const rect = target ? padded(visibleRect(target) ?? target.getBoundingClientRect(), step?.padding) : null;
    if (!rect) {
      placeCard(card, card.querySelector(ARROW_SELECTOR), null, "auto");
      if (state.overlay) {
        state.overlay.style.clipPath = "none";
        state.overlay.style.pointerEvents = "auto";
      }
      return;
    }

    placeCard(card, card.querySelector(ARROW_SELECTOR), rect, step?.placement);
    if (state.overlay) {
      state.overlay.style.clipPath = maskFor(rect);
      state.overlay.style.pointerEvents = step?.disableInteraction === true ? "none" : "auto";
    }
  };

  const schedule = () => {
    if (state.frame || state.disposed) {
      return;
    }
    state.frame = requestAnimationFrame(() => {
      state.frame = 0;
      reposition();
    });
  };

  const onKeyDown = (event) => {
    if (event.key === "Escape") {
      if (dismissible) {
        event.preventDefault();
        notify(dotnet, "OnShortcutAsync", "Escape");
      }
      return;
    }

    if (event.key === "ArrowRight" || event.key === "ArrowDown" || event.key === "PageDown") {
      event.preventDefault();
      notify(dotnet, "OnShortcutAsync", event.key);
      return;
    }

    if (event.key === "ArrowLeft" || event.key === "ArrowUp" || event.key === "PageUp") {
      event.preventDefault();
      notify(dotnet, "OnShortcutAsync", event.key);
      return;
    }

    if (event.key !== "Tab" || event.altKey || event.ctrlKey || event.metaKey) {
      return;
    }

    const items = tabbable(card);
    if (items.length === 0) {
      event.preventDefault();
      card.focus?.({ preventScroll: true });
      return;
    }

    const first = items[0];
    const last = items[items.length - 1];
    if (!event.shiftKey && document.activeElement === last) {
      event.preventDefault();
      first.focus({ preventScroll: true });
    } else if (event.shiftKey && document.activeElement === first) {
      event.preventDefault();
      last.focus({ preventScroll: true });
    }
  };

  const onPointerDown = (event) => {
    if (!dismissible || Date.now() < state.suppressOutsideUntil) {
      return;
    }

    const clicked = event.target;
    if (card.contains(clicked) || (target && target.contains(clicked))) {
      return;
    }

    notify(dotnet, "OnOutsideClickAsync");
  };

  const onScroll = () => schedule();
  const onResize = () => schedule();

  document.addEventListener("keydown", onKeyDown);
  document.addEventListener("pointerdown", onPointerDown, true);
  window.addEventListener("scroll", onScroll, { passive: true });
  window.addEventListener("resize", onResize, { passive: true });

  state.listeners = { onKeyDown, onPointerDown, onScroll, onResize };
  bindings.set(card, state);

  reposition();

  const items = tabbable(card);
  if (items.length > 0) {
    items[0].focus({ preventScroll: true });
  } else {
    card.focus?.({ preventScroll: true });
  }
}

/**
 * Removes the listeners and the pending frame of a tour card. Safe to call for an element that was
 * never bound, or was already unbound.
 *
 * @param {Element} card the `data-slot="tour-card"` element.
 */
export function unbindTour(card) {
  const state = card ? bindings.get(card) : null;
  if (!state) {
    return;
  }

  state.disposed = true;
  if (state.frame) {
    cancelAnimationFrame(state.frame);
  }

  const { onKeyDown, onPointerDown, onScroll, onResize } = state.listeners ?? {};
  document.removeEventListener("keydown", onKeyDown);
  document.removeEventListener("pointerdown", onPointerDown, true);
  window.removeEventListener("scroll", onScroll);
  window.removeEventListener("resize", onResize);

  if (state.overlay) {
    state.overlay.style.clipPath = "";
    state.overlay.style.pointerEvents = "";
  }

  bindings.delete(card);
}

/** The card selector, exported so hosts and tests do not duplicate the string. */
export const TOUR_CARD_SELECTOR = CARD_SELECTOR;
