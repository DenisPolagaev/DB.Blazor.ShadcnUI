// DB.Blazor.ShadcnUI — the Message Scroller behaviour.
//
// Message Scroller's state belongs to the browser: scroll position, overflow, follow-the-live-edge,
// the tail spacer that holds an anchored turn, prepend preservation, queued jumps, the visibility
// snapshot and the smooth programmatic moves. Blazor owns the DOM and the component state; this
// module owns the measurements and mirrors them back:
//   - `data-scrollable="start end"` on the root and the viewport, for CSS that keys off overflow;
//   - `data-autoscrolling` while a programmatic scroll to the latest message runs;
//   - `data-pending-scroll` until the opening position has been applied;
//   - `OnScrollState(scrollable, atStart, atEnd)` on the .NET object, on change only;
//   - `OnDefaultScrollApplied()` once the opening position is applied;
//   - `OnVisibilityState(currentAnchorId, visibleMessageIds)` while tracking is enabled.
//
// The model is the @shadcn/react message-scroller primitive, ported function for function:
// follow the bottom only while the reader is already at it, release follow on a deliberate scroll
// away, re-arm on return, hold a newly anchored turn at the reading line with the tail spacer while
// its reply streams in, drain the spacer when the reader scrolls away, keep the first visible row
// steady when older rows are prepended, and queue a scrollToMessage whose row is not mounted yet.
// Scroll work is coalesced on requestAnimationFrame, so a streamed reply never costs a render.
//
// There is no global namespace and no dependency: the file is imported as an ES module.

// Sub-pixel tolerance for at-start/at-end/scrollable. Small on purpose: the published snapshot is
// a UI signal (buttons appear/disappear), not a geometry calculation.
const EDGE_TOLERANCE = 2;

// Two fractional scrollTop values within this range are treated as the same place, to absorb zoom
// and HiDPI rounding drift when deciding whether the reader scrolled up.
const POSITION_EPSILON = 0.5;

// How long (ms) data-autoscrolling stays set during a programmatic smooth scroll before clearing.
const AUTOSCROLLING_CLEAR_DELAY = 180;

const CONTENT_SELECTOR = "[data-slot='message-scroller-content']";
const SPACER_SELECTOR = "[data-message-scroller-spacer]";

// Viewport keys that count as deliberate scroll intent and release follow-bottom.
const USER_SCROLL_KEYS = new Set([
  "ArrowDown",
  "ArrowUp",
  "End",
  "Home",
  "PageDown",
  "PageUp",
  " ", // Space key.
]);

// One state object per root element. WeakMap so an unmounted root is collectable even if the host
// forgets to call unbindMessageScroller.
const instances = new WeakMap();

function prefersReducedMotion() {
  return (
    typeof window !== "undefined" &&
    typeof window.matchMedia === "function" &&
    window.matchMedia("(prefers-reduced-motion: reduce)").matches
  );
}

function readNumber(value, fallback) {
  const number = typeof value === "number" ? value : Number.parseFloat(value);
  return Number.isFinite(number) ? number : fallback;
}

function readCssPixel(value) {
  if (!value) {
    return 0;
  }
  const number = Number.parseFloat(value);
  return Number.isFinite(number) ? number : 0;
}

/** Toggles a presence attribute (`data-*`): `setAttribute(name, "")` or `removeAttribute`. */
function toggleAttribute(element, name, on) {
  if (!element) {
    return;
  }
  if (on) {
    element.setAttribute(name, "");
  } else {
    element.removeAttribute(name);
  }
}

function maxScrollTop(viewport) {
  return Math.max(0, viewport.scrollHeight - viewport.clientHeight);
}

/** The live `autoScroll` setting: Blazor re-renders `data-autoscroll`, so a prop change is seen. */
function isAutoScroll(state) {
  return state.root.getAttribute("data-autoscroll") !== "false";
}

function resolveContent(state) {
  if (state.content && state.content.isConnected && state.viewport.contains(state.content)) {
    return state.content;
  }

  const content = state.viewport.querySelector(CONTENT_SELECTOR);
  if (content !== state.content) {
    state.content = content;
    state.spacer = null;
  }
  return content;
}

/** The hidden tail spacer plus its live height, re-resolved after every Blazor render. */
function resolveSpacer(state) {
  const content = resolveContent(state);
  const spacer = content?.querySelector(SPACER_SELECTOR) ?? null;

  if (spacer !== state.spacer) {
    state.spacer = spacer;
    state.spacerGap = getFlexGap(spacer?.parentElement ?? null);
    state.spacerHeight = spacer && !spacer.hidden ? readCssPixel(spacer.style.height) : 0;
    // A new spacer element is another child of the content: the cached row list may hold it.
    invalidateContentMetrics(state);
  }

  return spacer;
}

/** The transcript rows: every direct child except the module's own tail spacer. */
function getItems(state) {
  const content = resolveContent(state);
  if (!content) {
    return [];
  }

  // The rows are read on every scroll pass; `Array.from(...).filter(...)` over a long transcript
  // belongs to the mutation, not to the frame. The observers and `syncContent` invalidate this.
  if (state.items && state.itemsContent === content) {
    return state.items;
  }

  const spacer = resolveSpacer(state);
  state.itemsContent = content;
  state.items = Array.from(content.children).filter(
    (child) => child instanceof HTMLElement && child !== spacer,
  );
  return state.items;
}

function getBlockPadding(element) {
  if (!element) {
    return { end: 0, start: 0 };
  }

  const style = window.getComputedStyle(element);
  return {
    end: readCssPixel(style.paddingBlockEnd || style.paddingBottom),
    start: readCssPixel(style.paddingBlockStart || style.paddingTop),
  };
}

function getContentBlockPadding(spacer) {
  return getBlockPadding(spacer?.parentElement ?? null);
}

function getFlexGap(element) {
  if (!element) {
    return 0;
  }

  const style = window.getComputedStyle(element);
  const gap = style.rowGap === "normal" ? style.gap : style.rowGap;
  return readCssPixel(gap);
}

/**
 * The bottom of the last row measured from the content top, padding included. The tail spacer is
 * deliberately not part of it: the module derives the spacer height from the gap between this
 * point and the viewport bottom, so counting it would feed back into itself.
 *
 * Memoized: it does not change while the reader scrolls, only when the transcript or the viewport
 * box does, yet the scroll path asks for it on every animation frame. `invalidateContentMetrics`
 * drops it from the observers and from `syncContent`.
 */
function getContentBottom(state) {
  if (state.contentBottom !== null) {
    return state.contentBottom;
  }

  const content = resolveContent(state);
  const viewport = state.viewport;
  if (!content || !viewport) {
    return 0;
  }

  const items = getItems(state);
  const padding = getBlockPadding(content);
  const viewportRect = viewport.getBoundingClientRect();
  const scrollTop = viewport.scrollTop || 0;
  let contentBottom = padding.start + padding.end;

  for (const item of items) {
    const rect = item.getBoundingClientRect();
    contentBottom = Math.max(contentBottom, rect.bottom - viewportRect.top + scrollTop + padding.end);
  }

  state.contentBottom = contentBottom;
  return contentBottom;
}

/** Drops the cached row list and content height: the DOM or the viewport box changed. */
function invalidateContentMetrics(state) {
  state.items = null;
  state.itemsContent = null;
  state.contentBottom = null;
}

function getElementTop(element, viewport) {
  return element.getBoundingClientRect().top - viewport.getBoundingClientRect().top + (viewport.scrollTop || 0);
}

function getElementViewportTop(element, viewport) {
  return element.getBoundingClientRect().top - viewport.getBoundingClientRect().top;
}

function getTailSpacerHeight(state, scrollTop) {
  return scrollTop + state.viewport.clientHeight - getContentBottom(state);
}

/** The scrollTop that aligns `element` with the requested viewport edge. */
function getElementScrollTop(state, element, align, scrollMargin) {
  const viewport = state.viewport;
  const elementTop = getElementTop(element, viewport);
  const elementHeight = element.getBoundingClientRect().height;
  const padding = getContentBlockPadding(resolveSpacer(state));

  if (align === "center") {
    const insetHeight = Math.max(0, viewport.clientHeight - padding.start - padding.end);
    return elementTop - padding.start - (insetHeight - elementHeight) / 2 - scrollMargin;
  }

  if (align === "end") {
    return elementTop - viewport.clientHeight + elementHeight + padding.end + scrollMargin;
  }

  if (align === "nearest") {
    const elementBottom = elementTop + elementHeight;
    const viewportTop = (viewport.scrollTop || 0) + padding.start;
    const viewportBottom = (viewport.scrollTop || 0) + viewport.clientHeight - padding.end;

    if (elementTop >= viewportTop && elementBottom <= viewportBottom) {
      return viewport.scrollTop || 0;
    }

    if (elementTop < viewportTop) {
      return elementTop - padding.start - scrollMargin;
    }

    return elementBottom - viewport.clientHeight + padding.end + scrollMargin;
  }

  return elementTop - padding.start - scrollMargin;
}

function getFirstVisibleMessageItem(state) {
  const viewportRect = state.viewport.getBoundingClientRect();

  for (const item of getItems(state)) {
    if (!item.dataset?.messageId) {
      continue;
    }

    const rect = item.getBoundingClientRect();
    if (rect.bottom > viewportRect.top && rect.top < viewportRect.bottom) {
      return item;
    }
  }

  return null;
}

function getNewScrollAnchor(items, previousItemCount) {
  for (let index = previousItemCount; index < items.length; index++) {
    if (items[index]?.dataset?.scrollAnchor === "true") {
      return items[index];
    }
  }

  return null;
}

function getUnanchoredScrollAnchor(items, handledAnchors) {
  for (const item of items) {
    if (item.dataset?.scrollAnchor === "true" && !handledAnchors.has(item)) {
      return item;
    }
  }

  return null;
}

function hasMultipleNewScrollAnchors(items, previousItemCount) {
  let count = 0;
  for (let index = previousItemCount; index < items.length; index++) {
    if (items[index]?.dataset?.scrollAnchor !== "true") {
      continue;
    }
    count += 1;
    if (count > 1) {
      return true;
    }
  }

  return false;
}

function getLastScrollAnchor(items) {
  for (let index = items.length - 1; index >= 0; index--) {
    if (items[index]?.dataset?.scrollAnchor === "true") {
      return items[index];
    }
  }

  return null;
}

function notifyDotNet(state, scrollable, atStart, atEnd) {
  if (!state.dotnet) {
    return;
  }

  try {
    const result = state.dotnet.invokeMethodAsync("OnScrollState", scrollable, atStart, atEnd);
    result?.catch?.(() => {});
  } catch {
    // The circuit is gone; there is nothing left to report to.
  }
}

/** Writes the published snapshot onto the root and the viewport (the primitive's attributes). */
function writeStateAttributes(state, snapshot) {
  const scrollable = [snapshot.start && "start", snapshot.end && "end"].filter(Boolean).join(" ");

  for (const element of [state.root, state.viewport]) {
    if (!element) {
      continue;
    }

    if (scrollable) {
      element.setAttribute("data-scrollable", scrollable);
    } else {
      element.removeAttribute("data-scrollable");
    }

    element.toggleAttribute("data-autoscrolling", state.autoscrolling);
  }
}

/** Clears the opening hold so the styled viewport becomes visible, and tells Blazor once. */
function clearPendingScroll(state) {
  toggleAttribute(state.root, "data-pending-scroll", false);
  toggleAttribute(state.viewport, "data-pending-scroll", false);

  if (state.pendingNotified) {
    return;
  }

  state.pendingNotified = true;
  try {
    const result = state.dotnet?.invokeMethodAsync?.("OnDefaultScrollApplied");
    result?.catch?.(() => {});
  } catch {
    // Disconnected circuit: the markup is the only observable left, and it is already correct.
  }
}

/** Marks the opening position as applied, exactly like the primitive's ref + store pair. */
function markDefaultApplied(state) {
  state.defaultApplied = true;
  clearPendingScroll(state);
}

/** Writes the tail spacer height (hiding it at zero), without moving the viewport. */
function setTailSpacerHeight(state, height) {
  const spacer = resolveSpacer(state);
  if (!spacer) {
    return;
  }

  const nextHeight = Math.max(0, Math.ceil(height));
  if (state.spacerHeight === nextHeight) {
    return;
  }

  state.spacerHeight = nextHeight;
  spacer.hidden = nextHeight === 0;
  spacer.style.height = `${nextHeight}px`;
  spacer.style.marginTop = nextHeight > 0 ? `${-state.spacerGap}px` : "";
}

/** Sets/clears `data-autoscrolling` and commits the published attributes. */
function setAutoScrolling(state, autoscrolling) {
  window.clearTimeout(state.autoscrollingTimer);
  state.autoscrollingTimer = 0;

  if (state.autoscrolling !== autoscrolling) {
    state.autoscrolling = autoscrolling;
    writeStateAttributes(state, state.published);
  }

  if (autoscrolling) {
    state.autoscrollingTimer = window.setTimeout(() => {
      state.autoscrollingTimer = 0;
      if (state.disposed) {
        return;
      }
      state.autoscrolling = false;
      writeStateAttributes(state, state.published);
    }, AUTOSCROLLING_CLEAR_DELAY);
  }
}

function scrollToPosition(state, scrollTop, { behavior = "auto", autoscrolling = false } = {}) {
  const viewport = state.viewport;
  const nextScrollTop = Math.max(0, scrollTop);

  if (Math.abs((viewport.scrollTop || 0) - nextScrollTop) <= POSITION_EPSILON) {
    viewport.scrollTop = nextScrollTop;
    commitScrollState(state);
    return;
  }

  if (autoscrolling) {
    setAutoScrolling(state, true);
  }

  const reduced = behavior === "smooth" && prefersReducedMotion();
  viewport.scrollTo({ top: nextScrollTop, behavior: reduced ? "auto" : behavior });
  scheduleStateCommit(state);
}

/** One programmatic jump, split out so the queue and the button share the mechanics. */
function scrollToElement(state, element, options = {}) {
  const content = resolveContent(state);
  const viewport = state.viewport;

  if (!content || !viewport || !content.contains(element)) {
    return false;
  }

  const align = typeof options.align === "string" ? options.align : "start";
  const behavior = options.behavior === "auto" ? "auto" : "smooth";
  const scrollMargin = readNumber(options.scrollMargin, state.options.scrollMargin);
  const keepPreviousPeek = options.keepPreviousPeek === true;

  const scrollTop = getElementScrollTop(
    state,
    element,
    align,
    keepPreviousPeek ? scrollMargin + state.options.scrollPreviousItemPeek : scrollMargin,
  );

  setTailSpacerHeight(state, getTailSpacerHeight(state, scrollTop));
  // Seed the prepend anchor with the jump target so a prepend that lands before this scroll
  // settles still preserves the jumped-to row; syncAfterScroll re-captures it afterwards.
  state.prependRestore = { element, viewportTop: getElementViewportTop(element, viewport) };
  state.mode = keepPreviousPeek ? "anchored-to-message" : "settling-jump";
  state.streamingTurn = keepPreviousPeek ? element : null;

  scrollToPosition(state, scrollTop, { behavior });
  scheduleVisibilitySync(state);

  return true;
}

function scrollToStart(state, { behavior = "auto" } = {}) {
  setTailSpacerHeight(state, 0);
  state.streamingTurn = null;
  state.mode = "free-scrolling";
  scrollToPosition(state, 0, { behavior });
  scheduleVisibilitySync(state);
  return true;
}

function scrollToEnd(state, { behavior = "auto" } = {}) {
  setTailSpacerHeight(state, 0);
  state.streamingTurn = null;
  state.mode = isAutoScroll(state) ? "following-bottom" : "free-scrolling";
  scrollToPosition(state, maxScrollTop(state.viewport), { autoscrolling: true, behavior });
  scheduleVisibilitySync(state);
  return true;
}

/** Re-pins a turn that is streaming below the reading line. */
function reanchorToAnchoredMessage(state) {
  const element = state.streamingTurn;
  if (!element || !element.isConnected || state.mode !== "anchored-to-message") {
    return false;
  }

  return scrollToElement(state, element, { align: "start", keepPreviousPeek: true });
}

function findMessage(state, messageId) {
  for (const item of getItems(state)) {
    if (item.dataset?.messageId === messageId) {
      return item;
    }
  }

  return null;
}

function flushPendingScrollToMessage(state) {
  const pending = state.pendingScrollToMessage;
  if (!pending) {
    return false;
  }

  const element = findMessage(state, pending.messageId);
  if (!element) {
    return false;
  }

  if (!scrollToElement(state, element, pending.options ?? {})) {
    return false;
  }

  state.pendingScrollToMessage = null;
  markDefaultApplied(state);
  return true;
}

function schedulePendingScrollToMessageFlush(state) {
  if (state.pendingFrame) {
    return;
  }

  state.pendingFrame = window.requestAnimationFrame(() => {
    state.pendingFrame = 0;
    if (!state.disposed && flushPendingScrollToMessage(state)) {
      capturePrependAnchor(state);
    }
  });
}

/**
 * Scrolls to one row by its `MessageId` (the primitive's `scrollToMessage`). A row that is not
 * mounted yet is remembered and flushed when it registers or the content changes; an explicit jump
 * also marks the mount default as applied, so `defaultScrollPosition` never overrides it.
 */
function scrollToMessage(state, messageId, options = {}) {
  const element = findMessage(state, messageId);

  if (!element) {
    state.pendingScrollToMessage = { messageId, options };
    markDefaultApplied(state);
    schedulePendingScrollToMessageFlush(state);
    return true;
  }

  markDefaultApplied(state);
  if (scrollToElement(state, element, options)) {
    state.pendingScrollToMessage = null;
    return true;
  }

  state.pendingScrollToMessage = { messageId, options };
  schedulePendingScrollToMessageFlush(state);
  return true;
}

function restorePrependedAnchor(state) {
  const anchor = state.prependRestore;
  const viewport = state.viewport;

  if (!anchor || !viewport || !anchor.element.isConnected) {
    return false;
  }

  // Compare the anchor relative to the viewport. Native scroll anchoring leaves that position
  // unchanged, so this is a no-op where the browser already handled the prepend and only corrects
  // the scroll where it did not (e.g. Safari).
  const nextViewportTop = getElementViewportTop(anchor.element, viewport);
  const delta = nextViewportTop - anchor.viewportTop;
  if (Math.abs(delta) <= POSITION_EPSILON) {
    return false;
  }

  viewport.scrollTop = (viewport.scrollTop || 0) + delta;
  anchor.viewportTop = getElementViewportTop(anchor.element, viewport);
  scheduleStateCommit(state);
  scheduleVisibilitySync(state);
  return true;
}

function capturePrependAnchor(state) {
  const content = resolveContent(state);
  if (!content) {
    state.prependRestore = null;
    return;
  }

  const anchor = getFirstVisibleMessageItem(state);
  state.prependRestore = anchor
    ? { element: anchor, viewportTop: getElementViewportTop(anchor, state.viewport) }
    : null;
}

/** Measures the viewport with the tail spacer out of the equation (the primitive's geometry). */
function measureScrollable(state) {
  const content = resolveContent(state);
  if (!content) {
    return { start: false, end: false, top: state.viewport.scrollTop || 0 };
  }

  const contentBottom = getContentBottom(state);
  const scrollTop = state.viewport.scrollTop || 0;
  return {
    start: scrollTop > state.options.scrollEdgeThreshold,
    end: contentBottom - scrollTop - state.viewport.clientHeight > state.options.scrollEdgeThreshold,
    top: scrollTop,
  };
}

/**
 * Owns the one follow-bottom transition: arm at the bottom, release on any scroll away (including a
 * scrollbar drag), suppressed during a programmatic scroll so the auto-scroll animation cannot
 * release itself. Arming also skips the anchored-to-message hold: the tail spacer makes a freshly
 * anchored turn read as "at the end", and re-arming there would let the first streamed chunk yank
 * the reader off the anchor.
 */
function reconcileFollowMode(state, snapshot) {
  const scrolledUp = snapshot.top < state.lastScrollTop - POSITION_EPSILON;
  state.lastScrollTop = snapshot.top;

  if (
    isAutoScroll(state) &&
    !snapshot.end &&
    state.spacerHeight === 0 &&
    state.mode !== "settling-jump" &&
    state.mode !== "anchored-to-message"
  ) {
    state.mode = "following-bottom";
  } else if (state.mode === "following-bottom" && snapshot.end && scrolledUp && !state.autoscrolling) {
    state.mode = "free-scrolling";
  }
}

function commitScrollState(state) {
  if (state.disposed) {
    return;
  }

  const next = measureScrollable(state);
  reconcileFollowMode(state, next);

  // While follow is engaged the scroller is already closing any gap a streamed chunk just opened,
  // so publishing it as scrollable toward the end would strobe the button once per chunk.
  const published = state.mode === "following-bottom" ? { start: next.start, end: false } : next;
  state.published = published;
  writeStateAttributes(state, published);

  const scrollable = next.start || next.end;
  const atStart = !next.start;
  const atEnd = !published.end;

  if (state.scrollable === scrollable && state.atStart === atStart && state.atEnd === atEnd) {
    return;
  }

  state.scrollable = scrollable;
  state.atStart = atStart;
  state.atEnd = atEnd;
  notifyDotNet(state, scrollable, atStart, atEnd);
}

function scheduleStateCommit(state) {
  if (state.stateFrame) {
    return;
  }

  state.stateFrame = window.requestAnimationFrame(() => {
    state.stateFrame = 0;
    if (!state.disposed) {
      commitScrollState(state);
    }
  });
}

/**
 * Publishes the visibility snapshot (`useMessageScrollerVisibility`): visible ids in document order
 * and the last anchor to have reached the reading line. Geometry only, like the primitive's
 * no-IntersectionObserver fallback, so the result is deterministic across engines.
 */
function publishVisibility(state) {
  const content = resolveContent(state);
  if (!content || !state.options.trackVisibility) {
    return;
  }

  const viewport = state.viewport;
  const viewportRect = viewport.getBoundingClientRect();
  const lineTop = viewportRect.top + state.options.scrollMargin + state.options.scrollPreviousItemPeek;
  const visible = [];
  let currentAnchorId = null;

  for (const item of getItems(state)) {
    const messageId = item.dataset?.messageId;
    if (!messageId) {
      continue;
    }

    const rect = item.getBoundingClientRect();
    if (rect.bottom > lineTop && rect.top < viewportRect.bottom) {
      visible.push(messageId);
    }

    if (item.dataset.scrollAnchor === "true" && rect.top <= lineTop + POSITION_EPSILON) {
      currentAnchorId = messageId;
    }
  }

  const key = `${currentAnchorId ?? ""}|${visible.join(",")}`;
  if (key === state.lastVisibilityKey) {
    return;
  }

  state.lastVisibilityKey = key;
  try {
    const result = state.dotnet?.invokeMethodAsync?.("OnVisibilityState", currentAnchorId, visible);
    result?.catch?.(() => {});
  } catch {
    // Disconnected circuit: nothing left to notify.
  }
}

function scheduleVisibilitySync(state) {
  if (!state.options.trackVisibility || state.visibilityFrame) {
    return;
  }

  state.visibilityFrame = window.requestAnimationFrame(() => {
    state.visibilityFrame = 0;
    if (!state.disposed && state.options.trackVisibility) {
      publishVisibility(state);
    }
  });
}

/** Applies the opening position once, on the first non-empty render. */
function applyDefaultScrollPosition(state) {
  const position = state.options.defaultScrollPosition;
  const items = getItems(state);

  if (!position || state.defaultApplied || items.length === 0) {
    return false;
  }

  let handled = false;

  if (position === "last-anchor") {
    const anchor = getLastScrollAnchor(items);
    if (!anchor) {
      handled = scrollToEnd(state, { behavior: "auto" });
    } else {
      const anchorTop = getElementTop(anchor, state.viewport);
      const contentBottom = getContentBottom(state);
      // A short last turn already fits below the anchor, so opening at the end shows the whole
      // turn without leaving a blank gap beneath it.
      const lastTurnFits = contentBottom - anchorTop <= state.viewport.clientHeight;
      handled = lastTurnFits
        ? scrollToEnd(state, { behavior: "auto" })
        : scrollToElement(state, anchor, { align: "start", keepPreviousPeek: true });
    }
  } else if (position === "end") {
    handled = scrollToEnd(state, { behavior: "auto" });
  } else {
    handled = scrollToStart(state, { behavior: "auto" });
  }

  if (handled) {
    markDefaultApplied(state);
  }

  return handled;
}

/**
 * A manual scroll during an anchored streaming turn releases the anchor and strands the reserved
 * tail spacer. Drain it: shrink the spacer toward zero as the reply grows or as the reader reaches
 * the real bottom, then hand back to following. Returns true when the spacer drained to zero.
 */
function drainReleasedSpacer(state) {
  if (
    !isAutoScroll(state) ||
    state.spacerHeight <= 0 ||
    state.mode === "following-bottom" ||
    state.mode === "anchored-to-message" ||
    state.mode === "settling-jump" ||
    state.autoscrolling
  ) {
    return false;
  }

  const contentBottom = getContentBottom(state);
  const overlap = (state.viewport.scrollTop || 0) + state.viewport.clientHeight - contentBottom;
  if (overlap <= 0) {
    return false;
  }

  const nextSpacerHeight = Math.max(
    0,
    contentBottom + state.spacerHeight - ((state.viewport.scrollTop || 0) + state.viewport.clientHeight),
  );

  if (nextSpacerHeight === 0) {
    scrollToEnd(state, { behavior: "auto" });
    return true;
  }

  setTailSpacerHeight(state, nextSpacerHeight);
  return false;
}

/** Content grew (rows appended, a reply streamed, the pane resized): follow, anchor or re-measure. */
function handleContentChange(state) {
  scheduleWork(state, () => {
    if (state.disposed) {
      return;
    }

    // The rows and the content height are memoized for the scroll path; this pass is the moment
    // the mutation is known to be committed.
    invalidateContentMetrics(state);
    const items = getItems(state);
    const previousItemCount = state.itemCount;
    const previousFirstItem = state.firstItem;

    state.itemCount = items.length;
    state.firstItem = items[0] ?? null;

    if (flushPendingScrollToMessage(state)) {
      capturePrependAnchor(state);
      return;
    }

    if (previousItemCount === 0) {
      if (applyDefaultScrollPosition(state)) {
        capturePrependAnchor(state);
        return;
      }

      if (items.length > 0 && isAutoScroll(state) && scrollToEnd(state, { behavior: "auto" })) {
        capturePrependAnchor(state);
        return;
      }

      commitScrollState(state);
      scheduleVisibilitySync(state);
      capturePrependAnchor(state);
      return;
    }

    const previousFirstItemIndex = previousFirstItem ? items.indexOf(previousFirstItem) : -1;
    const didPrepend = state.preserveScrollOnPrepend && previousFirstItemIndex > 0;

    if (didPrepend) {
      // Prepended rows are not new appends. Restore the prior scroll position.
      restorePrependedAnchor(state);
      capturePrependAnchor(state);
      return;
    }

    if (items.length > previousItemCount) {
      const anchor = getNewScrollAnchor(items, previousItemCount);

      if (anchor) {
        // While following the live end, a batch of several anchored turns arriving at once keeps
        // following the end instead of yanking back to the first turn of the batch.
        if (isAutoScroll(state) && state.mode === "following-bottom" && hasMultipleNewScrollAnchors(items, previousItemCount)) {
          scrollToEnd(state, { behavior: "auto" });
          capturePrependAnchor(state);
          return;
        }

        scrollToElement(state, anchor, { align: "start", keepPreviousPeek: true });
        state.handledAnchors.add(anchor);
        capturePrependAnchor(state);
        return;
      }
    }

    if (items.length === previousItemCount) {
      const anchor = getUnanchoredScrollAnchor(items, state.handledAnchors);
      if (anchor) {
        scrollToElement(state, anchor, { align: "start", keepPreviousPeek: true });
        state.handledAnchors.add(anchor);
        capturePrependAnchor(state);
        return;
      }
    }

    // Appends with no new anchor (and content-only updates): keep following the end if we still
    // are, otherwise just recommit state.
    if (state.mode === "following-bottom" && isAutoScroll(state)) {
      scrollToEnd(state, { behavior: "auto" });
    } else {
      commitScrollState(state);
      scheduleVisibilitySync(state);
    }

    capturePrependAnchor(state);
  });
}

function handleResize(state) {
  scheduleWork(state, () => {
    if (state.disposed) {
      return;
    }

    // The box changed: the memoized content height is stale.
    invalidateContentMetrics(state);

    if (state.mode === "following-bottom" && isAutoScroll(state)) {
      scrollToEnd(state, { behavior: "auto" });
      return;
    }

    // Hold the anchored turn in place as content below it resizes (a reply streaming in, or a
    // transient marker collapsing) — otherwise the shrinking content lets the browser clamp
    // scrollTop and the turn drops.
    const previousSpacerHeight = state.spacerHeight;

    if (reanchorToAnchoredMessage(state)) {
      // The reply streaming below the anchor consumes the tail spacer as it grows. Once the last of
      // it is gone the reply has filled the viewport, so autoScroll hands off from the anchor hold
      // to following the bottom.
      if (isAutoScroll(state) && previousSpacerHeight > 0 && state.spacerHeight === 0) {
        scrollToEnd(state, { behavior: "auto" });
      }
      return;
    }

    if (drainReleasedSpacer(state)) {
      return;
    }

    scheduleStateCommit(state);
    scheduleVisibilitySync(state);
  });
}

/** Runs `work` on the next animation frame, coalescing the streams of events into one pass. */
function scheduleWork(state, work) {
  if (state.frame) {
    return;
  }

  state.frame = window.requestAnimationFrame(() => {
    state.frame = 0;
    if (!state.disposed) {
      work();
    }
  });
}

function userScrollIntent(state) {
  if (
    state.mode === "following-bottom" ||
    state.mode === "anchored-to-message" ||
    state.mode === "settling-jump"
  ) {
    // A deliberate gesture releases auto-follow, turn-anchoring and an in-flight jump.
    state.streamingTurn = null;
    state.mode = "free-scrolling";
  }
}

/**
 * Every scroll event: drain a released spacer, publish, and keep the prepend anchor current.
 * Coalesced to one pass per animation frame — a scroll stream fires 60-120 times per second and
 * each pass walks the transcript geometry, which must happen once per frame, not once per event.
 */
function syncAfterScroll(state) {
  if (state.scrollFrame) {
    return;
  }

  state.scrollFrame = window.requestAnimationFrame(() => {
    state.scrollFrame = 0;
    if (state.disposed) {
      return;
    }

    drainReleasedSpacer(state);
    commitScrollState(state);
    scheduleVisibilitySync(state);
    capturePrependAnchor(state);
  });
}

function attachListeners(state) {
  const viewport = state.viewport;

  const onScroll = () => syncAfterScroll(state);
  const onIntent = () => userScrollIntent(state);
  const onKeyDown = (event) => {
    if (USER_SCROLL_KEYS.has(event.key)) {
      userScrollIntent(state);
    }
  };

  viewport.addEventListener("scroll", onScroll, { passive: true });
  viewport.addEventListener("wheel", onIntent, { passive: true });
  viewport.addEventListener("touchmove", onIntent, { passive: true });
  viewport.addEventListener("keydown", onKeyDown);

  state.cleanup.push(() => {
    viewport.removeEventListener("scroll", onScroll);
    viewport.removeEventListener("wheel", onIntent);
    viewport.removeEventListener("touchmove", onIntent);
    viewport.removeEventListener("keydown", onKeyDown);
  });
}

function attachObservers(state) {
  const viewport = state.viewport;

  if (typeof ResizeObserver !== "undefined") {
    state.resizeObserver = new ResizeObserver(() => handleResize(state));
    state.resizeObserver.observe(viewport);
  }

  if (typeof MutationObserver !== "undefined") {
    // The transcript rows are watched through the content node; the viewport is watched as well
    // because Blazor can add or replace the content element (empty/loaded switch).
    state.viewportObserver = new MutationObserver(() => {
      invalidateContentMetrics(state);
      syncContent(state);
      handleContentChange(state);
    });
    state.viewportObserver.observe(viewport, { childList: true });

    // `autoScroll` is re-rendered as a data attribute: react like the primitive's prop effect.
    state.rootObserver = new MutationObserver(() => {
      if (isAutoScroll(state) && state.mode === "following-bottom" && state.itemCount > 0) {
        scrollToEnd(state, { behavior: "auto" });
      }
      commitScrollState(state);
    });
    state.rootObserver.observe(state.root, { attributes: true, attributeFilter: ["data-autoscroll"] });
  }

  syncContent(state);
}

/** Watches the content node itself: appended rows, a streamed reply, a prepend. */
function syncContent(state) {
  const content = resolveContent(state);

  if (content && state.contentObserver && state.content === state.observedContent) {
    return;
  }

  if (state.contentObserver) {
    state.contentObserver.disconnect();
    state.contentObserver = null;
  }

  if (state.resizeObserver && state.observedContent && state.observedContent !== content) {
    state.resizeObserver.unobserve(state.observedContent);
  }

  state.observedContent = content;

  if (!content) {
    return;
  }

  if (state.resizeObserver) {
    state.resizeObserver.observe(content);
  }

  if (typeof MutationObserver !== "undefined") {
    state.contentObserver = new MutationObserver(() => {
      invalidateContentMetrics(state);
      handleContentChange(state);
    });
    state.contentObserver.observe(content, { childList: true });
  }
}

/**
 * Binds the scroll behaviour to one MessageScroller frame.
 * `options` carries the frame's resolved settings: `{ autoScroll, defaultScrollPosition,
 * scrollEdgeThreshold, scrollMargin, scrollPreviousItemPeek, trackVisibility }`. Safe to call twice
 * (the previous binding is torn down) and safe on the server (no DOM access without a root).
 */
export function bindMessageScroller(root, viewport, dotnet, options = {}) {
  if (typeof window === "undefined" || !root || !viewport) {
    return;
  }

  unbindMessageScroller(root);

  const state = {
    root,
    viewport,
    dotnet: dotnet ?? null,
    content: null,
    observedContent: null,
    items: null,
    itemsContent: null,
    contentBottom: null,
    spacer: null,
    spacerHeight: 0,
    spacerGap: 0,
    options: {
      defaultScrollPosition:
        typeof options.defaultScrollPosition === "string" ? options.defaultScrollPosition : "end",
      scrollEdgeThreshold: readNumber(options.scrollEdgeThreshold, 8),
      scrollMargin: readNumber(options.scrollMargin, 0),
      scrollPreviousItemPeek: readNumber(options.scrollPreviousItemPeek, 64),
      trackVisibility: options.trackVisibility === true,
    },
    mode: isAutoScrollFor(root) ? "following-bottom" : "free-scrolling",
    itemCount: 0,
    firstItem: null,
    lastScrollTop: viewport.scrollTop || 0,
    handledAnchors: new WeakSet(),
    pendingScrollToMessage: null,
    prependRestore: null,
    preserveScrollOnPrepend: true,
    streamingTurn: null,
    defaultApplied: false,
    pendingNotified: false,
    autoscrolling: false,
    autoscrollingTimer: 0,
    published: { start: false, end: false },
    scrollable: false,
    atStart: true,
    atEnd: true,
    visibility: { currentAnchorId: null, visibleMessageIds: [] },
    lastVisibilityKey: "",
    frame: 0,
    scrollFrame: 0,
    stateFrame: 0,
    visibilityFrame: 0,
    pendingFrame: 0,
    resizeObserver: null,
    contentObserver: null,
    viewportObserver: null,
    rootObserver: null,
    cleanup: [],
    disposed: false,
  };

  instances.set(root, state);

  attachListeners(state);
  attachObservers(state);

  // Applied synchronously: the viewport is hidden by data-pending-scroll until this point. The
  // opening position is a real command, exactly like the primitive's `applyDefaultScrollPosition`:
  // "start" also moves the module out of follow-bottom, so a later content/resize pass cannot drag
  // a transcript the host explicitly opened at the start down to the end.
  const items = getItems(state);
  state.itemCount = items.length;
  state.firstItem = items[0] ?? null;

  if (!applyDefaultScrollPosition(state) && items.length === 0) {
    clearPendingScroll(state);
  }

  commitScrollState(state);
  scheduleVisibilitySync(state);
}

/** `isAutoScroll` needs only the root, usable before the state object exists. */
function isAutoScrollFor(root) {
  return root?.getAttribute?.("data-autoscroll") !== "false";
}

/**
 * Scrolls the viewport toward one transcript edge. `direction` is `"start"` or `"end"`; the move
 * is smooth unless the reader prefers reduced motion, and an end jump re-arms follow-bottom when
 * `autoScroll` is on.
 */
export function scrollMessageScroller(root, viewport, direction, options = {}) {
  const state = root ? instances.get(root) : null;
  const behavior = options?.behavior === "auto" ? "auto" : "smooth";

  if (state) {
    if (direction === "start") {
      scrollToStart(state, { behavior });
    } else {
      scrollToEnd(state, { behavior });
    }
    return;
  }

  // The frame was not bound (or the module loaded twice): scroll the element directly.
  if (!viewport) {
    return;
  }

  viewport.scrollTo({
    top: direction === "start" ? 0 : maxScrollTop(viewport),
    behavior: prefersReducedMotion() ? "auto" : behavior,
  });
}

/**
 * Scrolls to one row by its `MessageId`; a row that is not mounted yet is queued in the module and
 * flushed as soon as it appears (the primitive's queued `scrollToMessage`).
 */
export function scrollMessageScrollerToMessage(root, viewport, messageId, options = {}) {
  const state = root ? instances.get(root) : null;
  if (state) {
    // An explicit jump must see the DOM as it is right now, even if the row was just rendered.
    invalidateContentMetrics(state);
    return scrollToMessage(state, messageId, options ?? {});
  }

  // No binding yet: best effort against the live DOM.
  const content = viewport?.querySelector?.(CONTENT_SELECTOR);
  if (!content) {
    return false;
  }

  for (const item of Array.from(content.children)) {
    if (item instanceof HTMLElement && item.dataset?.messageId === messageId) {
      item.scrollIntoView?.({ behavior: prefersReducedMotion() ? "auto" : "smooth", block: "start" });
      return true;
    }
  }

  return false;
}

/** Enables/disables visibility tracking (the primitive's lazy subscription). */
export function setMessageScrollerVisibilityTracking(root, enabled) {
  const state = root ? instances.get(root) : null;
  if (!state) {
    return;
  }

  state.options.trackVisibility = enabled === true;
  state.lastVisibilityKey = "";

  if (state.options.trackVisibility) {
    scheduleVisibilitySync(state);
  } else {
    state.visibility = { currentAnchorId: null, visibleMessageIds: [] };
  }
}

/** Forwards the viewport's `preserveScrollOnPrepend` prop (default true). */
export function setMessageScrollerPrependPreservation(root, preserve) {
  const state = root ? instances.get(root) : null;
  if (state) {
    state.preserveScrollOnPrepend = preserve !== false;
  }
}

/** Tears the binding down: observers, listeners, timers, frames and the mirrored data attributes. */
export function unbindMessageScroller(root, dotnet) {
  const state = root ? instances.get(root) : null;

  if (!state) {
    return;
  }

  // A disposed component must not tear down a binding a newer instance already owns on the same
  // DOM element: Blazor reuses nodes across the InteractiveServer -> InteractiveWebAssembly switch
  // and across tab switches, and dispose/attach order is not guaranteed. The `dotnet` reference is
  // per component instance, so it identifies the owner.
  if (dotnet && state.dotnet && state.dotnet !== dotnet) {
    return;
  }

  instances.delete(root);
  state.disposed = true;

  for (const frame of [state.frame, state.scrollFrame, state.stateFrame, state.visibilityFrame, state.pendingFrame]) {
    if (frame) {
      window.cancelAnimationFrame(frame);
    }
  }
  state.frame = 0;
  state.scrollFrame = 0;
  state.stateFrame = 0;
  state.visibilityFrame = 0;
  state.pendingFrame = 0;

  window.clearTimeout(state.autoscrollingTimer);
  state.autoscrollingTimer = 0;

  if (state.resizeObserver) {
    state.resizeObserver.disconnect();
    state.resizeObserver = null;
  }

  if (state.contentObserver) {
    state.contentObserver.disconnect();
    state.contentObserver = null;
  }

  if (state.viewportObserver) {
    state.viewportObserver.disconnect();
    state.viewportObserver = null;
  }

  if (state.rootObserver) {
    state.rootObserver.disconnect();
    state.rootObserver = null;
  }

  for (const dispose of state.cleanup) {
    dispose();
  }
  state.cleanup = [];

  for (const element of [state.root, state.viewport]) {
    if (!element) {
      continue;
    }
    element.removeAttribute("data-scrollable");
    element.removeAttribute("data-autoscrolling");
    element.removeAttribute("data-pending-scroll");
  }

  state.content = null;
  state.dotnet = null;
}
