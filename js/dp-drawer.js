// DB.Blazor.ShadcnUI - drawer swipe-to-dismiss.
//
// shadcn/ui's current Drawer (Base UI) dismisses with a swipe in the direction it was opened
// from. The Blazor port keeps that behaviour in this small module:
//
//   * the gesture only activates once it clearly wins the axis (6 px slop, 2 px bias), so a
//     horizontal scroll inside a bottom drawer keeps working;
//   * touch swipes that begin inside a scrollable area wait until that area reaches the edge in
//     the dismiss direction, exactly like the original viewport;
//   * pointer (mouse/pen) swipes start from the swipe handle, so selecting text in the content
//     is never stolen by the drawer;
//   * dragging writes a translate on the popup and fades the overlay; releasing past 50% of the
//     popup (or with a 0.5 px/ms flick) animates it out and asks Blazor to close the root;
//   * otherwise the popup snaps back with the same easing as the original.
//
// When `snapPoints` are supplied for a bottom drawer, the popup becomes viewport-high and is
// translated by the active snap offset (Base UI's `--drawer-snap-point-offset`). Dragging then
// moves both ways: up expands toward the full page, down collapses toward the smallest point and
// dismisses once the drag passes it. A settled full-page point sets `data-expanded`.
//
// Contract (called from DrawerContent.razor.cs):
//   bindDrawerContent(panel, dotnet, {
//     swipeDirection, swipeAxis, snapPoints, defaultSnapPoint, snapToSequentialPoints,
//   })
//   unbindDrawerContent(panel)
//
// The module is imported as an ES module, tolerates a prerendered page and a disconnected
// circuit, and never throws from an event listener.

const drawerBindings = new WeakMap();

const MIN_AXIS_SLOP = 6;
const AXIS_LOCK_BIAS = 2;
const MIN_SWIPE_THRESHOLD = 10;
const CLOSE_RATIO = 0.5;
const FAST_SWIPE_VELOCITY = 0.5; // px per ms
const MIN_RELEASE_VELOCITY = 0.2; // px per ms
const MIN_CLOSE_DURATION = 140;
const MAX_CLOSE_DURATION = 360;
const SNAP_BACK_DURATION = 260;
const SNAP_DURATION = 300;
const SNAP_VELOCITY_MULTIPLIER = 300;
const VELOCITY_SAMPLE_WINDOW = 80;
const MIN_VELOCITY_SAMPLE_DURATION = 4;

const SWIPE_DIRECTIONS = new Set(["down", "up", "left", "right"]);

// Pointer gestures start on the handle only; touch gestures may start anywhere. Interactive
// elements are still excluded from touch so a tap on a button/input stays a tap.
const INTERACTIVE_SELECTOR =
  "button,a,input,select,textarea,label,[role='button'],[contenteditable='true']";

const HANDLE_SELECTOR = '[data-slot="drawer-swipe-handle"]';

/** The direction a popup can be dismissed in, normalised to Base UI's names. */
function normalizeDirection(value) {
  return SWIPE_DIRECTIONS.has(value) ? value : "down";
}

/** The axis follows the direction; the explicit option is only a fallback for custom markup. */
function resolveAxis(value, direction) {
  if (value === "x" || value === "y") {
    return value;
  }

  return direction === "left" || direction === "right" ? "x" : "y";
}

/** `down`/`right` move toward the positive end, `up`/`left` toward the negative one. */
function directionSign(direction) {
  return direction === "up" || direction === "left" ? -1 : 1;
}

/** A monotonic timestamp, with a Date.now fallback for synthetic events. */
function eventTime(event) {
  const timeStamp = Number(event?.timeStamp);
  if (Number.isFinite(timeStamp) && timeStamp > 0) {
    return timeStamp;
  }

  return typeof performance !== "undefined" && typeof performance.now === "function"
    ? performance.now()
    : Date.now();
}

function clamp(value, min, max) {
  return Math.min(Math.max(value, min), max);
}

function isElement(target) {
  return typeof Element !== "undefined" && target instanceof Element;
}

/** The overlay sibling of the panel inside the drawer portal. */
function findOverlay(panel) {
  const parent = panel.parentElement;
  if (parent) {
    const overlay = parent.querySelector(':scope > [data-slot="drawer-overlay"]');
    if (overlay) {
      return overlay;
    }
  }

  const previous = panel.previousElementSibling;
  return previous?.getAttribute?.("data-slot") === "drawer-overlay" ? previous : null;
}

/** True when the gesture starts inside a non-collapsed selection of the panel. */
function hasTextSelection(panel) {
  const selection = panel.ownerDocument?.getSelection?.();
  if (!selection || selection.isCollapsed) {
    return false;
  }

  const within = (node) => {
    const element = node?.nodeType === 3 ? node.parentElement : node;
    return !!element && panel.contains(element);
  };

  return within(selection.anchorNode) || within(selection.focusNode);
}

/** Range inputs handle their own pointer drags; a drawer must not steal them. */
function isRangeInput(event) {
  const path = event.composedPath?.() ?? [];
  return path.some((node) => node?.tagName === "INPUT" && node.type === "range");
}

/** True when the pointer started on the swipe handle (or an explicitly allowed element). */
function allowsPointerSwipe(panel, target) {
  if (!isElement(target)) {
    return false;
  }

  return (
    target === panel ||
    !!target.closest?.(HANDLE_SELECTOR) ||
    !!target.closest?.("[data-drawer-swipe-allow]")
  );
}

function isScrollable(element, axis) {
  const view = element.ownerDocument?.defaultView;
  const style = view?.getComputedStyle?.(element);
  if (!style) {
    return false;
  }

  const overflow = axis === "y" ? style.overflowY : style.overflowX;
  if (!/(auto|scroll|overlay)/.test(overflow)) {
    return false;
  }

  return axis === "y"
    ? element.scrollHeight > element.clientHeight + 1
    : element.scrollWidth > element.clientWidth + 1;
}

/** The nearest scroll container between the target and the drawer panel, if any. */
function findScrollable(target, panel, axis) {
  let element = isElement(target) ? target : null;
  while (element && element !== panel) {
    if (isScrollable(element, axis)) {
      return element;
    }

    element = element.parentElement;
  }

  return null;
}

function scrollMetrics(element, axis) {
  return axis === "y"
    ? {
        offset: element.scrollTop,
        max: Math.max(0, element.scrollHeight - element.clientHeight),
      }
    : {
        offset: element.scrollLeft,
        max: Math.max(0, element.scrollWidth - element.clientWidth),
      };
}

/** Swipe-to-dismiss is allowed only at the edge the drag moves away from. */
function isAtSwipeEdge(scrollTarget, axis, direction) {
  if (!scrollTarget) {
    return true;
  }

  const { offset, max } = scrollMetrics(scrollTarget, axis);
  return direction === "down" || direction === "right" ? offset <= 1 : offset >= max - 1;
}

/** Schedules work for the next paint, with a timeout fallback for browsers without rAF. */
function nextFrame(callback) {
  const view = typeof window !== "undefined" ? window : null;
  if (view?.requestAnimationFrame) {
    view.requestAnimationFrame(callback);
    return;
  }

  setTimeout(callback, 0);
}

function viewportHeight(panel) {
  const view =
    panel.ownerDocument?.defaultView ?? (typeof window !== "undefined" ? window : null);
  return Math.max(
    1,
    view?.innerHeight ??
      panel.ownerDocument?.documentElement?.clientHeight ??
      panel.offsetHeight ??
      1,
  );
}

/**
 * Resolves Base UI's snap point values: numbers up to 1 are fractions of the viewport, numbers
 * above 1 are pixels. Duplicate heights collapse to the last entry, like the original.
 */
function resolveSnapPoints(values, viewport, panelHeight) {
  if (!Array.isArray(values)) {
    return [];
  }

  const points = [];
  for (const value of values) {
    const number = Number(value);
    if (!Number.isFinite(number)) {
      continue;
    }

    const height = number <= 1 ? clamp(number, 0, 1) * viewport : number;
    const clamped = clamp(height, 0, Math.min(panelHeight, viewport));
    points.push({ value: number, height: clamped, offset: Math.max(0, panelHeight - clamped) });
  }

  const deduped = [];
  for (let index = points.length - 1; index >= 0; index -= 1) {
    if (deduped.some((point) => Math.abs(point.offset - points[index].offset) <= 1)) {
      continue;
    }

    deduped.push(points[index]);
  }

  deduped.reverse();
  return deduped;
}

/** The overlay is never fully transparent at a snap point; it reaches 0.5 at the smallest one. */
function snapPointOpacity(offset, maxOffset) {
  return maxOffset > 0 ? 1 - 0.5 * clamp(offset / maxOffset, 0, 1) : 1;
}

function setSnapExpanded(binding, offset) {
  const expanded = offset <= 1;
  binding.panel.toggleAttribute("data-expanded", expanded);
  binding.panel.style.setProperty("--drawer-snap-point-offset", `${offset}px`);
}

/** The visible body height: the sheet minus the active offset and the handle above it. */
function snapBodyHeight(binding, offset) {
  return Math.max(0, binding.snapHeight - offset - (binding.handle?.offsetHeight ?? 0));
}

function nearestSnapPoint(points, target) {
  let nearest = points[0];
  let distance = Infinity;
  for (const point of points) {
    const nextDistance = Math.abs(point.offset - target);
    if (nextDistance < distance) {
      distance = nextDistance;
      nearest = point;
    }
  }

  return nearest;
}

function invokeSnapPointChanged(binding, value) {
  if (binding.disposed || binding.lastSnapPoint === value) {
    return;
  }

  binding.lastSnapPoint = value;
  try {
    const promise = binding.dotnet?.invokeMethodAsync?.("OnSnapPointChanged", value);
    promise?.catch?.(() => {});
  } catch {
    // The circuit is gone; the visual state is already in the DOM.
  }
}

/**
 * Puts a bottom drawer into snap-point mode: the popup becomes viewport-high and is translated
 * down by the active snap offset, so dragging up reveals more of the same content without a
 * layout change. This is the same model as Base UI's `--drawer-snap-point-offset`.
 */
function applySnapPoints(binding, options) {
  const values = options?.snapPoints;
  if (binding.direction !== "down" || !Array.isArray(values) || values.length === 0) {
    return;
  }

  const panel = binding.panel;
  const overlay = binding.overlay;
  const body = binding.body;
  const viewport = viewportHeight(panel);

  panel.style.height = `${viewport}px`;
  panel.style.maxHeight = `${viewport}px`;
  panel.style.marginTop = "0";
  panel.style.marginBottom = "0";

  const panelHeight = Math.max(1, panel.offsetHeight || viewport);
  const points = resolveSnapPoints(values, viewport, panelHeight);
  if (!points.length) {
    return;
  }

  const defaultValue = Number(options?.defaultSnapPoint);
  const defaultPoint =
    points.find(
      (point) => Number.isFinite(defaultValue) && Math.abs(point.value - defaultValue) < 0.0001,
    ) ?? points[0];

  binding.snapPoints = points;
  binding.snapHeight = panelHeight;
  binding.size = panelHeight;
  binding.maxOffset = Math.max(...points.map((point) => point.offset));
  binding.snapToSequentialPoints = options?.snapToSequentialPoints === true;
  binding.activeSnapPoint = defaultPoint;
  binding.activeOffset = defaultPoint.offset;
  binding.offset = defaultPoint.offset;
  binding.dragBaseOffset = defaultPoint.offset;
  binding.lastSnapPoint = defaultPoint.value;

  // The popup is viewport-high, but the sheet itself is the visible snap height: pinning the body
  // to that height keeps the header at the top and the footer buttons at the visible bottom edge.
  if (body) {
    body.style.flex = "0 0 auto";
    body.style.transition = "none";
    body.style.height = `${snapBodyHeight(binding, defaultPoint.offset)}px`;
  }

  // The CSS enter keyframes target a content-sized popup; in snap mode the translate is the
  // animation, so disable them and open from the closed offset to the default snap point.
  panel.style.animation = "none";
  panel.style.transition = "none";
  panel.style.transform = `translate3d(0, ${panelHeight}px, 0)`;
  if (overlay) {
    overlay.style.animation = "none";
    overlay.style.transition = "none";
    overlay.style.opacity = "0";
  }

  setSnapExpanded(binding, defaultPoint.offset);

  nextFrame(() => {
    if (binding.disposed) {
      return;
    }

    panel.style.transition = `transform ${SNAP_DURATION}ms cubic-bezier(0.32, 0.72, 0, 1)`;
    panel.style.transform = `translate3d(0, ${defaultPoint.offset}px, 0)`;

    if (overlay) {
      overlay.style.transition = `opacity ${SNAP_DURATION}ms cubic-bezier(0.32, 0.72, 0, 1)`;
      overlay.style.opacity = `${snapPointOpacity(defaultPoint.offset, binding.maxOffset)}`;
    }
  });
}

/** Runs `done` on the first matching transitionend, with a timer fallback. */
function afterTransition(element, property, duration, done) {
  let finished = false;
  let timer = 0;

  const finish = () => {
    if (finished) {
      return;
    }

    finished = true;
    element.removeEventListener("transitionend", onEnd);
    if (timer) {
      clearTimeout(timer);
    }

    done();
  };

  const onEnd = (event) => {
    if (event.target === element && (!property || event.propertyName === property)) {
      finish();
    }
  };

  element.addEventListener("transitionend", onEnd);
  timer = setTimeout(finish, duration + 80);

  return {
    cancel() {
      if (finished) {
        return;
      }

      finished = true;
      element.removeEventListener("transitionend", onEnd);
      if (timer) {
        clearTimeout(timer);
      }
    },
    finish,
  };
}

/** Saves the inline styles a swipe overwrites, so a snap-back restores the exact prior state. */
function saveStyles(binding) {
  const panel = binding.panel;
  const overlay = binding.overlay;

  binding.saved = {
    transform: panel.style.transform,
    transition: panel.style.transition,
    animation: panel.style.animation,
    userSelect: panel.style.userSelect,
    height: panel.style.height,
    maxHeight: panel.style.maxHeight,
    marginTop: panel.style.marginTop,
    marginBottom: panel.style.marginBottom,
    overlayOpacity: overlay?.style.opacity ?? "",
    overlayTransition: overlay?.style.transition ?? "",
    overlayAnimation: overlay?.style.animation ?? "",
  };
}

function restoreStyles(binding) {
  const panel = binding.panel;
  const overlay = binding.overlay;
  const saved = binding.saved;
  binding.saved = null;

  panel.style.removeProperty("--drawer-swipe-progress");
  panel.removeAttribute("data-swiping");

  if (saved) {
    panel.style.transform = saved.transform;
    panel.style.transition = saved.transition;
    panel.style.animation = saved.animation;
    panel.style.userSelect = saved.userSelect;
    panel.style.height = saved.height;
    panel.style.maxHeight = saved.maxHeight;
    panel.style.marginTop = saved.marginTop;
    panel.style.marginBottom = saved.marginBottom;
  }

  if (overlay) {
    overlay.style.removeProperty("--drawer-swipe-progress");
    overlay.removeAttribute("data-swiping");
    if (saved) {
      overlay.style.opacity = saved.overlayOpacity;
      overlay.style.transition = saved.overlayTransition;
      overlay.style.animation = saved.overlayAnimation;
    }
  }
}

function beginDrag(binding, x, y, timeStamp) {
  const panel = binding.panel;
  const overlay = binding.overlay;

  binding.transition?.cancel();
  binding.transition = null;
  binding.dragging = true;
  binding.startX = x;
  binding.startY = y;
  binding.displacement = 0;
  binding.samples = [];
  binding.size =
    binding.axis === "y" ? Math.max(1, panel.offsetHeight) : Math.max(1, panel.offsetWidth);

  if (binding.snapPoints.length > 0) {
    binding.dragBaseOffset = binding.activeOffset;
    binding.offset = binding.activeOffset;
    binding.size = binding.snapHeight;
  }

  saveStyles(binding);

  // A running entry animation overrides inline transforms; stop it before the drag starts.
  panel.style.animation = "none";
  panel.style.transition = "none";
  panel.style.userSelect = "none";
  panel.setAttribute("data-swiping", "");

  if (binding.body) {
    binding.body.style.transition = "none";
  }

  if (overlay) {
    overlay.style.animation = "none";
    overlay.style.transition = "none";
    overlay.setAttribute("data-swiping", "");
  }

  recordSample(binding, binding.snapPoints.length > 0 ? binding.dragBaseOffset : 0, timeStamp);
}

function recordSample(binding, displacement, timeStamp) {
  const samples = binding.samples;
  samples.push({ time: timeStamp, displacement });

  // Only the tail of the gesture matters for the release velocity.
  while (samples.length > 8) {
    samples.shift();
  }
}

/** The release velocity in px/ms, or 0 when the finger rested before release. */
function releaseVelocity(binding, timeStamp) {
  const samples = binding.samples;
  if (!samples.length) {
    return 0;
  }

  const last = samples[samples.length - 1];
  if (timeStamp - last.time > VELOCITY_SAMPLE_WINDOW) {
    return 0;
  }

  let first = last;
  for (let index = samples.length - 1; index >= 0; index -= 1) {
    if (timeStamp - samples[index].time <= VELOCITY_SAMPLE_WINDOW) {
      first = samples[index];
    } else {
      break;
    }
  }

  const duration = Math.max(timeStamp - first.time, MIN_VELOCITY_SAMPLE_DURATION);
  return (last.displacement - first.displacement) / duration;
}

function updateDrag(binding, x, y, timeStamp) {
  const panel = binding.panel;
  const overlay = binding.overlay;

  if (binding.snapPoints.length > 0) {
    const dy = y - binding.startY;
    const rawOffset = binding.dragBaseOffset + dy;
    let offset = rawOffset;
    if (offset < 0) {
      // The full-page point is the upper bound; dragging further up must not lift the popup off
      // the viewport edge.
      offset = 0;
    } else if (offset > binding.maxOffset) {
      // Dragging below the smallest snap point remains elastic until the release decides whether
      // it snaps back or dismisses.
      offset = binding.maxOffset + Math.sqrt(offset - binding.maxOffset);
    }

    binding.rawOffset = rawOffset;
    binding.offset = offset;
    panel.style.transform = `translate3d(0, ${offset}px, 0)`;
    if (binding.body) {
      binding.body.style.height = `${snapBodyHeight(binding, offset)}px`;
    }
    panel.style.setProperty(
      "--drawer-swipe-progress",
      `${binding.maxOffset > 0 ? clamp(offset / binding.maxOffset, 0, 1) : 0}`,
    );

    if (overlay) {
      overlay.style.opacity = `${snapPointOpacity(offset, binding.maxOffset)}`;
      overlay.style.setProperty(
        "--drawer-swipe-progress",
        `${binding.maxOffset > 0 ? clamp(offset / binding.maxOffset, 0, 1) : 0}`,
      );
    }

    setSnapExpanded(binding, offset);
    recordSample(binding, offset, timeStamp);
    return;
  }

  const sign = directionSign(binding.direction);
  const raw = (binding.axis === "y" ? y - binding.startY : x - binding.startX) * sign;
  const displacement = Math.max(0, raw);
  const size = Math.max(1, binding.size);
  // Past the popup size the movement is damped, so it feels elastic instead of falling away.
  const damped = displacement > size ? size + Math.sqrt(displacement - size) : displacement;
  const translate = damped * sign;
  const progress = clamp(displacement / size, 0, 1);

  binding.displacement = displacement;
  panel.style.transform =
    binding.axis === "y"
      ? `translate3d(0, ${translate}px, 0)`
      : `translate3d(${translate}px, 0, 0)`;
  panel.style.setProperty("--drawer-swipe-progress", `${progress}`);

  if (overlay) {
    overlay.style.opacity = `${1 - progress}`;
    overlay.style.setProperty("--drawer-swipe-progress", `${progress}`);
  }

  recordSample(binding, displacement, timeStamp);
}

function removePointerListeners(binding) {
  const doc = binding.panel.ownerDocument;
  if (binding.pointerMove) {
    doc.removeEventListener("pointermove", binding.pointerMove, true);
    binding.pointerMove = null;
  }

  if (binding.pointerUp) {
    doc.removeEventListener("pointerup", binding.pointerUp, true);
    doc.removeEventListener("pointercancel", binding.pointerUp, true);
    binding.pointerUp = null;
  }
}

function releasePointerCapture(binding) {
  if (binding.pointerId == null) {
    return;
  }

  try {
    if (binding.panel.hasPointerCapture?.(binding.pointerId)) {
      binding.panel.releasePointerCapture?.(binding.pointerId);
    }
  } catch {
    // The pointer can be gone already (pointercancel, node removed): nothing to release.
  }

  binding.pointerId = null;
}

function resetInteraction(binding) {
  removePointerListeners(binding);
  releasePointerCapture(binding);
  binding.pending = null;
  binding.dragging = false;
  binding.startX = 0;
  binding.startY = 0;
}

/** Animates the popup fully out, suppresses the CSS exit animation, then asks Blazor to close. */
function dismissWithAnimation(binding, velocity) {
  const panel = binding.panel;
  const overlay = binding.overlay;
  const size = Math.max(1, binding.size);
  const displacement = binding.displacement ?? 0;
  const remaining = Math.max(1, size - displacement);
  const speed = Math.max(velocity, MIN_RELEASE_VELOCITY);
  const duration = clamp(remaining / speed, MIN_CLOSE_DURATION, MAX_CLOSE_DURATION);
  const sign = directionSign(binding.direction);
  const distance = size + 2;
  const translate = distance * sign;

  binding.dismissing = true;
  panel.removeAttribute("data-swiping");
  panel.removeAttribute("data-expanded");
  overlay?.removeAttribute("data-swiping");

  panel.style.transition = `transform ${duration}ms cubic-bezier(0.22, 1, 0.36, 1)`;
  panel.style.transform =
    binding.axis === "y"
      ? `translate3d(0, ${translate}px, 0)`
      : `translate3d(${translate}px, 0, 0)`;

  if (overlay) {
    overlay.style.transition = `opacity ${duration}ms cubic-bezier(0.22, 1, 0.36, 1)`;
    overlay.style.opacity = "0";
  }

  binding.transition?.cancel();
  binding.transition = afterTransition(panel, "transform", duration, () => {
    binding.transition = null;
    // The inline transform is already off-screen: disabling the keyframes avoids a flash back
    // to the resting position while the root plays its two-phase close.
    panel.style.animation = "none";
    if (overlay) {
      overlay.style.animation = "none";
    }

    invokeDismiss(binding);
  });
}

/** Snaps the popup back to its resting position and restores the inline styles. */
function snapBack(binding) {
  const panel = binding.panel;
  const overlay = binding.overlay;

  panel.removeAttribute("data-swiping");
  overlay?.removeAttribute("data-swiping");

  panel.style.transition = `transform ${SNAP_BACK_DURATION}ms cubic-bezier(0.32, 0.72, 0, 1)`;
  panel.style.transform = "translate3d(0, 0, 0)";

  if (overlay) {
    overlay.style.transition = `opacity ${SNAP_BACK_DURATION}ms cubic-bezier(0.32, 0.72, 0, 1)`;
    overlay.style.opacity = "1";
  }

  binding.transition?.cancel();
  binding.transition = afterTransition(panel, "transform", SNAP_BACK_DURATION, () => {
    binding.transition = null;
    restoreStyles(binding);
  });
}

function invokeDismiss(binding) {
  if (binding.disposed || binding.dismissed) {
    return;
  }

  binding.dismissed = true;
  try {
    const promise = binding.dotnet?.invokeMethodAsync?.("OnSwipeDismissed");
    promise?.catch?.(() => {});
  } catch {
    // The circuit is gone; the visual state is already in the DOM.
  }
}

/** Decides whether the movement has won the axis and may start dragging. */
function tryClaim(binding, x, y, timeStamp) {
  const pending = binding.pending;
  if (!pending || pending.abandoned) {
    return false;
  }

  if (pending.claimed) {
    return true;
  }

  const dx = x - pending.startX;
  const dy = y - pending.startY;
  if (Math.abs(dx) < MIN_AXIS_SLOP && Math.abs(dy) < MIN_AXIS_SLOP) {
    return false;
  }

  const horizontal = Math.abs(dx) > Math.abs(dy) + AXIS_LOCK_BIAS;
  if (binding.axis === "y" && horizontal) {
    pending.abandoned = true;
    return false;
  }

  if (binding.axis === "x" && !horizontal) {
    pending.abandoned = true;
    return false;
  }

  const sign = directionSign(binding.direction);
  const raw = (binding.axis === "y" ? dy : dx) * sign;
  const hasSnapPoints = binding.snapPoints.length > 0;

  if (raw <= 0 && !hasSnapPoints) {
    // The gesture moves away from the dismiss edge: leave it to native scrolling/text selection.
    pending.abandoned = true;
    return false;
  }

  if (hasSnapPoints && raw < 0 && binding.activeOffset <= 0) {
    // Already full page: an upward drag belongs to the content, not to the drawer.
    pending.abandoned = true;
    return false;
  }

  // Inside a scroll container the drawer waits until the container reaches the edge it moves
  // away from: collapse needs the top edge, expand needs the bottom edge.
  if (pending.scrollTarget) {
    const { offset, max } = scrollMetrics(pending.scrollTarget, binding.axis);
    const atEdge = raw > 0 ? offset <= 1 : offset >= max - 1;
    if (!atEdge) {
      return false;
    }
  }

  pending.claimed = true;
  // Start from the current point: any travel that scrolled the content must not count as drag.
  beginDrag(binding, x, y, timeStamp);
  return true;
}

/** Animates the popup to a snap point and remembers the settled value. */
function snapToPoint(binding, point) {
  if (!point) {
    return;
  }

  const panel = binding.panel;
  const overlay = binding.overlay;

  binding.activeSnapPoint = point;
  binding.activeOffset = point.offset;
  binding.offset = point.offset;
  binding.rawOffset = point.offset;
  setSnapExpanded(binding, point.offset);

  panel.removeAttribute("data-swiping");
  overlay?.removeAttribute("data-swiping");
  panel.style.transition = `transform ${SNAP_DURATION}ms cubic-bezier(0.32, 0.72, 0, 1)`;
  panel.style.transform = `translate3d(0, ${point.offset}px, 0)`;
  if (binding.body) {
    binding.body.style.transition = `height ${SNAP_DURATION}ms cubic-bezier(0.32, 0.72, 0, 1)`;
    binding.body.style.height = `${snapBodyHeight(binding, point.offset)}px`;
  }

  if (overlay) {
    overlay.style.transition = `opacity ${SNAP_DURATION}ms cubic-bezier(0.32, 0.72, 0, 1)`;
    overlay.style.opacity = `${snapPointOpacity(point.offset, binding.maxOffset)}`;
  }

  binding.transition?.cancel();
  binding.transition = afterTransition(panel, "transform", SNAP_DURATION, () => {
    binding.transition = null;
    panel.style.transition = "";
    if (binding.body) {
      binding.body.style.transition = "";
    }
    invokeSnapPointChanged(binding, point.value);
  });
}

/** Chooses the next snap point (or dismisses) after a drag in snap-point mode. */
function finishSnapDrag(binding, cancelled, timeStamp) {
  const wasDragging = binding.dragging;
  const velocity = cancelled ? 0 : releaseVelocity(binding, timeStamp);
  const offset = binding.offset ?? binding.activeOffset;
  const rawOffset = binding.rawOffset ?? offset;
  const panelHeight = binding.snapHeight;
  const maxOffset = binding.maxOffset;

  resetInteraction(binding);

  if (!wasDragging) {
    return;
  }

  if (cancelled) {
    snapToPoint(binding, binding.activeSnapPoint);
    return;
  }

  // The smallest snap point is the resting state; pulling below it dismisses the drawer once the
  // drag is far enough or quick enough, like Base UI's target-offset comparison.
  const beyond = rawOffset - maxOffset;
  if (beyond > Math.max(24, panelHeight * 0.15) || (beyond > 0 && velocity > FAST_SWIPE_VELOCITY)) {
    binding.displacement = clamp(offset, 0, panelHeight);
    dismissWithAnimation(binding, velocity);
    return;
  }

  let target;
  if (binding.snapToSequentialPoints) {
    const points = binding.snapPoints;
    const currentIndex = points.indexOf(binding.activeSnapPoint);
    const delta = offset - binding.activeOffset;
    let nextIndex = currentIndex;
    if (delta > 4) {
      nextIndex = Math.min(points.length - 1, currentIndex + 1);
    } else if (delta < -4) {
      nextIndex = Math.max(0, currentIndex - 1);
    }

    target = points[nextIndex] ?? binding.activeSnapPoint;
  } else {
    const projected = clamp(offset + velocity * SNAP_VELOCITY_MULTIPLIER, 0, maxOffset);
    target = nearestSnapPoint(binding.snapPoints, projected);
  }

  snapToPoint(binding, target);
}

function finishDrag(binding, cancelled, timeStamp) {
  if (binding.snapPoints.length > 0) {
    finishSnapDrag(binding, cancelled, timeStamp);
    return;
  }

  const wasDragging = binding.dragging;
  const velocity = cancelled ? 0 : releaseVelocity(binding, timeStamp);
  const size = binding.size;
  const displacement = binding.displacement ?? 0;
  const threshold = Math.max(size * CLOSE_RATIO, MIN_SWIPE_THRESHOLD);
  const shouldDismiss =
    wasDragging &&
    !cancelled &&
    displacement > 0 &&
    (displacement >= threshold || velocity >= FAST_SWIPE_VELOCITY);

  resetInteraction(binding);

  if (!wasDragging) {
    return;
  }

  if (shouldDismiss) {
    dismissWithAnimation(binding, velocity);
  } else {
    snapBack(binding);
  }
}

function onPointerDown(binding, event) {
  if (
    binding.disposed ||
    binding.dismissing ||
    event.button !== 0 ||
    event.pointerType === "touch" ||
    !allowsPointerSwipe(binding.panel, event.target) ||
    hasTextSelection(binding.panel)
  ) {
    return;
  }

  const scrollTarget = findScrollable(event.target, binding.panel, binding.axis);
  if (
    scrollTarget &&
    binding.snapPoints.length === 0 &&
    !isAtSwipeEdge(scrollTarget, binding.axis, binding.direction)
  ) {
    return;
  }

  binding.pending = {
    startX: event.clientX,
    startY: event.clientY,
    scrollTarget,
    claimed: false,
    abandoned: false,
  };
  binding.pointerId = event.pointerId;

  try {
    binding.panel.setPointerCapture?.(event.pointerId);
  } catch {
    // A synthetic pointer (tests) may not support capture; document listeners still work.
  }

  const doc = binding.panel.ownerDocument;
  binding.pointerMove = (moveEvent) => {
    if (moveEvent.buttons === 0) {
      finishDrag(binding, false, eventTime(moveEvent));
      return;
    }

    if (!tryClaim(binding, moveEvent.clientX, moveEvent.clientY, eventTime(moveEvent))) {
      return;
    }

    if (moveEvent.cancelable) {
      moveEvent.preventDefault();
    }

    updateDrag(binding, moveEvent.clientX, moveEvent.clientY, eventTime(moveEvent));
  };

  binding.pointerUp = (upEvent) => {
    finishDrag(binding, upEvent.type === "pointercancel", eventTime(upEvent));
  };

  doc.addEventListener("pointermove", binding.pointerMove, true);
  doc.addEventListener("pointerup", binding.pointerUp, true);
  doc.addEventListener("pointercancel", binding.pointerUp, true);
}

function onTouchStart(binding, event) {
  if (
    binding.disposed ||
    binding.dismissing ||
    event.touches.length !== 1 ||
    isRangeInput(event) ||
    hasTextSelection(binding.panel)
  ) {
    return;
  }

  const touch = event.touches[0];
  if (!touch) {
    return;
  }

  binding.pending = {
    startX: touch.clientX,
    startY: touch.clientY,
    scrollTarget: findScrollable(event.target, binding.panel, binding.axis),
    claimed: false,
    abandoned: false,
  };
}

function onTouchMove(binding, event) {
  const pending = binding.pending;
  const touch = event.touches[0];
  if (!pending || !touch || event.touches.length !== 1) {
    return;
  }

  if (!tryClaim(binding, touch.clientX, touch.clientY, eventTime(event))) {
    return;
  }

  if (event.cancelable) {
    event.preventDefault();
  }

  // Claim the gesture before the browser hands it to a scroll view.
  event.stopPropagation();
  updateDrag(binding, touch.clientX, touch.clientY, eventTime(event));
}

function onTouchEnd(binding, event) {
  finishDrag(binding, event.type === "touchcancel", eventTime(event));
}

/** Adds the panel/document listeners owned by one open drawer. */
function attach(binding) {
  const panel = binding.panel;
  const doc = panel.ownerDocument;

  binding.onPointerDown = (event) => onPointerDown(binding, event);
  binding.onTouchStart = (event) => onTouchStart(binding, event);
  binding.onTouchMove = (event) => onTouchMove(binding, event);
  binding.onTouchEnd = (event) => onTouchEnd(binding, event);

  panel.addEventListener("pointerdown", binding.onPointerDown);
  panel.addEventListener("touchstart", binding.onTouchStart, { passive: true });

  // Non-passive document listeners: the swipe must be able to prevent native scrolling, and the
  // finger may travel outside the popup before it is released.
  doc.addEventListener("touchmove", binding.onTouchMove, { passive: false, capture: true });
  doc.addEventListener("touchend", binding.onTouchEnd, true);
  doc.addEventListener("touchcancel", binding.onTouchEnd, true);
}

/** Removes every listener added by {@link attach}; safe to call twice. */
function detach(binding) {
  const panel = binding.panel;
  const doc = panel.ownerDocument;

  if (binding.onPointerDown) {
    panel.removeEventListener("pointerdown", binding.onPointerDown);
    binding.onPointerDown = null;
  }

  if (binding.onTouchStart) {
    panel.removeEventListener("touchstart", binding.onTouchStart);
    binding.onTouchStart = null;
  }

  if (binding.onTouchMove) {
    doc.removeEventListener("touchmove", binding.onTouchMove, true);
    binding.onTouchMove = null;
  }

  if (binding.onTouchEnd) {
    doc.removeEventListener("touchend", binding.onTouchEnd, true);
    doc.removeEventListener("touchcancel", binding.onTouchEnd, true);
    binding.onTouchEnd = null;
  }
}

/**
 * Binds the swipe-to-dismiss gesture to a drawer popup. Repeated calls replace the previous
 * binding, which is what a direction change or a re-render after opening does.
 *
 * @param {HTMLElement} panel The `[data-slot="drawer-content"]` popup.
 * @param {object} dotnet The `DotNetObjectReference` of the DrawerContent.
 * @param {object} [options] `{ swipeDirection, swipeAxis }`.
 * @returns {boolean} True when the panel is a valid target.
 */
export function bindDrawerContent(panel, dotnet, options = {}) {
  if (!panel) {
    return false;
  }

  unbindDrawerContent(panel);

  const direction = normalizeDirection(options?.swipeDirection);
  const binding = {
    panel,
    dotnet,
    direction,
    axis: resolveAxis(options?.swipeAxis, direction),
    overlay: findOverlay(panel),
    body: panel.querySelector('[data-slot="drawer-body"]'),
    handle: panel.querySelector('[data-slot="drawer-swipe-handle"]'),
    disposed: false,
    dismissing: false,
    dismissed: false,
    dragging: false,
    pending: null,
    pointerId: null,
    pointerMove: null,
    pointerUp: null,
    onPointerDown: null,
    onTouchStart: null,
    onTouchMove: null,
    onTouchEnd: null,
    transition: null,
    saved: null,
    samples: [],
    size: 1,
    displacement: 0,
    startX: 0,
    startY: 0,
    snapPoints: [],
    snapHeight: 1,
    maxOffset: 0,
    activeSnapPoint: null,
    activeOffset: 0,
    dragBaseOffset: 0,
    offset: 0,
    rawOffset: 0,
    snapToSequentialPoints: false,
    lastSnapPoint: null,
  };

  drawerBindings.set(panel, binding);
  attach(binding);
  applySnapPoints(binding, options);
  return true;
}

/** Releases the gesture and any in-flight transition. Safe when never bound. */
export function unbindDrawerContent(panel) {
  if (!panel) {
    return;
  }

  const binding = drawerBindings.get(panel);
  if (!binding) {
    return;
  }

  drawerBindings.delete(panel);
  binding.disposed = true;
  binding.dotnet = null;

  binding.transition?.cancel();
  binding.transition = null;
  detach(binding);
  removePointerListeners(binding);

  // A snap-back interrupted by a close should not leave a half-dragged transform behind. When
  // the close came from the swipe itself, the off-screen transform is the desired final state.
  // Snap-point mode owns its height/transform until the panel is removed, so it is not restored.
  if (!binding.dismissing && binding.snapPoints.length === 0) {
    restoreStyles(binding);
  }
}
