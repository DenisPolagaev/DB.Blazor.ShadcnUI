// DB.Blazor.ShadcnUI — the carousel scrolling engine.
//
// shadcn/ui's carousel is a thin React wrapper around embla-carousel. A Blazor component library
// cannot ship a React-only dependency, so the port keeps the markup and the component API and lets
// the browser scroll: the `carousel-content` viewport is a real scroll container, paging is one
// `scrollTo` call, and the active slide is derived from item geometry instead of embla's internal
// translate. There is no global namespace and no dependency: the file is imported as an ES module.
//
// Contract (called from Carousel.razor.cs):
//   bindCarousel(viewport, dotnet, { orientation, align, loop, slidesToScroll })
//   scrollCarousel(viewport, "prev" | "next", options)
//   scrollCarouselTo(viewport, index, options)
//   unbindCarousel(viewport)
//
// Every function tolerates a missing viewport, a prerendered page and zero-size items. The RTL
// branch follows the scroll convention of the running engine (Chromium/Firefox expose negative
// `scrollLeft` in an RTL container; older engines count from the opposite edge).

const carouselBindings = new WeakMap();

/** Clamps `value` into `[min, max]`; a non-finite value collapses to `min`. */
function clamp(value, min, max) {
  const number = Number.isFinite(value) ? value : min;
  return Math.min(max, Math.max(min, number));
}

/** Reads the options object the Blazor side sends and drops everything that makes no sense. */
function normalizeOptions(options) {
  const source = options && typeof options === "object" ? options : {};
  const slides = Number(source.slidesToScroll);
  return {
    orientation: source.orientation === "vertical" ? "vertical" : "horizontal",
    align: source.align === "center" || source.align === "end" ? source.align : "start",
    loop: source.loop === true,
    slidesToScroll: Number.isFinite(slides) && slides >= 1 ? Math.floor(slides) : 1,
  };
}

/** True when the element inherits `direction: rtl` from the page or an ancestor. */
function isRtl(el) {
  const view = el?.ownerDocument?.defaultView;
  return Boolean(view?.getComputedStyle && view.getComputedStyle(el).direction === "rtl");
}

let rtlConvention;

/**
 * Detects how this engine reports `scrollLeft` in an RTL scroll container:
 *   "negative" — 0 at the inline start, negative towards the end (Chromium, Firefox);
 *   "reverse"  — the maximum at the inline start, 0 at the end (older WebKit);
 *   "default"  — 0 at the inline start, positive towards the end (legacy Edge).
 * The result is cached: it is a property of the engine, not of the element.
 */
function scrollConvention() {
  if (rtlConvention) {
    return rtlConvention;
  }

  if (typeof document === "undefined" || !document.body) {
    return "negative";
  }

  let convention = "negative";
  const probe = document.createElement("div");
  probe.setAttribute("dir", "rtl");
  probe.style.cssText =
    "position:absolute;top:-9999px;left:-9999px;width:2px;height:1px;overflow:scroll;visibility:hidden";
  const content = document.createElement("div");
  content.style.cssText = "width:8px;height:1px";
  probe.appendChild(content);

  try {
    document.body.appendChild(probe);
    probe.scrollLeft = 0;
    if (probe.scrollLeft > 0) {
      convention = "reverse";
    } else {
      probe.scrollLeft = -1;
      if (probe.scrollLeft >= 0) {
        convention = "default";
      }
    }
  } catch {
    // A sandboxed document may refuse the probe; the modern convention is the safe default.
  } finally {
    probe.remove?.();
  }

  rtlConvention = convention;
  return convention;
}

/** The `<div data-slot="carousel-item">` children of the flex track, in DOM order. */
function itemElements(viewport) {
  const track = viewport?.firstElementChild;
  if (!track) {
    return [];
  }

  return Array.from(track.children).filter((el) => el.getAttribute?.("data-slot") === "carousel-item");
}

/** The maximum scroll offset of the viewport along its axis. */
function scrollMax(viewport, orientation) {
  if (orientation === "vertical") {
    return Math.max(0, (viewport.scrollHeight || 0) - (viewport.clientHeight || 0));
  }
  return Math.max(0, (viewport.scrollWidth || 0) - (viewport.clientWidth || 0));
}

/** Position of the scroll container measured from its inline start, in CSS pixels. */
function scrollPosition(viewport, orientation, rtl) {
  const max = scrollMax(viewport, orientation);
  if (orientation === "vertical") {
    return clamp(viewport.scrollTop || 0, 0, max);
  }

  const left = viewport.scrollLeft || 0;
  if (!rtl) {
    return clamp(left, 0, max);
  }

  const convention = scrollConvention();
  const position = convention === "negative" ? -left : convention === "reverse" ? max - left : left;
  return clamp(position, 0, max);
}

/** The `scrollLeft`/`scrollTop` range the current engine accepts. */
function scrollBounds(viewport, orientation, rtl) {
  const max = scrollMax(viewport, orientation);
  if (orientation === "vertical" || !rtl) {
    return { min: 0, max };
  }
  return scrollConvention() === "negative" ? { min: -max, max: 0 } : { min: 0, max };
}

/**
 * Distance between an item's aligned edge and the viewport's aligned edge along the axis. Zero
 * means "this item is the current snap". The calculation is purely geometric, so it is written
 * once for LTR and RTL: only the aligned edges are mirrored.
 */
function edgeDelta(rect, view, orientation, rtl, align) {
  if (orientation === "vertical") {
    if (align === "end") {
      return rect.bottom - view.bottom;
    }
    if (align === "center") {
      return (rect.top + rect.bottom - view.top - view.bottom) / 2;
    }
    return rect.top - view.top;
  }

  if (rtl) {
    if (align === "end") {
      return rect.left - view.left;
    }
    if (align === "center") {
      return (rect.left + rect.right - view.left - view.right) / 2;
    }
    return rect.right - view.right;
  }

  if (align === "end") {
    return rect.right - view.right;
  }
  if (align === "center") {
    return (rect.left + rect.right - view.left - view.right) / 2;
  }
  return rect.left - view.left;
}

/**
 * Index of the slide whose snap is nearest the current scroll offset. The snap of a slide is its
 * aligned offset clamped to the scrollable range, which is how embla treats the first/last slide
 * with a partial view: the unreachable half of the distance does not count. Two slides can share a
 * clamped snap at the start (`align: "end"`) or a centre alignment; the earlier slide wins, which
 * keeps index 0 selected at rest.
 */
function nearestItemIndex(viewport, items, orientation, rtl, align) {
  if (items.length === 0) {
    return 0;
  }

  const view = viewport.getBoundingClientRect();
  const current = orientation === "vertical" ? viewport.scrollTop || 0 : viewport.scrollLeft || 0;
  const bounds = scrollBounds(viewport, orientation, rtl);
  let index = 0;
  let best = Infinity;
  for (let i = 0; i < items.length; i++) {
    const rect = items[i].getBoundingClientRect();
    if (rect.width === 0 && rect.height === 0) {
      // A hidden slide is not a snap candidate.
      continue;
    }

    const delta = scrollDelta(edgeDelta(rect, view, orientation, rtl, align), orientation, rtl);
    const distance = Math.abs(clamp(current + delta, bounds.min, bounds.max) - current);
    if (distance < best) {
      best = distance;
      index = i;
      if (best < 0.5) {
        // A snap is aligned: no other slide can be closer.
        break;
      }
    }
  }

  return index;
}

/**
 * Converts an edge distance into a delta of `scrollLeft`/`scrollTop`. In an RTL container the
 * "negative" and "reverse" engines count the offset from the opposite corner, which flips the sign
 * of the movement relative to a legacy "default" engine.
 */
function scrollDelta(delta, orientation, rtl) {
  if (orientation === "vertical" || !rtl) {
    return delta;
  }
  return scrollConvention() === "default" ? -delta : delta;
}

/** Converts a position measured from the inline start into a `scrollLeft` value. */
function positionToScroll(viewport, orientation, position) {
  if (orientation === "vertical" || !isRtl(viewport)) {
    return position;
  }

  const convention = scrollConvention();
  if (convention === "reverse") {
    return scrollMax(viewport, orientation) - position;
  }
  if (convention === "default") {
    return position;
  }
  return -position;
}

/** True when the user asked the platform to avoid motion. */
function prefersReducedMotion(viewport) {
  const view = viewport?.ownerDocument?.defaultView;
  return Boolean(view?.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches);
}

/** Scrolls to a raw `scrollLeft`/`scrollTop` value, smoothly unless reduced motion is requested. */
function scrollToOffset(viewport, orientation, offset) {
  const behavior = prefersReducedMotion(viewport) ? "auto" : "smooth";
  try {
    viewport.scrollTo(orientation === "vertical" ? { top: offset, behavior } : { left: offset, behavior });
  } catch {
    if (orientation === "vertical") {
      viewport.scrollTop = offset;
    } else {
      viewport.scrollLeft = offset;
    }
  }

  const binding = carouselBindings.get(viewport);
  if (binding) {
    scheduleReport(binding);
    scheduleSettle(binding);
  }
}

/** Scrolls by a delta relative to the current offset, clamped to the engine's range. */
function scrollBy(viewport, orientation, delta) {
  const rtl = orientation === "horizontal" && isRtl(viewport);
  const bounds = scrollBounds(viewport, orientation, rtl);
  const current = orientation === "vertical" ? viewport.scrollTop || 0 : viewport.scrollLeft || 0;
  scrollToOffset(viewport, orientation, clamp(current + delta, bounds.min, bounds.max));
}

/** The scroll offset change that aligns `item` with the viewport (engine units). */
function itemDelta(viewport, item, orientation, rtl, align) {
  if (!item || typeof item.getBoundingClientRect !== "function") {
    return 0;
  }

  const view = viewport.getBoundingClientRect();
  return scrollDelta(edgeDelta(item.getBoundingClientRect(), view, orientation, rtl, align), orientation, rtl);
}

/** Aligns one slide with the viewport, honouring the align option. */
function scrollToItem(viewport, item, orientation, align) {
  const rtl = orientation === "horizontal" && isRtl(viewport);
  scrollBy(viewport, orientation, itemDelta(viewport, item, orientation, rtl, align));
}

/** Computes the state the Blazor side mirrors: active snap index, canScrollPrev/Next. */
function readState(viewport, options) {
  const items = itemElements(viewport);
  if (items.length === 0) {
    return { index: 0, canPrev: false, canNext: false };
  }

  const orientation = options.orientation;
  const rtl = orientation === "horizontal" && isRtl(viewport);
  const position = scrollPosition(viewport, orientation, rtl);
  const max = scrollMax(viewport, orientation);
  const index = nearestItemIndex(viewport, items, orientation, rtl, options.align);

  if (max <= 1) {
    return { index, canPrev: false, canNext: false };
  }

  if (options.loop && items.length > 1) {
    return { index, canPrev: true, canNext: true };
  }

  return { index, canPrev: position > 1, canNext: position < max - 1 };
}

/** Pushes the state to Blazor, but only when it actually changed (the embla `select` event). */
function report(binding) {
  if (!binding || carouselBindings.get(binding.viewport) !== binding) {
    return;
  }

  const state = readState(binding.viewport, binding.options);
  if (
    state.index === binding.lastIndex &&
    state.canPrev === binding.lastCanPrev &&
    state.canNext === binding.lastCanNext
  ) {
    return;
  }

  binding.lastIndex = state.index;
  binding.lastCanPrev = state.canPrev;
  binding.lastCanNext = state.canNext;

  try {
    const promise = binding.dotnet?.invokeMethodAsync?.("OnScrollState", state.index, state.canPrev, state.canNext);
    promise?.catch?.(() => {});
  } catch {
    // A disconnected circuit or a disposed DotNetObjectReference: the markup is already correct.
  }
}

/** Coalesces scroll events into one report per animation frame. */
function scheduleReport(binding) {
  const view = binding?.viewport?.ownerDocument?.defaultView;
  if (!view?.requestAnimationFrame) {
    report(binding);
    return;
  }
  if (binding.frame) {
    return;
  }

  binding.frame = view.requestAnimationFrame(() => {
    binding.frame = 0;
    report(binding);
  });
}

/** Reports after the scroll came to rest in engines without the `scrollend` event. */
function scheduleSettle(binding) {
  const view = binding?.viewport?.ownerDocument?.defaultView;
  if (!view?.setTimeout) {
    return;
  }

  if (binding.settleTimer) {
    view.clearTimeout(binding.settleTimer);
  }

  binding.settleTimer = view.setTimeout(() => {
    binding.settleTimer = 0;
    report(binding);
  }, 120);
}

function clearSettle(binding) {
  if (!binding) {
    return;
  }

  const view = binding.viewport?.ownerDocument?.defaultView;
  if (binding.settleTimer && view?.clearTimeout) {
    view.clearTimeout(binding.settleTimer);
  }
  binding.settleTimer = 0;
}

/**
 * Wires a carousel viewport for the lifetime of the component: a rAF-throttled `scroll` listener,
 * `scrollend` (when the engine has it) and a ResizeObserver for viewport/item size changes. Safe
 * to call again for the same element: the previous binding is removed first.
 */
export function bindCarousel(viewport, dotnet, options = {}) {
  if (!viewport || typeof viewport.addEventListener !== "function") {
    return;
  }

  unbindCarousel(viewport);

  const binding = {
    viewport,
    dotnet,
    options: normalizeOptions(options),
    frame: 0,
    settleTimer: 0,
    lastIndex: -1,
    lastCanPrev: null,
    lastCanNext: null,
    observer: null,
    onScroll: null,
    onScrollEnd: null,
    onResize: null,
  };
  carouselBindings.set(viewport, binding);

  binding.onScroll = () => {
    scheduleReport(binding);
    scheduleSettle(binding);
  };
  binding.onScrollEnd = () => {
    clearSettle(binding);
    report(binding);
  };
  binding.onResize = () => scheduleReport(binding);

  viewport.addEventListener("scroll", binding.onScroll, { passive: true });
  viewport.addEventListener("scrollend", binding.onScrollEnd);

  if (typeof ResizeObserver === "function") {
    binding.observer = new ResizeObserver(binding.onResize);
    binding.observer.observe(viewport);
    const track = viewport.firstElementChild;
    if (track) {
      binding.observer.observe(track);
    }
  }

  // Report the initial position once layout is available: that is what enables the arrows and
  // fires the first SelectedIndexChanged, embla's "reInit".
  scheduleReport(binding);
}

/** Disconnects everything `bindCarousel` attached. Safe when the viewport was never bound. */
export function unbindCarousel(viewport) {
  const binding = carouselBindings.get(viewport);
  if (!binding) {
    return;
  }

  carouselBindings.delete(viewport);
  clearSettle(binding);

  const view = viewport.ownerDocument?.defaultView;
  if (binding.frame && view?.cancelAnimationFrame) {
    view.cancelAnimationFrame(binding.frame);
  }

  try {
    viewport.removeEventListener("scroll", binding.onScroll);
    viewport.removeEventListener("scrollend", binding.onScrollEnd);
  } catch {
    // The element is already gone (prerender replacement, page teardown).
  }

  binding.observer?.disconnect?.();
  binding.observer = null;
  binding.dotnet = null;
}

/**
 * Pages the carousel by `slidesToScroll` slides. With `loop` enabled, next on the last snap wraps
 * to the first slide and prev on the first wraps to the last as a single smooth scroll — no slide
 * is cloned (see the deviation note on the Carousel component).
 */
export function scrollCarousel(viewport, direction, options) {
  if (!viewport || typeof viewport.getBoundingClientRect !== "function") {
    return;
  }

  const binding = carouselBindings.get(viewport);
  const opts = normalizeOptions(options ?? binding?.options);
  const items = itemElements(viewport);
  if (items.length === 0) {
    return;
  }

  const orientation = opts.orientation;
  const rtl = orientation === "horizontal" && isRtl(viewport);
  const max = scrollMax(viewport, orientation);
  const step = direction === "prev" || direction === "previous" || direction === -1 ? -1 : 1;

  if (max <= 1) {
    return;
  }

  if (opts.loop && items.length > 1) {
    const position = scrollPosition(viewport, orientation, rtl);
    if (step > 0 && position >= max - 1) {
      scrollToOffset(viewport, orientation, positionToScroll(viewport, orientation, 0));
      return;
    }
    if (step < 0 && position <= 1) {
      scrollToOffset(viewport, orientation, positionToScroll(viewport, orientation, max));
      return;
    }
  }

  const index = nearestItemIndex(viewport, items, orientation, rtl, opts.align);
  let target = clamp(index + (step * opts.slidesToScroll), 0, items.length - 1);
  let delta = itemDelta(viewport, items[target], orientation, rtl, opts.align);

  // A partially visible first/last slide can share its clamped snap with its neighbour (align
  // "end" at rest, a centre alignment at an edge). Skipping such a duplicate keeps every click a
  // visible move instead of a silent no-op.
  for (let guard = 0; guard < items.length && Math.abs(delta) < 1; guard++) {
    const next = target + step;
    if (next < 0 || next >= items.length) {
      break;
    }

    target = next;
    delta = itemDelta(viewport, items[target], orientation, rtl, opts.align);
  }

  if (Math.abs(delta) < 1) {
    return;
  }

  scrollBy(viewport, orientation, delta);
}

/** Scrolls to one slide index (the embla `scrollTo` equivalent), clamped to the slide range. */
export function scrollCarouselTo(viewport, index, options) {
  if (!viewport || typeof viewport.getBoundingClientRect !== "function") {
    return;
  }

  const binding = carouselBindings.get(viewport);
  const opts = normalizeOptions(options ?? binding?.options);
  const items = itemElements(viewport);
  if (items.length === 0) {
    return;
  }

  const target = clamp(Math.round(Number(index) || 0), 0, items.length - 1);
  scrollToItem(viewport, items[target], opts.orientation, opts.align);
}
