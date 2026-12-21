// DB.Blazor.ShadcnUI — the carousel scrolling engine.
//
// shadcn/ui's carousel is a thin React wrapper around embla-carousel. A Blazor component library
// cannot ship a React-only dependency, so the port keeps the markup and the component API and lets
// the browser scroll: the `carousel-content` viewport is a real scroll container, paging is one
// programmatic scroll, and the active slide is derived from item geometry instead of embla's
// internal translate. There is no global namespace and no dependency: the file is imported as an
// ES module.
//
// Contract (called from Carousel.razor.cs):
//   bindCarousel(viewport, dotnet, options)
//   scrollCarousel(viewport, "prev" | "next", options)
//   scrollCarouselTo(viewport, index, options)
//   unbindCarousel(viewport)
//
// Every function tolerates a missing viewport, a prerendered page and zero-size items. The RTL
// branch follows the scroll convention of the running engine (Chromium/Firefox expose negative
// `scrollLeft` in an RTL container; older engines count from the opposite edge).
//
// The embla options that have no CSS equivalent are reproduced here:
//   - `loop`: the edge slides are cloned in the DOM (the same technique embla uses) so the wrap is
//     visually continuous; the module recentres by exactly one slide set at rest. Clones are
//     `aria-hidden` + `inert` and never reach Blazor's render tree.
//   - `duration`: a requestAnimationFrame scroll animation with embla's easeOutQuart curve; without
//     it the module uses the platform's smooth scrolling.
//   - `dragFree`: no snap alignment on the items (the Tailwind snap utilities are dropped by the
//     component) and page steps stop on a clamped edge snap instead of skipping it.
//   - `skipSnaps`: skip item snaps that cannot move the viewport (clamped duplicates), so every
//     arrow/key step is visible.
//   - `containScroll`: `trimSnaps` reports one snap per reachable offset, `keepSnaps` one per slide.
//   - autoplay (the `embla-carousel-autoplay` plugin): delay, stop on interaction, stop on hover,
//     pause in a hidden tab and honour `prefers-reduced-motion`.

const carouselBindings = new WeakMap();

// Clones are marked so the module can tell its own copies from the rendered slides.
const CLONE_ATTRIBUTE = "data-carousel-clone";

/** Clamps `value` into `[min, max]`; a non-finite value collapses to `min`. */
function clamp(value, min, max) {
  const number = Number.isFinite(value) ? value : min;
  return Math.min(max, Math.max(min, number));
}

/** Reads the options object the Blazor side sends and drops everything that makes no sense. */
function normalizeOptions(options) {
  const source = options && typeof options === "object" ? options : {};
  const slides = Number(source.slidesToScroll);
  const duration = source.duration === null || source.duration === undefined ? NaN : Number(source.duration);
  const delay = Number(source.autoPlayDelay);

  return {
    orientation: source.orientation === "vertical" ? "vertical" : "horizontal",
    align: source.align === "center" || source.align === "end" ? source.align : "start",
    loop: source.loop === true,
    slidesToScroll: Number.isFinite(slides) && slides >= 1 ? Math.floor(slides) : 1,
    dragFree: source.dragFree === true,
    duration: Number.isFinite(duration) && duration >= 0 ? duration : null,
    skipSnaps: source.skipSnaps === true,
    containScroll: source.containScroll === "keepSnaps" ? "keepSnaps" : "trimSnaps",
    autoPlay: source.autoPlay === true,
    autoPlayDelay: Number.isFinite(delay) && delay > 0 ? delay : 4000,
    stopOnInteraction: source.stopOnInteraction !== false,
    stopOnMouseEnter: source.stopOnMouseEnter === true,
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

/** The slides Blazor rendered, without the loop clones this module added. */
function nativeItemElements(viewport) {
  return itemElements(viewport).filter((el) => !el.hasAttribute?.(CLONE_ATTRIBUTE));
}

/** The loop clones (one full slide set before and after the rendered slides). */
function loopClones(viewport) {
  const track = viewport?.firstElementChild;
  return track ? Array.from(track.querySelectorAll(`[${CLONE_ATTRIBUTE}]`)) : [];
}

/** The last scroll offset the engine accepts along the axis. */
function scrollMax(viewport, orientation) {
  if (orientation === "vertical") {
    return Math.max(0, (viewport.scrollHeight || 0) - (viewport.clientHeight || 0));
  }
  return Math.max(0, (viewport.scrollWidth || 0) - (viewport.clientWidth || 0));
}

/** The engine's own `scrollLeft`/`scrollTop` value, without RTL normalisation. */
function currentRawOffset(viewport, orientation) {
  return orientation === "vertical" ? viewport.scrollTop || 0 : viewport.scrollLeft || 0;
}

function setRawOffset(viewport, orientation, offset) {
  if (orientation === "vertical") {
    viewport.scrollTop = offset;
  } else {
    viewport.scrollLeft = offset;
  }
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
 * The box a slide is aligned by: its border box without the inline start/end padding.
 *
 * The shadcn item carries the gap as padding (`-ml-4` on the track, `pl-4` on the item), so the
 * border box is one gap wider than the slide content. Aligning the border box would leave every
 * later slide inset by that gap and clipped at the opposite edge; aligning the content box makes a
 * page step land exactly on the next slide, which is what embla does.
 */
function slideBox(item, orientation) {
  const rect = item.getBoundingClientRect();
  const view = item.ownerDocument?.defaultView;
  const style = view?.getComputedStyle?.(item);
  if (!style) {
    return rect;
  }

  const vertical = orientation === "vertical";
  const start = parseFloat(vertical ? style.paddingTop : style.paddingLeft) || 0;
  const end = parseFloat(vertical ? style.paddingBottom : style.paddingRight) || 0;
  return {
    left: rect.left + (vertical ? 0 : start),
    right: rect.right - (vertical ? 0 : end),
    top: rect.top + (vertical ? start : 0),
    bottom: rect.bottom - (vertical ? end : 0),
    width: Math.max(0, rect.width - (vertical ? 0 : start + end)),
    height: Math.max(0, rect.height - (vertical ? start + end : 0)),
  };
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
    const rect = slideBox(items[i], orientation);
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

/** embla's scroll easing (`easeOutQuart`). */
function easeOutQuart(progress) {
  return 1 - Math.pow(1 - progress, 4);
}

/** A logical position (from the inline start) written without animation. */
function setLogicalPosition(binding, position) {
  const { viewport, options } = binding;
  const offset = positionToScroll(viewport, options.orientation, position);
  setRawOffset(viewport, options.orientation, offset);
}

/** Logical start edge of an element relative to the track, monotonic in DOM order for both axes. */
function logicalStart(element, orientation, rtl) {
  const rect = element.getBoundingClientRect();
  if (orientation === "vertical") {
    return rect.top;
  }
  return rtl ? -rect.right : rect.left;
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

function cancelAnimation(binding) {
  if (!binding?.animation) {
    return;
  }

  const view = binding.viewport?.ownerDocument?.defaultView;
  if (binding.animation.frame && view?.cancelAnimationFrame) {
    view.cancelAnimationFrame(binding.animation.frame);
  }
  binding.animation = null;
}

/** A context the module can scroll even when `bindCarousel` never ran (a hand-written host). */
function ephemeralContext(viewport, options) {
  return {
    viewport,
    options: normalizeOptions(options),
    ephemeral: true,
    dotnet: null,
    frame: 0,
    settleTimer: 0,
    animation: null,
    loopSetWidth: 0,
    loopRealCount: 0,
    disposed: false,
  };
}

function isLive(binding) {
  return Boolean(binding) && !binding.ephemeral && !binding.disposed && carouselBindings.get(binding.viewport) === binding;
}

/**
 * Scrolls to a raw `scrollLeft`/`scrollTop` value. With the `duration` option the move is animated
 * on requestAnimationFrame; otherwise the platform's smooth scrolling is used (or an instant jump
 * when the reader prefers reduced motion).
 */
function scrollToOffset(context, offset, behavior = "smooth") {
  const { viewport, options } = context;
  const orientation = options.orientation;

  if (behavior === "smooth" && !prefersReducedMotion(viewport) && options.duration !== null && options.duration > 0) {
    animateScrollOffset(context, offset, options.duration);
    return;
  }

  const nativeBehavior = prefersReducedMotion(viewport) || behavior !== "smooth" ? "auto" : "smooth";
  try {
    viewport.scrollTo(orientation === "vertical" ? { top: offset, behavior: nativeBehavior } : { left: offset, behavior: nativeBehavior });
  } catch {
    setRawOffset(viewport, orientation, offset);
  }

  if (isLive(context)) {
    scheduleReport(context);
    scheduleSettle(context);
  }
}

/** Animates one scroll offset for `duration` ms (embla's `duration` option, in milliseconds). */
function animateScrollOffset(context, offset, duration) {
  const { viewport, options } = context;
  const orientation = options.orientation;
  const view = viewport.ownerDocument?.defaultView;
  cancelAnimation(context);

  if (!view?.requestAnimationFrame || !(duration > 0) || prefersReducedMotion(viewport)) {
    setRawOffset(viewport, orientation, offset);
    if (isLive(context)) {
      settle(context);
    }
    return;
  }

  const from = currentRawOffset(viewport, orientation);
  const start = view.performance?.now?.() ?? Date.now();
  const animation = { frame: 0 };
  context.animation = animation;

  const step = (now) => {
    if (context.animation !== animation || context.disposed) {
      return;
    }

    const progress = Math.min(1, (now - start) / duration);
    setRawOffset(viewport, orientation, from + (offset - from) * easeOutQuart(progress));
    if (progress < 1) {
      animation.frame = view.requestAnimationFrame(step);
      return;
    }

    context.animation = null;
    if (isLive(context)) {
      settle(context);
    }
  };

  animation.frame = view.requestAnimationFrame(step);
}

/** Scrolls by a delta relative to the current offset, clamped to the engine's range. */
function scrollBy(context, delta, behavior = "smooth") {
  const { viewport, options } = context;
  const orientation = options.orientation;
  const rtl = orientation === "horizontal" && isRtl(viewport);
  const bounds = scrollBounds(viewport, orientation, rtl);
  const current = currentRawOffset(viewport, orientation);
  scrollToOffset(context, clamp(current + delta, bounds.min, bounds.max), behavior);
}

/** The scroll offset change that aligns `item` with the viewport (engine units). */
function itemDelta(viewport, item, orientation, rtl, align) {
  if (!item || typeof item.getBoundingClientRect !== "function") {
    return 0;
  }

  const view = viewport.getBoundingClientRect();
  return scrollDelta(edgeDelta(slideBox(item, orientation), view, orientation, rtl, align), orientation, rtl);
}

/** Aligns one slide with the viewport, honouring the align option. */
function scrollToItem(context, item, behavior = "smooth") {
  const { viewport, options } = context;
  const rtl = options.orientation === "horizontal" && isRtl(viewport);
  scrollBy(context, itemDelta(viewport, item, options.orientation, rtl, options.align), behavior);
}

/** Aligns one slide instantly (used when the loop clones are (re)built). */
function alignToItemInstantly(binding, item) {
  const { viewport, options } = binding;
  const rtl = options.orientation === "horizontal" && isRtl(viewport);
  const bounds = scrollBounds(viewport, options.orientation, rtl);
  const delta = itemDelta(viewport, item, options.orientation, rtl, options.align);
  setRawOffset(viewport, options.orientation, clamp(currentRawOffset(viewport, options.orientation) + delta, bounds.min, bounds.max));
}

/** Copies one slide for the loop seam: inert and out of the accessibility tree. */
function cloneItem(item) {
  const clone = item.cloneNode(true);
  clone.setAttribute(CLONE_ATTRIBUTE, "");
  clone.setAttribute("aria-hidden", "true");
  clone.setAttribute("inert", "");
  clone.removeAttribute("id");
  for (const element of clone.querySelectorAll?.("[id]") ?? []) {
    element.removeAttribute("id");
  }
  return clone;
}

/** Removes the loop clones; safe when there were none. */
function removeLoopClones(viewport) {
  for (const clone of loopClones(viewport)) {
    clone.remove();
  }
}

/** Distance between two neighbouring slide sets, in CSS pixels. */
function measureSetWidth(binding, realItems) {
  const clones = loopClones(binding.viewport);
  if (!clones.length || !realItems.length) {
    return 0;
  }

  const { options, viewport } = binding;
  const rtl = options.orientation === "horizontal" && isRtl(viewport);
  return Math.abs(
    logicalStart(realItems[0], options.orientation, rtl) - logicalStart(clones[0], options.orientation, rtl),
  );
}

/**
 * Clones the rendered slides before and after the real set and starts on the real one. A full set
 * on both sides means a page step always has a neighbour, so the seam is one ordinary slide away.
 * `index` is the real slide to align (used when the slide list changed under the carousel).
 */
function setupLoop(binding, { index = 0 } = {}) {
  const { viewport, options } = binding;
  removeLoopClones(viewport);
  binding.loopRealCount = 0;
  binding.loopSetWidth = 0;

  if (!options.loop) {
    return;
  }

  const track = viewport.firstElementChild;
  if (!track) {
    return;
  }

  const items = nativeItemElements(viewport);
  if (items.length < 2) {
    return;
  }

  const before = items.map(cloneItem);
  const after = items.map(cloneItem);
  for (const clone of before) {
    track.insertBefore(clone, items[0]);
  }
  for (const clone of after) {
    track.appendChild(clone);
  }

  binding.loopRealCount = items.length;
  const width = measureSetWidth(binding, items);
  if (!(width > 0)) {
    // A hidden carousel has no geometry yet: drop the clones but remember the slide count so the
    // mutation observer does not rebuild them on its own insertions. A resize retries.
    removeLoopClones(viewport);
    return;
  }

  binding.loopSetWidth = width;
  setLogicalPosition(binding, width);

  const all = itemElements(viewport);
  const target = all[items.length + clamp(Math.round(Number(index) || 0), 0, items.length - 1)];
  if (target) {
    alignToItemInstantly(binding, target);
  }

  binding.lastIndex = -1;
  binding.lastCanPrev = null;
  binding.lastCanNext = null;
  binding.lastSnaps = "";
}

/** Moves a rest position in the clone bands back onto the real set, one set width at a time. */
function recenterLoop(binding) {
  const width = binding.loopSetWidth;
  if (!binding.options.loop || !(width > 0)) {
    return false;
  }

  const { viewport, options } = binding;
  const rtl = options.orientation === "horizontal" && isRtl(viewport);
  const position = scrollPosition(viewport, options.orientation, rtl);

  if (position < width - 0.5) {
    setLogicalPosition(binding, position + width);
    return true;
  }

  if (position >= width * 2 - 0.5) {
    setLogicalPosition(binding, position - width);
    return true;
  }

  return false;
}

/** Keeps the measured set width current when the slides or the viewport resize. */
function refreshLoopWidth(binding) {
  if (!binding.options.loop || !binding.loopRealCount) {
    return;
  }

  const items = nativeItemElements(binding.viewport);
  if (items.length !== binding.loopRealCount) {
    return;
  }

  const width = measureSetWidth(binding, items);
  if (width > 0) {
    binding.loopSetWidth = width;
  }
}

/** The real slide nearest the current rest position, independent of the clone bands. */
function currentRealIndex(binding) {
  const items = itemElements(binding.viewport);
  if (!items.length) {
    return 0;
  }

  const { viewport, options } = binding;
  const rtl = options.orientation === "horizontal" && isRtl(viewport);
  const raw = nearestItemIndex(viewport, items, options.orientation, rtl, options.align);
  const count = binding.loopRealCount || items.length;
  return ((raw % count) + count) % count;
}

/** Computes the state the Blazor side mirrors: active snap index, canScrollPrev/Next. */
function readState(binding) {
  const { viewport, options } = binding;
  const items = itemElements(viewport);
  if (items.length === 0) {
    return { index: 0, canPrev: false, canNext: false };
  }

  const orientation = options.orientation;
  const rtl = orientation === "horizontal" && isRtl(viewport);
  const position = scrollPosition(viewport, orientation, rtl);
  const max = scrollMax(viewport, orientation);
  const rawIndex = nearestItemIndex(viewport, items, orientation, rtl, options.align);
  const realCount = binding.loopRealCount || items.length;
  const index = options.loop && binding.loopSetWidth > 0 ? ((rawIndex % realCount) + realCount) % realCount : rawIndex;

  if (options.loop && realCount > 1) {
    return { index, canPrev: true, canNext: true };
  }

  if (max <= 1) {
    return { index, canPrev: false, canNext: false };
  }

  return { index, canPrev: position > 1, canNext: position < max - 1 };
}

/** One snap per reachable rest position (`trimSnaps`) or per slide (`keepSnaps`). */
function computeSnapIndices(binding) {
  const { viewport, options } = binding;
  const items = itemElements(viewport);
  const realCount = binding.loopRealCount || items.length;

  if (options.loop && binding.loopSetWidth > 0) {
    return Array.from({ length: realCount }, (_, index) => index);
  }

  const orientation = options.orientation;
  const rtl = orientation === "horizontal" && isRtl(viewport);
  const view = viewport.getBoundingClientRect();
  const current = currentRawOffset(viewport, orientation);
  const bounds = scrollBounds(viewport, orientation, rtl);
  const snaps = [];
  const seen = new Set();

  for (let i = 0; i < items.length; i++) {
    const rect = slideBox(items[i], orientation);
    if (rect.width === 0 && rect.height === 0) {
      continue;
    }

    const delta = scrollDelta(edgeDelta(rect, view, orientation, rtl, options.align), orientation, rtl);
    const target = Math.round(clamp(current + delta, bounds.min, bounds.max));
    if (options.containScroll === "trimSnaps") {
      if (seen.has(target)) {
        continue;
      }
      seen.add(target);
    }

    snaps.push(i);
  }

  return snaps;
}

/** Pushes the state to Blazor, but only when it actually changed (the embla `select` event). */
function report(binding) {
  if (!isLive(binding)) {
    return;
  }

  const state = readState(binding);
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

/** Reports the trimmed snap list; `ScrollSnaps` only changes when the geometry does. */
function reportSnaps(binding) {
  if (!isLive(binding)) {
    return;
  }

  const snaps = computeSnapIndices(binding);
  const key = snaps.join(",");
  if (key === binding.lastSnaps) {
    return;
  }

  binding.lastSnaps = key;
  try {
    const promise = binding.dotnet?.invokeMethodAsync?.("OnScrollSnaps", snaps);
    promise?.catch?.(() => {});
  } catch {
    // Same as report(): nothing to do when the circuit is gone.
  }
}

/** Coalesces scroll events into one report per animation frame. */
function scheduleReport(binding) {
  if (!isLive(binding)) {
    return;
  }

  const view = binding.viewport?.ownerDocument?.defaultView;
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
  if (!isLive(binding)) {
    return;
  }

  const view = binding.viewport?.ownerDocument?.defaultView;
  if (!view?.setTimeout) {
    return;
  }

  if (binding.settleTimer) {
    view.clearTimeout(binding.settleTimer);
  }

  binding.settleTimer = view.setTimeout(() => {
    binding.settleTimer = 0;
    settle(binding);
  }, 120);
}

/** Calls a void .NET callback on the bound component; a disconnected circuit is ignored. */
function notify(binding, method, ...args) {
  if (!isLive(binding)) {
    return;
  }
  try {
    const promise = binding.dotnet?.invokeMethodAsync?.(method, ...args);
    promise?.catch?.(() => {});
  } catch {
    // Same as report(): nothing to do when the circuit is gone.
  }
}

/** Rest position reached: recentre the loop seam, refresh geometry and publish. */
function settle(binding) {
  clearSettle(binding);
  if (!isLive(binding) || binding.animation) {
    return;
  }

  refreshLoopWidth(binding);
  recenterLoop(binding);
  report(binding);
  reportSnaps(binding);
  notify(binding, "OnSettled", currentRealIndex(binding));
}

/** Clears the autoplay timer. */
function stopAutoPlay(binding) {
  const view = binding?.viewport?.ownerDocument?.defaultView;
  if (binding?.autoPlayTimer && view?.clearTimeout) {
    view.clearTimeout(binding.autoPlayTimer);
  }
  if (binding) {
    binding.autoPlayTimer = 0;
  }
}

/** Schedules the next autoplay step, unless it is stopped, paused or the tab is hidden. */
function scheduleAutoPlay(binding) {
  stopAutoPlay(binding);
  if (!isLive(binding) || !binding.options.autoPlay || binding.autoPlayStopped || binding.autoPlayPaused || !binding.autoPlayVisible) {
    return;
  }

  const view = binding.viewport.ownerDocument?.defaultView;
  if (!view?.setTimeout) {
    return;
  }

  const delay = binding.options.autoPlayDelay;
  binding.autoPlayTimer = view.setTimeout(() => autoPlayTick(binding), delay);
}

/** One autoplay step: next slide, or stop at the last one when the carousel does not loop. */
function autoPlayTick(binding) {
  binding.autoPlayTimer = 0;
  if (!isLive(binding) || !binding.options.autoPlay || binding.autoPlayStopped || binding.autoPlayPaused) {
    return;
  }

  const state = readState(binding);
  if (!binding.options.loop && !state.canNext) {
    binding.autoPlayStopped = true;
    return;
  }

  scrollCarousel(binding.viewport, "next", binding.options);
  scheduleAutoPlay(binding);
}

/**
 * Wires a carousel viewport for the lifetime of the component: a rAF-throttled `scroll` listener,
 * `scrollend` (when the engine has it), a ResizeObserver for viewport/item size changes, a
 * MutationObserver that keeps the loop clones in sync, the autoplay timers and its gesture stops.
 * Safe to call again for the same element: the previous binding is removed first.
 */
export function bindCarousel(viewport, dotnet, options = {}) {
  if (!viewport || typeof viewport.addEventListener !== "function") {
    return;
  }

  // A rebind (an option changed) must keep the reader on the same slide instead of resetting to
  // the first one. The previous binding still owns the DOM, so its index is readable right here.
  const previous = carouselBindings.get(viewport);
  const previousIndex = previous ? currentRealIndex(previous) : null;

  unbindCarousel(viewport);

  const binding = {
    viewport,
    dotnet,
    options: normalizeOptions(options),
    frame: 0,
    settleTimer: 0,
    loopFrame: 0,
    lastIndex: -1,
    lastCanPrev: null,
    lastCanNext: null,
    lastSnaps: "",
    loopRealCount: 0,
    loopSetWidth: 0,
    animation: null,
    autoPlayTimer: 0,
    autoPlayPaused: false,
    autoPlayStopped: false,
    autoPlayVisible: true,
    observer: null,
    trackObserver: null,
    rootObserver: null,
    cleanup: [],
    disposed: false,
  };
  carouselBindings.set(viewport, binding);

  binding.onScroll = () => {
    scheduleReport(binding);
    scheduleSettle(binding);
  };
  binding.onScrollEnd = () => settle(binding);
  binding.onResize = () => {
    if (binding.options.loop) {
      if (binding.loopSetWidth === 0 && nativeItemElements(viewport).length > 1) {
        // The carousel became visible (or its slides grew): build the seam now.
        setupLoop(binding, { index: currentRealIndex(binding) });
      } else {
        refreshLoopWidth(binding);
      }
    }
    scheduleReport(binding);
  };

  viewport.addEventListener("scroll", binding.onScroll, { passive: true });
  viewport.addEventListener("scrollend", binding.onScrollEnd);
  binding.cleanup.push(() => {
    try {
      viewport.removeEventListener("scroll", binding.onScroll);
      viewport.removeEventListener("scrollend", binding.onScrollEnd);
    } catch {
      // The element is already gone (prerender replacement, page teardown).
    }
  });

  if (typeof ResizeObserver === "function") {
    binding.observer = new ResizeObserver(binding.onResize);
    binding.observer.observe(viewport);
    const track = viewport.firstElementChild;
    if (track) {
      binding.observer.observe(track);
    }
  }

  // The rendered slide list can change (Blazor adds/removes items): rebuild the seam. The module
  // must not react to its own clone insertions, so the mutation is coalesced and compared against
  // the slide count it left behind.
  if (typeof MutationObserver === "function") {
    const track = viewport.firstElementChild;
    if (track) {
      binding.trackObserver = new MutationObserver(() => scheduleLoopSync(binding));
      binding.trackObserver.observe(track, { childList: true });
    }
  }

  const root = viewport.closest?.("[data-slot='carousel']") ?? viewport.parentElement ?? viewport;
  binding.root = root;

  binding.onGesture = () => {
    cancelAnimation(binding);
    if (binding.options.stopOnInteraction) {
      binding.autoPlayStopped = true;
      stopAutoPlay(binding);
    }
  };
  binding.onPointerDown = (event) => {
    if (event.button !== undefined && event.button !== 0) {
      return;
    }
    if (binding.dragging) {
      return;
    }
    binding.dragging = true;
    notify(binding, "OnDragStart");
  };
  binding.onPointerUp = () => {
    if (!binding.dragging) {
      return;
    }
    binding.dragging = false;
    notify(binding, "OnDragEnd");
  };
  binding.onKeyDown = (event) => {
    if (event.key === "ArrowLeft" || event.key === "ArrowRight" || event.key === "ArrowUp" || event.key === "ArrowDown" || event.key === "Home" || event.key === "End") {
      binding.onGesture();
    }
  };
  binding.onPointerEnter = () => {
    if (!binding.options.stopOnMouseEnter) {
      return;
    }
    binding.autoPlayPaused = true;
    stopAutoPlay(binding);
  };
  binding.onPointerLeave = () => {
    if (!binding.options.stopOnMouseEnter || !binding.autoPlayPaused) {
      return;
    }
    binding.autoPlayPaused = false;
    scheduleAutoPlay(binding);
  };
  binding.onVisibilityChange = () => {
    const view = viewport.ownerDocument?.defaultView;
    binding.autoPlayVisible = !view?.document?.hidden;
    if (binding.autoPlayVisible) {
      scheduleAutoPlay(binding);
    } else {
      stopAutoPlay(binding);
    }
  };

  const gestureEvents = [
    ["pointerdown", binding.onGesture],
    ["pointerdown", binding.onPointerDown],
    ["pointerup", binding.onPointerUp],
    ["pointercancel", binding.onPointerUp],
    ["touchstart", binding.onGesture],
    ["wheel", binding.onGesture],
    ["keydown", binding.onKeyDown],
    ["pointerenter", binding.onPointerEnter],
    ["pointerleave", binding.onPointerLeave],
  ];
  for (const [name, handler] of gestureEvents) {
    root.addEventListener(name, handler, { passive: name !== "keydown" });
    binding.cleanup.push(() => root.removeEventListener(name, handler));
  }

  const view = viewport.ownerDocument?.defaultView;
  if (view?.document) {
    view.document.addEventListener("visibilitychange", binding.onVisibilityChange);
    binding.cleanup.push(() => view.document.removeEventListener("visibilitychange", binding.onVisibilityChange));
  }

  // Geometry is only final once the markup is in the document: clone the seam now, then report.
  setupLoop(binding, { index: previousIndex ?? 0 });

  if (!binding.options.loop && previousIndex !== null) {
    const items = itemElements(viewport);
    const target = items[clamp(previousIndex, 0, Math.max(0, items.length - 1))];
    if (target) {
      alignToItemInstantly(binding, target);
    }
  }

  scheduleAutoPlay(binding);
  scheduleReport(binding);
  reportSnaps(binding);
}

/** Keeps the loop seam in sync with the rendered slide list. */
function scheduleLoopSync(binding) {
  if (!isLive(binding) || binding.loopFrame) {
    return;
  }

  const view = binding.viewport.ownerDocument?.defaultView;
  if (!view?.requestAnimationFrame) {
    return;
  }

  binding.loopFrame = view.requestAnimationFrame(() => {
    binding.loopFrame = 0;
    if (!isLive(binding)) {
      return;
    }

    const count = nativeItemElements(binding.viewport).length;
    if (binding.options.loop) {
      if (count !== binding.loopRealCount) {
        const index = binding.loopRealCount > 0 ? currentRealIndex(binding) : 0;
        setupLoop(binding, { index });
      }
    } else if (loopClones(binding.viewport).length) {
      removeLoopClones(binding.viewport);
    }

    report(binding);
    reportSnaps(binding);
  });
}

/** Disconnects everything `bindCarousel` attached. Safe when the viewport was never bound. */
export function unbindCarousel(viewport, dotnet) {
  const binding = carouselBindings.get(viewport);
  if (!binding) {
    return;
  }

  // A disposed component must not tear down a binding a newer instance already owns on the same
  // DOM element (Blazor reuses nodes across the InteractiveServer -> InteractiveWebAssembly switch
  // and across tab switches, and dispose/attach order is not guaranteed).
  if (dotnet && binding.dotnet && binding.dotnet !== dotnet) {
    return;
  }

  carouselBindings.delete(viewport);
  binding.disposed = true;
  clearSettle(binding);
  stopAutoPlay(binding);
  cancelAnimation(binding);

  const view = viewport.ownerDocument?.defaultView;
  if (binding.frame && view?.cancelAnimationFrame) {
    view.cancelAnimationFrame(binding.frame);
  }
  if (binding.loopFrame && view?.cancelAnimationFrame) {
    view.cancelAnimationFrame(binding.loopFrame);
  }
  binding.frame = 0;
  binding.loopFrame = 0;

  for (const dispose of binding.cleanup) {
    dispose();
  }
  binding.cleanup = [];

  binding.observer?.disconnect?.();
  binding.observer = null;
  binding.trackObserver?.disconnect?.();
  binding.trackObserver = null;
  binding.rootObserver?.disconnect?.();
  binding.rootObserver = null;

  removeLoopClones(viewport);
  binding.dotnet = null;
}

/**
 * Pages the carousel by `slidesToScroll` slides. With `loop` enabled the seam is one ordinary
 * slide away because the module cloned a full set on both sides; the rest position is moved back
 * onto the real set at settle time, so the wrap is visually continuous.
 */
export function scrollCarousel(viewport, direction, options) {
  if (!viewport || typeof viewport.getBoundingClientRect !== "function") {
    return;
  }

  const binding = carouselBindings.get(viewport);
  const opts = normalizeOptions(options ?? binding?.options);
  const context = binding ?? ephemeralContext(viewport, opts);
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

  const index = nearestItemIndex(viewport, items, orientation, rtl, opts.align);
  let target = clamp(index + (step * opts.slidesToScroll), 0, items.length - 1);
  let delta = itemDelta(viewport, items[target], orientation, rtl, opts.align);

  // A partially visible first/last slide can share its clamped snap with its neighbour (align
  // "end" at rest, a centre alignment at an edge). `skipSnaps` skips such a duplicate so the click
  // visibly moves; with `dragFree` the step stops on the free (unmoved) position like dragging.
  if (opts.skipSnaps && !opts.dragFree) {
    for (let guard = 0; guard < items.length && Math.abs(delta) < 1; guard++) {
      const next = target + step;
      if (next < 0 || next >= items.length) {
        break;
      }

      target = next;
      delta = itemDelta(viewport, items[target], orientation, rtl, opts.align);
    }
  }

  if (Math.abs(delta) < 1) {
    return;
  }

  scrollBy(context, delta);
}

/** Scrolls to one slide index (the embla `scrollTo` equivalent), clamped to the slide range. */
export function scrollCarouselTo(viewport, index, options) {
  if (!viewport || typeof viewport.getBoundingClientRect !== "function") {
    return;
  }

  const binding = carouselBindings.get(viewport);
  const opts = normalizeOptions(options ?? binding?.options);
  const context = binding ?? ephemeralContext(viewport, opts);
  const items = itemElements(viewport);
  if (items.length === 0) {
    return;
  }

  const real = clamp(Math.round(Number(index) || 0), 0, Math.max(0, items.length - 1));
  let target = real;

  if (opts.loop && binding && binding.loopSetWidth > 0 && binding.loopRealCount > 0) {
    // Jump to the middle (real) set, never into a clone band.
    target = binding.loopRealCount + clamp(real, 0, binding.loopRealCount - 1);
  }

  scrollToItem(context, items[target] ?? items[real]);
}
