// DB.Blazor.ShadcnUI — the Message Scroller behaviour.
//
// Message Scroller's state belongs to the browser: scroll position, overflow, follow-the-live-edge
// and the smooth programmatic jumps. Blazor owns the DOM and the component state; this module owns
// the measurements and mirrors them back:
//   - `data-scrollable="start end"` on the root and the viewport, for CSS that keys off overflow;
//   - `data-autoscrolling` while a programmatic scroll to the latest message runs;
//   - `data-pending-scroll` until the opening position has been applied;
//   - `OnScrollState(scrollable, atStart, atEnd)` on the .NET object, on change only.
//
// The model is the @shadcn/react message-scroller primitive: follow the bottom only while the
// reader is already at it, release follow on a deliberate scroll away, re-arm on return. Scroll
// work is coalesced on requestAnimationFrame, so a streamed reply never costs a render.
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
  return state.viewport.querySelector(CONTENT_SELECTOR);
}

/** Measures the viewport: overflow plus the two edges, with the published tolerance. */
function measure(state) {
  const viewport = state.viewport;
  const top = viewport.scrollTop || 0;
  const max = maxScrollTop(viewport);

  return {
    top,
    max,
    scrollable: max > EDGE_TOLERANCE,
    atStart: top <= EDGE_TOLERANCE,
    atEnd: max <= top + EDGE_TOLERANCE,
  };
}

/** Arms follow-bottom at the live edge, releases it on an upward scroll unless a jump is running. */
function reconcileFollow(state, snapshot) {
  // Content growing past the live edge also reads as "not at the end", but only a scrollbar drag
  // moves scrollTop up. Growth must not release follow: the content observer is coalesced onto a
  // frame, so a commit can observe the grown content before the autoscroll catches up.
  const scrolledUp = snapshot.top < state.lastScrollTop - POSITION_EPSILON;

  state.lastScrollTop = snapshot.top;

  if (isAutoScroll(state) && snapshot.max - snapshot.top <= state.edgeThreshold) {
    state.following = true;
  } else if (state.following && scrolledUp && !state.programmatic) {
    state.following = false;
  }
}

function notifyDotNet(state, scrollable, atStart, atEnd) {
  if (!state.dotnet) {
    return;
  }

  try {
    const result = state.dotnet.invokeMethodAsync("OnScrollState", scrollable, atStart, atEnd);
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    // The circuit is gone; there is nothing left to report to.
  }
}

/**
 * Writes the snapshot onto the root and the viewport and forwards it to .NET on change.
 * While follow-bottom is engaged the scroller is already closing the gap a streamed chunk opens,
 * so publishing it as scrollable toward the end would strobe the button once per chunk — the same
 * suppression the primitive does in commitScrollState.
 */
function publish(state, snapshot) {
  const atEnd = state.following ? true : snapshot.atEnd;
  const scrollable = [snapshot.atStart ? null : "start", atEnd ? null : "end"]
    .filter(Boolean)
    .join(" ");

  for (const element of [state.root, state.viewport]) {
    if (!element) {
      continue;
    }

    if (scrollable) {
      element.setAttribute("data-scrollable", scrollable);
    } else {
      element.removeAttribute("data-scrollable");
    }
  }

  const changed =
    state.scrollable !== snapshot.scrollable ||
    state.atStart !== snapshot.atStart ||
    state.atEnd !== atEnd;

  state.scrollable = snapshot.scrollable;
  state.atStart = snapshot.atStart;
  state.atEnd = atEnd;

  if (changed) {
    notifyDotNet(state, snapshot.scrollable, snapshot.atStart, atEnd);
  }
}

function publishFromMeasure(state) {
  const snapshot = measure(state);
  reconcileFollow(state, snapshot);
  publish(state, snapshot);
}

/** Coalesces scroll, resize and mutation work onto one animation frame. */
function schedule(state, work) {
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

function setAutoScrolling(state, on) {
  window.clearTimeout(state.autoScrollingTimer);
  state.autoScrollingTimer = 0;

  toggleAttribute(state.root, "data-autoscrolling", on);
  toggleAttribute(state.viewport, "data-autoscrolling", on);

  if (on) {
    state.autoScrollingTimer = window.setTimeout(() => {
      state.autoScrollingTimer = 0;
      if (state.disposed) {
        return;
      }
      toggleAttribute(state.root, "data-autoscrolling", false);
      toggleAttribute(state.viewport, "data-autoscrolling", false);
    }, AUTOSCROLLING_CLEAR_DELAY);
  }
}

/** Suppresses the intent-based release while a jump animates, then hands control back. */
function beginProgrammatic(state) {
  state.programmatic = true;
  window.clearTimeout(state.programmaticTimer);
  state.programmaticTimer = window.setTimeout(() => {
    state.programmaticTimer = 0;
    state.programmatic = false;
  }, AUTOSCROLLING_CLEAR_DELAY);
}

function scrollToEdge(state, direction, behavior) {
  const reduced = behavior === "smooth" && prefersReducedMotion();
  const top = direction === "start" ? 0 : maxScrollTop(state.viewport);

  state.viewport.scrollTo({
    top,
    behavior: reduced ? "auto" : behavior,
  });
}

/** Removes the opening hold so the styled viewport becomes visible. */
function clearPendingScroll(state) {
  toggleAttribute(state.root, "data-pending-scroll", false);
  toggleAttribute(state.viewport, "data-pending-scroll", false);
}

/**
 * Applies the opening position once, on the first non-empty render: `end`, `last-anchor` (the last
 * anchor at the reading line, or the end when its turn already fits) or nothing for `start`.
 */
function applyOpeningPosition(state) {
  const content = resolveContent(state);
  const items = content ? content.children.length : 0;

  // Nothing to open onto yet: the primitive clears the hold and retries on the first rows.
  if (items === 0) {
    clearPendingScroll(state);
    return;
  }

  const position = state.defaultScrollPosition;

  if (position !== "start") {
    let target = null;

    if (position === "last-anchor") {
      const anchors = content.querySelectorAll("[data-scroll-anchor='true']");
      const anchor = anchors.length > 0 ? anchors[anchors.length - 1] : null;

      if (anchor) {
        const viewportRect = state.viewport.getBoundingClientRect();
        const anchorRect = anchor.getBoundingClientRect();
        const anchorTop = anchorRect.top - viewportRect.top;
        const turnHeight = state.viewport.scrollHeight - anchorTop;

        // A short last turn already fits below the anchor, so opening at the end shows the whole
        // turn without leaving a blank gap beneath it.
        if (turnHeight > state.viewport.clientHeight) {
          target =
            state.viewport.scrollTop +
            anchorTop -
            state.scrollMargin -
            state.scrollPreviousItemPeek;
        }
      }
    }

    if (target === null) {
      target = maxScrollTop(state.viewport);
    }

    state.viewport.scrollTop = Math.max(0, target);
    state.lastScrollTop = state.viewport.scrollTop;
  }

  state.openingApplied = true;
  clearPendingScroll(state);
}

function userScrollIntent(state) {
  if (state.following) {
    state.following = false;
    schedule(state, () => publishFromMeasure(state));
  }
}

/** Content grew (rows appended, a reply streamed, the pane resized): follow, or just re-measure. */
function handleContentChange(state) {
  schedule(state, () => {
    if (state.disposed) {
      return;
    }

    if (!state.openingApplied) {
      applyOpeningPosition(state);
      publishFromMeasure(state);
      return;
    }

    if (isAutoScroll(state) && state.following) {
      setAutoScrolling(state, true);
      scrollToEdge(state, "end", "auto");
    }

    publishFromMeasure(state);
  });
}

/** Watches the content node itself: appended rows, or the pane's height changing. */
function syncContent(state) {
  const content = resolveContent(state);

  if (content === state.content && state.contentObserver) {
    return;
  }

  if (state.contentObserver) {
    state.contentObserver.disconnect();
    state.contentObserver = null;
  }

  state.content = content;

  if (!content) {
    return;
  }

  if (state.resizeObserver) {
    state.resizeObserver.observe(content);
  }

  if (typeof MutationObserver !== "undefined") {
    state.contentObserver = new MutationObserver(() => handleContentChange(state));
    state.contentObserver.observe(content, { childList: true });
  }
}

function attachObservers(state) {
  const viewport = state.viewport;

  if (typeof ResizeObserver !== "undefined") {
    state.resizeObserver = new ResizeObserver(() => handleContentChange(state));
    state.resizeObserver.observe(viewport);
  }

  if (typeof MutationObserver !== "undefined") {
    // The content element itself can be added or replaced by Blazor (an empty/loaded switch), so
    // the viewport is watched as well as the current content node.
    state.viewportObserver = new MutationObserver(() => {
      syncContent(state);
      handleContentChange(state);
    });
    state.viewportObserver.observe(viewport, { childList: true });
  }

  syncContent(state);
}

function attachListeners(state) {
  const viewport = state.viewport;

  const onScroll = () => schedule(state, () => publishFromMeasure(state));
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

/**
 * Binds the scroll behaviour to one MessageScroller frame.
 * `options` carries the frame's resolved settings: `{ autoScroll, defaultScrollPosition,
 * scrollEdgeThreshold, scrollMargin, scrollPreviousItemPeek }`. Safe to call twice (the previous
 * binding is torn down) and safe on the server (no DOM access without a root).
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
    defaultScrollPosition:
      typeof options.defaultScrollPosition === "string" ? options.defaultScrollPosition : "end",
    edgeThreshold: readNumber(options.scrollEdgeThreshold, 8),
    scrollMargin: readNumber(options.scrollMargin, 0),
    scrollPreviousItemPeek: readNumber(options.scrollPreviousItemPeek, 64),
    following: false,
    lastScrollTop: viewport.scrollTop || 0,
    programmatic: false,
    openingApplied: false,
    scrollable: false,
    atStart: true,
    atEnd: true,
    frame: 0,
    autoScrollingTimer: 0,
    programmaticTimer: 0,
    resizeObserver: null,
    contentObserver: null,
    viewportObserver: null,
    cleanup: [],
    disposed: false,
  };

  instances.set(root, state);

  attachListeners(state);
  attachObservers(state);

  // Applied synchronously: the viewport is hidden by data-pending-scroll until this point.
  if (state.defaultScrollPosition === "start") {
    state.openingApplied = true;
    clearPendingScroll(state);
  } else {
    applyOpeningPosition(state);
  }

  publishFromMeasure(state);
}

/**
 * Scrolls the viewport toward one transcript edge. `direction` is `"start"` or `"end"`; the move
 * is smooth unless the reader prefers reduced motion, and an end jump re-arms follow-bottom when
 * `autoScroll` is on.
 */
export function scrollMessageScroller(root, viewport, direction) {
  const state = root ? instances.get(root) : null;

  if (state) {
    if (direction === "start") {
      state.following = false;
      setAutoScrolling(state, false);
      beginProgrammatic(state);
    } else {
      state.following = isAutoScroll(state);
      setAutoScrolling(state, true);
      beginProgrammatic(state);
    }

    scrollToEdge(state, direction === "start" ? "start" : "end", "smooth");
    return;
  }

  // The frame was not bound (or the module loaded twice): scroll the element directly.
  if (!viewport) {
    return;
  }

  viewport.scrollTo({
    top: direction === "start" ? 0 : maxScrollTop(viewport),
    behavior: prefersReducedMotion() ? "auto" : "smooth",
  });
}

/** Tears the binding down: observers, listeners, timers, frames and the mirrored data attributes. */
export function unbindMessageScroller(root) {
  const state = root ? instances.get(root) : null;

  if (!state) {
    return;
  }

  instances.delete(root);
  state.disposed = true;

  if (state.frame) {
    window.cancelAnimationFrame(state.frame);
    state.frame = 0;
  }

  window.clearTimeout(state.autoScrollingTimer);
  window.clearTimeout(state.programmaticTimer);
  state.autoScrollingTimer = 0;
  state.programmaticTimer = 0;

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
