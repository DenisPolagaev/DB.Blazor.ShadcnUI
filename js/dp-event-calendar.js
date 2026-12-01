// DB.Blazor.ShadcnUI — pointer and keyboard gestures for the EventCalendar family.
//
// The component model cannot express a drag: the appointment must follow the pointer while the
// calendar highlights the drop target, and the move must be computed from the time-grid geometry.
// This module owns that DOM work and reports only the final result through
// `DotNet.invokeMethodAsync("OnMoveAsync", id, start, end, allDay, view)` or
// `...("OnResizeAsync", id, start, end, edge, view)`. There is no .NET round-trip per frame.
//
// Keyboard movement follows the same contract: Alt+arrows move by a day or by the time step,
// Shift+arrows resize the start/end edge, and Escape cancels nothing because a key gesture is
// immediate. Every step is announced through the live region the component renders. The file is an
// ES module: no global namespace and no dependency.

const bindings = new WeakMap();

const ROOT_SELECTOR = '[data-slot="event-calendar"]';
const APPOINTMENT_SELECTOR = '[data-slot="event-calendar-appointment"]';
const RESIZE_SELECTOR = '[data-slot="event-calendar-resize"]';
const DAY_SELECTOR = '[data-slot="event-calendar-day"]';
const COLUMN_SELECTOR = '[data-slot="event-calendar-day-column"]';
const ALL_DAY_SELECTOR = '[data-slot="event-calendar-allday"]';
const ANNOUNCER_SELECTOR = '[data-slot="event-calendar-announcer"]';
const SCROLL_SELECTOR = '[data-slot="event-calendar-scroll"]';

const DAY_MS = 86_400_000;

function parseInstant(value) {
  if (!value) {
    return null;
  }

  const instant = new Date(value);
  return Number.isNaN(instant.getTime()) ? null : instant;
}

function pad(value, length = 2) {
  return String(value).padStart(length, "0");
}

/** Serializes a Date as a local ISO-8601 instant with its own offset (not UTC). */
function formatInstant(instant) {
  const offset = -instant.getTimezoneOffset();
  const sign = offset >= 0 ? "+" : "-";
  const absolute = Math.abs(offset);
  return (
    `${instant.getFullYear()}-${pad(instant.getMonth() + 1)}-${pad(instant.getDate())}` +
    `T${pad(instant.getHours())}:${pad(instant.getMinutes())}:${pad(instant.getSeconds())}` +
    `${sign}${pad(Math.floor(absolute / 60))}:${pad(absolute % 60)}`
  );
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

function startOfDay(instant) {
  return new Date(instant.getFullYear(), instant.getMonth(), instant.getDate());
}

function addDays(instant, days) {
  const copy = new Date(instant);
  copy.setDate(copy.getDate() + days);
  return copy;
}

function addMinutes(instant, minutes) {
  return new Date(instant.getTime() + minutes * 60_000);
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

function autoScroll(event) {
  if (typeof window === "undefined") {
    return;
  }

  const edge = 48;
  const speed = 18;
  if (event.clientY < edge) {
    window.scrollBy?.(0, -speed);
  } else if (event.clientY > window.innerHeight - edge) {
    window.scrollBy?.(0, speed);
  }

  if (event.clientX < edge) {
    window.scrollBy?.(-speed, 0);
  } else if (event.clientX > window.innerWidth - edge) {
    window.scrollBy?.(speed, 0);
  }
}

function appointmentInfo(appointment) {
  const start = parseInstant(appointment.dataset.start);
  const end = parseInstant(appointment.dataset.end);
  if (!start || !end) {
    return null;
  }

  return {
    id: appointment.dataset.id ?? "",
    start,
    end,
    allDay: appointment.dataset.allDay === "true",
    editable: appointment.dataset.editable === "true",
    resizable: appointment.dataset.resizable === "true",
  };
}

function createGhost(appointment) {
  const rect = appointment.getBoundingClientRect();
  const ghost = appointment.cloneNode(true);
  ghost.removeAttribute("data-slot");
  ghost.setAttribute("aria-hidden", "true");
  ghost.style.position = "fixed";
  ghost.style.left = `${rect.left}px`;
  ghost.style.top = `${rect.top}px`;
  ghost.style.width = `${rect.width}px`;
  ghost.style.height = `${rect.height}px`;
  ghost.style.margin = "0";
  ghost.style.zIndex = "60";
  ghost.style.pointerEvents = "none";
  ghost.style.opacity = "0.9";
  ghost.style.touchAction = "none";
  document.body.appendChild(ghost);
  return { ghost, rect };
}

function clearHighlight(drag) {
  if (!drag?.highlighted) {
    return;
  }

  drag.highlighted.style.outline = drag.highlightedOutline ?? "";
  drag.highlighted.style.outlineOffset = drag.highlightedOffset ?? "";
  drag.highlighted = null;
}

function highlight(drag, element) {
  if (!element || drag.highlighted === element) {
    return;
  }

  clearHighlight(drag);
  drag.highlighted = element;
  drag.highlightedOutline = element.style.outline;
  drag.highlightedOffset = element.style.outlineOffset;
  element.style.outline = "2px solid var(--ring, currentColor)";
  element.style.outlineOffset = "-2px";
}

function dropTargetAt(root, event, view) {
  const element = document.elementFromPoint?.(event.clientX, event.clientY);
  if (!element || typeof element.closest !== "function") {
    return null;
  }

  if (view === "month") {
    const day = element.closest(DAY_SELECTOR);
    return day && root.contains(day) ? { kind: "day", element: day } : null;
  }

  const column = element.closest(COLUMN_SELECTOR);
  if (column && root.contains(column)) {
    return { kind: "column", element: column };
  }

  const lane = element.closest(ALL_DAY_SELECTOR);
  return lane && root.contains(lane) ? { kind: "allday", element: lane } : null;
}

function minuteOfDay(column, clientY, step) {
  const rect = column.getBoundingClientRect();
  if (rect.height <= 0) {
    return 0;
  }

  const ratio = Math.min(0.9999, Math.max(0, (clientY - rect.top) / rect.height));
  const minutes = Math.round((ratio * 1440) / step) * step;
  return Math.min(1440 - step, Math.max(0, minutes));
}

function instantAt(day, minutes) {
  return new Date(
    day.getFullYear(),
    day.getMonth(),
    day.getDate(),
    Math.floor(minutes / 60),
    minutes % 60,
    0,
    0,
  );
}

function resolveMove(drag, target, event, options) {
  const step = Number.isFinite(options.stepMinutes) ? options.stepMinutes : 15;
  if (!target) {
    return { start: drag.info.start, end: drag.info.end, allDay: drag.info.allDay };
  }

  if (drag.mode === "resize") {
    return resolveResize(drag, target, event, step);
  }

  if (target.kind === "day") {
    const day = parseDay(target.element.dataset.date);
    if (!day) {
      return { start: drag.info.start, end: drag.info.end, allDay: drag.info.allDay };
    }

    const delta = daysBetween(drag.info.start, day);
    const start = addDays(drag.info.start, delta);
    const end = addDays(drag.info.end, delta);
    return { start, end, allDay: drag.info.allDay };
  }

  if (drag.info.allDay) {
    const day = parseDay(target.element.dataset.date);
    if (!day) {
      return { start: drag.info.start, end: drag.info.end, allDay: true };
    }

    const delta = daysBetween(drag.info.start, day);
    return {
      start: addDays(drag.info.start, delta),
      end: addDays(drag.info.end, delta),
      allDay: true,
    };
  }

  if (target.kind === "column") {
    const day = parseDay(target.element.dataset.date);
    if (!day) {
      return { start: drag.info.start, end: drag.info.end, allDay: false };
    }

    const minutes = minuteOfDay(target.element, event.clientY, step);
    const duration = drag.info.end.getTime() - drag.info.start.getTime();
    const start = instantAt(day, minutes);
    return { start, end: new Date(start.getTime() + duration), allDay: false };
  }

  return { start: drag.info.start, end: drag.info.end, allDay: drag.info.allDay };
}

function resolveResize(drag, target, event, step) {
  const at = (() => {
    if (target.kind === "column") {
      const day = parseDay(target.element.dataset.date);
      return day ? instantAt(day, minuteOfDay(target.element, event.clientY, step)) : null;
    }

    if (target.kind === "allday" || target.kind === "day") {
      return parseDay(target.element.dataset.date);
    }

    return null;
  })();

  if (!at) {
    return { start: drag.info.start, end: drag.info.end, allDay: drag.info.allDay };
  }

  if (drag.info.allDay) {
    const day = startOfDay(at);
    if (drag.edge === "start") {
      const start = startOfDay(day);
      const end = drag.info.end;
      return {
        start: start >= end ? addDays(end, -1) : start,
        end,
        allDay: true,
      };
    }

    const end = addDays(day, 1);
    return {
      start: drag.info.start,
      end: end <= drag.info.start ? addDays(drag.info.start, 1) : end,
      allDay: true,
    };
  }

  if (drag.edge === "start") {
    const start = at;
    const end = drag.info.end;
    return {
      start: start >= end ? addMinutes(end, -step) : start,
      end,
      allDay: false,
    };
  }

  const end = at;
  const start = drag.info.start;
  return {
    start,
    end: end <= start ? addMinutes(start, step) : end,
    allDay: false,
  };
}

/**
 * Binds one calendar. Calling it twice re-binds from scratch and keeps the scroll position that
 * was already applied to the time grid.
 *
 * @param {Element} root the `data-slot="event-calendar"` element.
 * @param {object} dotnet the `DotNetObjectReference` of the `EventCalendar` component.
 * @param {object} options `{ view, editable, resizable, showAllDay, stepMinutes, scrollHour, labels }`.
 */
export function bindEventCalendar(root, dotnet, options = {}) {
  if (!root || typeof root.addEventListener !== "function") {
    return;
  }

  unbindEventCalendar(root);

  const labels = options.labels ?? {};
  const step = Number.isFinite(options.stepMinutes) ? Math.max(1, options.stepMinutes) : 15;
  const viewOf = () => root.dataset.view ?? options.view ?? "month";
  const disabled = () => root.getAttribute("aria-disabled") === "true";

  let drag = null;
  let cleanupWindow = null;

  const endDrag = () => {
    if (cleanupWindow) {
      cleanupWindow();
      cleanupWindow = null;
    }

    if (!drag) {
      return;
    }

    drag.ghost?.remove();
    if (drag.appointment) {
      drag.appointment.style.opacity = drag.originalOpacity ?? "";
      drag.appointment.style.userSelect = drag.originalUserSelect ?? "";
      delete drag.appointment.dataset.dragging;
    }

    clearHighlight(drag);
    if (typeof document !== "undefined") {
      document.body.style.userSelect = drag.originalBodyUserSelect ?? "";
    }

    drag = null;
  };

  const onPointerDown = (event) => {
    if (disabled() || (event.button !== undefined && event.button !== 0)) {
      return;
    }

    const target = event.target;
    if (typeof target?.closest !== "function") {
      return;
    }

    const appointment = target.closest(APPOINTMENT_SELECTOR);
    if (!appointment || !root.contains(appointment)) {
      return;
    }

    const info = appointmentInfo(appointment);
    if (!info || !info.editable) {
      return;
    }

    const resizeHandle = target.closest(RESIZE_SELECTOR);
    if (resizeHandle && (!info.resizable || !root.contains(resizeHandle))) {
      return;
    }

    const { ghost, rect } = createGhost(appointment);
    const mode = resizeHandle ? "resize" : "move";
    const edge = resizeHandle?.dataset.edge === "start" ? "start" : "end";

    drag = {
      appointment,
      info,
      mode,
      edge,
      ghost,
      startX: event.clientX,
      startY: event.clientY,
      left: rect.left,
      top: rect.top,
      originalOpacity: appointment.style.opacity,
      originalUserSelect: appointment.style.userSelect,
      originalBodyUserSelect: document.body.style.userSelect,
      highlighted: null,
    };

    appointment.style.opacity = "0.4";
    appointment.style.userSelect = "none";
    appointment.dataset.dragging = "true";
    document.body.style.userSelect = "none";
    announce(
      root,
      format(
        mode === "resize" ? labels.resizing ?? labels.moved : labels.moving ?? labels.moved,
        info.id,
      ),
    );

    const onPointerMove = (moveEvent) => {
      if (!drag) {
        return;
      }

      const deltaX = moveEvent.clientX - drag.startX;
      const deltaY = moveEvent.clientY - drag.startY;
      drag.ghost.style.left = `${drag.left + deltaX}px`;
      drag.ghost.style.top = `${drag.top + deltaY}px`;
      autoScroll(moveEvent);

      const targetInfo = dropTargetAt(root, moveEvent, viewOf());
      if (targetInfo) {
        highlight(drag, targetInfo.element);
      } else {
        clearHighlight(drag);
      }

      moveEvent.preventDefault?.();
    };

    const onPointerUp = (upEvent) => {
      if (!drag) {
        return;
      }

      const targetInfo = dropTargetAt(root, upEvent, viewOf());
      const result = drag.mode === "resize"
        ? resolveResize(drag, targetInfo, upEvent, step)
        : resolveMove(drag, targetInfo, upEvent, { stepMinutes: step });

      const current = drag;
      const unchanged =
        result.start.getTime() === current.info.start.getTime()
        && result.end.getTime() === current.info.end.getTime()
        && result.allDay === current.info.allDay;
      if (unchanged) {
        endDrag();
        upEvent.preventDefault?.();
        return;
      }

      if (current.mode === "resize") {
        notify(dotnet, "OnResizeAsync", [
          current.info.id,
          formatInstant(result.start),
          formatInstant(result.end),
          current.edge,
          viewOf(),
        ]);
      } else {
        notify(dotnet, "OnMoveAsync", [
          current.info.id,
          formatInstant(result.start),
          formatInstant(result.end),
          result.allDay,
          viewOf(),
        ]);
      }

      announce(root, format(labels.moved, current.info.id));
      endDrag();
    };

    const onPointerCancel = () => {
      if (drag) {
        announce(root, labels.cancelled ?? "");
      }

      endDrag();
    };

    window.addEventListener("pointermove", onPointerMove, { passive: false });
    window.addEventListener("pointerup", onPointerUp);
    window.addEventListener("pointercancel", onPointerCancel);
    cleanupWindow = () => {
      window.removeEventListener("pointermove", onPointerMove);
      window.removeEventListener("pointerup", onPointerUp);
      window.removeEventListener("pointercancel", onPointerCancel);
    };
  };

  const onKeyDown = (event) => {
    if (disabled()) {
      return;
    }

    const target = event.target;
    if (typeof target?.closest !== "function") {
      return;
    }

    const appointment = target.closest(APPOINTMENT_SELECTOR);
    if (!appointment || !root.contains(appointment)) {
      return;
    }

    const info = appointmentInfo(appointment);
    if (!info || !info.editable) {
      return;
    }

    if (event.key === "Escape") {
      announce(root, labels.cancelled ?? "");
      return;
    }

    const alt = event.altKey;
    const shift = event.shiftKey;
    if (!alt && !shift) {
      return;
    }

    const key = event.key;
    if (alt && !shift && (key === "ArrowLeft" || key === "ArrowRight")) {
      event.preventDefault();
      const delta = key === "ArrowLeft" ? -1 : 1;
      const start = addDays(info.start, delta);
      const end = addDays(info.end, delta);
      notify(dotnet, "OnMoveAsync", [info.id, formatInstant(start), formatInstant(end), info.allDay, viewOf()]);
      announce(root, format(labels.moved, info.id));
      return;
    }

    if (alt && !shift && (key === "ArrowUp" || key === "ArrowDown")) {
      event.preventDefault();
      const delta = key === "ArrowUp" ? -step : step;
      const start = addMinutes(info.start, delta);
      const end = addMinutes(info.end, delta);
      notify(dotnet, "OnMoveAsync", [info.id, formatInstant(start), formatInstant(end), info.allDay, viewOf()]);
      announce(root, format(labels.moved, info.id));
      return;
    }

    if (shift && (key === "ArrowUp" || key === "ArrowDown")) {
      event.preventDefault();
      const delta = key === "ArrowUp" ? -step : step;
      const end = addMinutes(info.end, delta);
      const safeEnd = end <= info.start ? addMinutes(info.start, step) : end;
      notify(dotnet, "OnResizeAsync", [
        info.id,
        formatInstant(info.start),
        formatInstant(safeEnd),
        "end",
        viewOf(),
      ]);
      announce(root, format(labels.resized, info.id));
      return;
    }

    if (shift && (key === "ArrowLeft" || key === "ArrowRight")) {
      event.preventDefault();
      const delta = key === "ArrowLeft" ? -step : step;
      const start = addMinutes(info.start, delta);
      const safeStart = start >= info.end ? addMinutes(info.end, -step) : start;
      notify(dotnet, "OnResizeAsync", [
        info.id,
        formatInstant(safeStart),
        formatInstant(info.end),
        "start",
        viewOf(),
      ]);
      announce(root, format(labels.resized, info.id));
    }
  };

  root.addEventListener("pointerdown", onPointerDown);
  root.addEventListener("keydown", onKeyDown);

  bindings.set(root, { onPointerDown, onKeyDown, endDrag });

  // Scroll the time grid to the current hour once per element, not on every re-bind.
  if (!root.dataset.scrollApplied) {
    const scroll = root.querySelector(SCROLL_SELECTOR);
    const hour = Number.isFinite(options.scrollHour) ? options.scrollHour : 8;
    if (scroll && scroll.scrollHeight > 0) {
      root.dataset.scrollApplied = "1";
      const apply = () => {
        scroll.scrollTop = (hour / 24) * scroll.scrollHeight;
      };

      if (typeof requestAnimationFrame === "function") {
        requestAnimationFrame(apply);
      } else {
        apply();
      }
    }
  }
}

/**
 * Removes the listeners of a calendar and any in-flight ghost/highlight. Safe to call for an element
 * that was never bound.
 *
 * @param {Element} root the `data-slot="event-calendar"` element.
 */
export function unbindEventCalendar(root) {
  const binding = root ? bindings.get(root) : null;
  if (!binding) {
    return;
  }

  root.removeEventListener("pointerdown", binding.onPointerDown);
  root.removeEventListener("keydown", binding.onKeyDown);
  binding.endDrag?.();
  root.querySelectorAll(`${APPOINTMENT_SELECTOR}[data-dragging="true"]`).forEach((appointment) => {
    appointment.style.opacity = "";
    appointment.style.userSelect = "";
    delete appointment.dataset.dragging;
  });
  root.querySelectorAll(`${DAY_SELECTOR}[style]`).forEach((day) => {
    if (day.style.outline.includes("2px solid")) {
      day.style.outline = "";
      day.style.outlineOffset = "";
    }
  });

  bindings.delete(root);
}

/** The root selector, exported so tests and hosts do not duplicate the string. */
export const EVENT_CALENDAR_ROOT_SELECTOR = ROOT_SELECTOR;
