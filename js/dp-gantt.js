// DB.Blazor.ShadcnUI — pointer and keyboard gestures for the Gantt chart.
//
// A drag cannot be expressed by the component model alone: the bar has to follow the pointer, the
// timeline has to auto-scroll, and the resulting day delta must be computed from the track geometry.
// This module owns that DOM work and reports only the final result through
// `DotNet.invokeMethodAsync("OnMoveAsync", id, start, end)` or
// `...("OnResizeAsync", id, start, end, edge)`. There is no .NET round-trip per frame.
//
// Keyboard movement follows the same contract: Alt+arrows move by a day, Shift+arrows resize the
// end edge and Alt+Shift+arrows resize the start edge. Every step is announced through the live
// region the component renders. The file is an ES module: no global namespace, no dependency.

const bindings = new WeakMap();

const ROOT_SELECTOR = '[data-slot="gantt"]';
const BAR_SELECTOR = '[data-slot="gantt-bar"]';
const RESIZE_SELECTOR = '[data-slot="gantt-resize"]';
const TRACK_SELECTOR = '[data-slot="gantt-track"]';
const TIMELINE_SELECTOR = '[data-slot="gantt-timeline"]';
const ANNOUNCER_SELECTOR = '[data-slot="gantt-announcer"]';

const DAY_MS = 86_400_000;

function pad(value) {
  return String(value).padStart(2, "0");
}

function parseDay(value) {
  if (!value) {
    return null;
  }

  const parts = value.split("-").map(Number);
  if (parts.length !== 3 || parts.some((part) => !Number.isFinite(part))) {
    return null;
  }

  return new Date(parts[0], parts[1] - 1, parts[2]);
}

function formatDay(instant) {
  return `${instant.getFullYear()}-${pad(instant.getMonth() + 1)}-${pad(instant.getDate())}`;
}

function startOfDay(instant) {
  return new Date(instant.getFullYear(), instant.getMonth(), instant.getDate());
}

function addDays(instant, days) {
  const copy = new Date(instant);
  copy.setDate(copy.getDate() + days);
  return copy;
}

function daysBetween(from, to) {
  return Math.round((startOfDay(to) - startOfDay(from)) / DAY_MS);
}

function format(template, ...values) {
  if (typeof template !== "string" || !template) {
    return "";
  }

  return template.replace(/\{(\d+)\}/g, (match, index) => {
    const value = values[Number(index)];
    return value === undefined || value === null ? "" : String(value);
  });
}

function announce(root, text) {
  const region = root?.querySelector?.(ANNOUNCER_SELECTOR);
  if (!region || !text) {
    return;
  }

  region.textContent = "";
  region.textContent = text;
}

function notify(dotnet, method, args) {
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function") {
    return;
  }

  try {
    const result = dotnet.invokeMethodAsync(method, ...args);
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

function autoScroll(root, event) {
  if (typeof window === "undefined") {
    return;
  }

  const edge = 44;
  const speed = 18;
  const timeline = root.querySelector?.(TIMELINE_SELECTOR);
  if (timeline) {
    const rect = timeline.getBoundingClientRect();
    if (event.clientX < rect.left + edge) {
      timeline.scrollLeft -= speed;
    } else if (event.clientX > rect.right - edge) {
      timeline.scrollLeft += speed;
    }
  }

  if (event.clientY < edge) {
    window.scrollBy?.(0, -speed);
  } else if (event.clientY > window.innerHeight - edge) {
    window.scrollBy?.(0, speed);
  }
}

function createGhost(bar) {
  const rect = bar.getBoundingClientRect();
  const ghost = bar.cloneNode(true);
  ghost.removeAttribute("data-slot");
  ghost.querySelectorAll("[data-slot]").forEach((element) => {
    element.removeAttribute("data-slot");
  });
  ghost.removeAttribute("tabindex");
  ghost.setAttribute("aria-hidden", "true");
  ghost.dataset.ganttGhost = "true";
  ghost.style.position = "fixed";
  ghost.style.left = `${rect.left}px`;
  ghost.style.top = `${rect.top}px`;
  ghost.style.width = `${rect.width}px`;
  ghost.style.height = `${rect.height}px`;
  ghost.style.margin = "0";
  ghost.style.zIndex = "60";
  ghost.style.pointerEvents = "none";
  ghost.style.opacity = "0.9";
  ghost.style.boxShadow = "0 6px 18px color-mix(in oklab, var(--foreground) 18%, transparent)";
  ghost.style.transition = "left 80ms linear, width 80ms ease";
  document.body.appendChild(ghost);
  return { ghost, rect };
}

/**
 * Binds one gantt chart. Calling it twice re-binds from scratch.
 *
 * @param {Element} root the `data-slot="gantt"` element.
 * @param {object} dotnet the `DotNetObjectReference` of the `Gantt` component.
 * @param {object} options `{ view, editable, resizable, days, rangeStart, rangeEnd, labels }`.
 */
export function bindGantt(root, dotnet, options = {}) {
  if (!root || typeof root.addEventListener !== "function") {
    return;
  }

  unbindGantt(root);

  const labels = options.labels ?? {};
  const days = Number.isFinite(options.days) ? Math.max(1, options.days) : 1;
  const editable = () => root.dataset.editable === "true";
  const resizable = () => root.dataset.resizable === "true";

  let drag = null;
  let cleanupWindow = null;
  let lastDragEnd = 0;

  const endDrag = () => {
    if (cleanupWindow) {
      cleanupWindow();
      cleanupWindow = null;
    }

    if (!drag) {
      return;
    }

    drag.ghost?.remove();
    if (drag.bar) {
      drag.bar.style.opacity = drag.originalOpacity ?? "";
      drag.bar.style.userSelect = drag.originalUserSelect ?? "";
      drag.bar.style.boxShadow = drag.originalBoxShadow ?? "";
      delete drag.bar.dataset.dragging;
    }

    if (typeof document !== "undefined") {
      document.body.style.userSelect = drag.originalBodyUserSelect ?? "";
      document.body.style.cursor = "";
    }

    drag = null;
  };

  const begin = (event, bar, resizeHandle) => {
    const start = parseDay(bar.dataset.start);
    const end = parseDay(bar.dataset.end);
    if (!start || !end) {
      return false;
    }

    const track = root.querySelector(TRACK_SELECTOR);
    if (!track) {
      return false;
    }

    const trackRect = track.getBoundingClientRect();
    const dayWidth = trackRect.width / days;
    if (!Number.isFinite(dayWidth) || dayWidth <= 0) {
      return false;
    }

    const { ghost, rect } = createGhost(bar);
    const mode = resizeHandle ? "resize" : "move";
    drag = {
      bar,
      ghost,
      mode,
      edge: resizeHandle?.dataset.edge === "start" ? "start" : "end",
      start,
      end,
      startX: event.clientX,
      startY: event.clientY,
      left: rect.left,
      width: rect.width,
      dayWidth,
      deltaDays: 0,
      originalOpacity: bar.style.opacity,
      originalUserSelect: bar.style.userSelect,
      originalBoxShadow: bar.style.boxShadow,
      originalBodyUserSelect: typeof document === "undefined" ? "" : document.body.style.userSelect,
    };

    bar.style.opacity = mode === "move" ? "0.35" : "0.5";
    bar.style.userSelect = "none";
    bar.style.boxShadow = "0 0 0 2px var(--ring)";
    bar.dataset.dragging = "true";
    if (typeof document !== "undefined") {
      document.body.style.userSelect = "none";
      document.body.style.cursor = "grabbing";
    }

    announce(
      root,
      format(mode === "resize" ? labels.resizing ?? labels.moved : labels.moving ?? labels.moved, bar.dataset.taskId ?? ""),
    );
    return true;
  };

  const finish = (event) => {
    if (!drag) {
      return;
    }

    const current = drag;
    const delta = current.deltaDays;
    let start = current.start;
    let end = current.end;

    if (current.mode === "resize") {
      if (current.edge === "start") {
        start = addDays(current.start, delta);
        end = current.end;
        if (start >= end) {
          start = addDays(end, -1);
        }
      } else {
        end = addDays(current.end, delta);
        start = current.start;
        if (end <= start) {
          end = addDays(start, 1);
        }
      }
    } else {
      start = addDays(current.start, delta);
      end = addDays(current.end, delta);
    }

    const unchanged =
      start.getTime() === current.start.getTime() && end.getTime() === current.end.getTime();
    if (!unchanged) {
      if (current.mode === "resize") {
        notify(dotnet, "OnResizeAsync", [
          current.bar.dataset.taskId ?? "",
          formatDay(start),
          formatDay(end),
          current.edge,
        ]);
        announce(root, format(labels.resized, current.bar.dataset.taskId ?? ""));
      } else {
        notify(dotnet, "OnMoveAsync", [
          current.bar.dataset.taskId ?? "",
          formatDay(start),
          formatDay(end),
        ]);
        announce(root, format(labels.moved, current.bar.dataset.taskId ?? ""));
      }
      lastDragEnd = Date.now();
    }

    endDrag();
    event?.preventDefault?.();
  };

  const onPointerDown = (event) => {
    if (!editable() || (event.button !== undefined && event.button !== 0)) {
      return;
    }

    const target = event.target;
    if (typeof target?.closest !== "function") {
      return;
    }

    const bar = target.closest(BAR_SELECTOR);
    if (!bar || !root.contains(bar) || bar.dataset.editable !== "true") {
      return;
    }

    const resizeHandle = target.closest(RESIZE_SELECTOR);
    if (resizeHandle && (!resizable() || !root.contains(resizeHandle))) {
      return;
    }

    if (!begin(event, bar, resizeHandle)) {
      return;
    }

    event.preventDefault?.();

    let moveFrame = 0;
    let pendingMove = null;

    const applyMove = (moveEvent) => {
      if (!drag) {
        return;
      }

      const deltaX = moveEvent.clientX - drag.startX;
      drag.deltaDays = Math.round(deltaX / drag.dayWidth);

      if (drag.mode === "move") {
        drag.ghost.style.left = `${drag.left + deltaX}px`;
      } else if (drag.edge === "start") {
        drag.ghost.style.left = `${drag.left + deltaX}px`;
        drag.ghost.style.width = `${Math.max(8, drag.width - deltaX)}px`;
      } else {
        drag.ghost.style.width = `${Math.max(8, drag.width + deltaX)}px`;
      }

      autoScroll(root, moveEvent);
    };

    const flushMove = () => {
      if (moveFrame && typeof cancelAnimationFrame === "function") {
        cancelAnimationFrame(moveFrame);
        moveFrame = 0;
      }

      const current = pendingMove;
      pendingMove = null;
      if (current && drag) {
        applyMove(current);
      }
    };

    const cancelMove = () => {
      if (moveFrame && typeof cancelAnimationFrame === "function") {
        cancelAnimationFrame(moveFrame);
        moveFrame = 0;
      }

      pendingMove = null;
    };

    const onPointerMove = (moveEvent) => {
      if (!drag) {
        return;
      }

      moveEvent.preventDefault?.();
      pendingMove = moveEvent;
      if (typeof requestAnimationFrame !== "function") {
        flushMove();
        return;
      }

      if (!moveFrame) {
        moveFrame = requestAnimationFrame(() => {
          moveFrame = 0;
          const current = pendingMove;
          pendingMove = null;
          if (current && drag) {
            applyMove(current);
          }
        });
      }
    };

    const onPointerUp = (upEvent) => {
      flushMove();
      finish(upEvent);
    };

    const onPointerCancel = () => {
      cancelMove();
      if (drag) {
        announce(root, labels.cancelled ?? "");
      }
      endDrag();
    };

    window.addEventListener("pointermove", onPointerMove, { passive: false });
    window.addEventListener("pointerup", onPointerUp);
    window.addEventListener("pointercancel", onPointerCancel);
    cleanupWindow = () => {
      cancelMove();
      window.removeEventListener("pointermove", onPointerMove);
      window.removeEventListener("pointerup", onPointerUp);
      window.removeEventListener("pointercancel", onPointerCancel);
    };
  };

  const onKeyDown = (event) => {
    if (!editable()) {
      return;
    }

    const target = event.target;
    if (typeof target?.closest !== "function") {
      return;
    }

    const bar = target.closest(BAR_SELECTOR);
    if (!bar || !root.contains(bar) || bar.dataset.editable !== "true") {
      return;
    }

    if (event.key === "Escape") {
      announce(root, labels.cancelled ?? "");
      return;
    }

    const direction = event.key === "ArrowLeft" ? -1 : event.key === "ArrowRight" ? 1 : 0;
    if (direction === 0) {
      return;
    }

    const start = parseDay(bar.dataset.start);
    const end = parseDay(bar.dataset.end);
    if (!start || !end) {
      return;
    }

    const id = bar.dataset.taskId ?? "";
    if (event.altKey && event.shiftKey) {
      event.preventDefault();
      let nextStart = addDays(start, direction);
      if (nextStart >= end) {
        nextStart = addDays(end, -1);
      }
      notify(dotnet, "OnResizeAsync", [id, formatDay(nextStart), formatDay(end), "start"]);
      announce(root, format(labels.resized, id));
      return;
    }

    if (event.shiftKey) {
      event.preventDefault();
      let nextEnd = addDays(end, direction);
      if (nextEnd <= start) {
        nextEnd = addDays(start, 1);
      }
      notify(dotnet, "OnResizeAsync", [id, formatDay(start), formatDay(nextEnd), "end"]);
      announce(root, format(labels.resized, id));
      return;
    }

    if (event.altKey) {
      event.preventDefault();
      const nextStart = addDays(start, direction);
      const nextEnd = addDays(end, direction);
      notify(dotnet, "OnMoveAsync", [id, formatDay(nextStart), formatDay(nextEnd)]);
      announce(root, format(labels.moved, id));
    }
  };

  const onClickCapture = (event) => {
    if (lastDragEnd > 0 && Date.now() - lastDragEnd < 250) {
      event.stopPropagation();
      event.preventDefault();
    }
  };

  root.addEventListener("pointerdown", onPointerDown);
  root.addEventListener("keydown", onKeyDown);
  root.addEventListener("click", onClickCapture, true);

  bindings.set(root, { onPointerDown, onKeyDown, onClickCapture, endDrag });
}

/**
 * Removes the listeners of a chart and any in-flight ghost. Safe to call for an element that was
 * never bound.
 *
 * @param {Element} root the `data-slot="gantt"` element.
 */
export function unbindGantt(root) {
  const binding = root ? bindings.get(root) : null;
  if (!binding) {
    return;
  }

  root.removeEventListener("pointerdown", binding.onPointerDown);
  root.removeEventListener("keydown", binding.onKeyDown);
  root.removeEventListener("click", binding.onClickCapture, true);
  binding.endDrag?.();
  root.querySelectorAll(`${BAR_SELECTOR}[data-dragging="true"]`).forEach((bar) => {
    bar.style.opacity = "";
    bar.style.userSelect = "";
    bar.style.boxShadow = "";
    delete bar.dataset.dragging;
  });
  root.querySelectorAll('[data-gantt-ghost="true"]').forEach((ghost) => ghost.remove());

  bindings.delete(root);
}

/** The root selector, exported so tests and hosts do not duplicate the string. */
export const GANTT_ROOT_SELECTOR = ROOT_SELECTOR;
