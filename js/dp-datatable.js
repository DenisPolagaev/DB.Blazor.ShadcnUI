// DB.Blazor.ShadcnUI — column resizing for DataTable.
//
// The table renders a separator inside every resizable header:
//   <span data-slot="data-table-resize-handle" role="separator" aria-orientation="vertical"
//         data-column-id="email" data-min-width="48">…
// A native pointer drag has no Blazor equivalent, so it lives here: the width is written to the
// `<col>`/cells directly (no .NET round trip per frame) and only the final width is reported once
// through `DotNet.invokeMethodAsync("OnColumnResize", columnId, width)`.
//
// Delegated from the table root: a rerender replaces the handles, and the root listeners keep
// working without a rebind. Pointer capture on the handle keeps the drag alive outside the table;
// RTL is taken from the root's computed direction for both the pointer and the arrow keys.

const bindings = new WeakMap();

const HANDLE_SELECTOR = '[data-slot="data-table-resize-handle"]';
const MIN_WIDTH = 48;
const KEYBOARD_STEP = 10;
const KEYBOARD_STEP_LARGE = 50;

function toNumber(value) {
  const parsed = Number.parseFloat(value);
  return Number.isFinite(parsed) ? parsed : null;
}

function clamp(value, min, max) {
  return Math.min(max, Math.max(min, value));
}

function round(value) {
  return Math.round(value * 1000) / 1000;
}

function isRtl(element) {
  if (typeof window === "undefined" || typeof window.getComputedStyle !== "function") {
    return false;
  }

  return window.getComputedStyle(element).direction === "rtl";
}

function byAttribute(root, selector, attribute, value) {
  if (!root || typeof root.querySelectorAll !== "function") {
    return null;
  }

  const nodes = root.querySelectorAll(selector);
  for (let index = 0; index < nodes.length; index += 1) {
    if (nodes[index].getAttribute(attribute) === value) {
      return nodes[index];
    }
  }

  return null;
}

function currentWidth(root, handle, columnId) {
  const col = byAttribute(root, "col[data-col-id]", "data-col-id", columnId);
  const fromColumn = col ? toNumber(col.style?.width) : null;
  if (fromColumn !== null) {
    return fromColumn;
  }

  const cell = handle.closest("th, td");
  const rect = cell && typeof cell.getBoundingClientRect === "function"
    ? cell.getBoundingClientRect()
    : null;
  if (rect && rect.width > 0) {
    return rect.width;
  }

  return toNumber(handle.dataset.columnWidth) ?? 0;
}

function boundsOf(handle) {
  const min = Math.max(0, toNumber(handle.dataset.minWidth) ?? MIN_WIDTH);
  const parsedMax = toNumber(handle.dataset.maxWidth);
  return { min, max: parsedMax !== null ? Math.max(min, parsedMax) : Number.POSITIVE_INFINITY };
}

/**
 * Writes a width to the column's `<col>` and to its header/body cells. The CSS variable is what a
 * consumer can read from the cells; the inline `width` makes the drag visible while it happens.
 */
function applyWidth(root, columnId, width) {
  const pixels = `${round(width)}px`;

  const col = byAttribute(root, "col[data-col-id]", "data-col-id", columnId);
  if (col) {
    col.style.setProperty("--data-table-column-width", pixels);
    col.style.width = pixels;
  }

  const cells = root.querySelectorAll("th[data-column-id], td[data-column-id]");
  for (let index = 0; index < cells.length; index += 1) {
    const cell = cells[index];
    if (cell.getAttribute("data-column-id") !== columnId) {
      continue;
    }

    cell.style.setProperty("--data-table-column-width", pixels);
    cell.style.width = pixels;
  }
}

function notify(dotnet, columnId, width) {
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function") {
    return;
  }

  try {
    const result = dotnet.invokeMethodAsync("OnColumnResize", columnId, round(width));
    // The circuit may be gone by the time the drag ends; that is not worth surfacing.
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

/**
 * Binds the resize handles under one table root. Calling it twice rebinds from scratch.
 *
 * @param {Element} root the `[data-slot="data-table"]` wrapper.
 * @param {object} dotnet the `DotNetObjectReference` of the `DataTable`.
 */
export function bindColumnResize(root, dotnet) {
  if (!root || typeof root.addEventListener !== "function") {
    return;
  }

  unbindColumnResize(root);

  let drag = null;

  const onPointerDown = (event) => {
    if (event.button !== undefined && event.button !== 0) {
      return;
    }

    const target = event.target;
    const handle = typeof target?.closest === "function" ? target.closest(HANDLE_SELECTOR) : null;
    if (!handle || !root.contains(handle)) {
      return;
    }

    const columnId = handle.getAttribute("data-column-id");
    if (!columnId) {
      return;
    }

    const width = currentWidth(root, handle, columnId);
    if (!(width > 0)) {
      // A hidden or zero-width column has nothing to drag.
      return;
    }

    event.preventDefault();
    const bounds = boundsOf(handle);
    drag = {
      handle,
      columnId,
      startX: event.clientX,
      startWidth: width,
      min: bounds.min,
      max: bounds.max,
      width,
    };

    handle.setPointerCapture?.(event.pointerId);
    handle.dataset.resizing = "true";
    root.dataset.columnResizing = "true";
  };

  const onPointerMove = (event) => {
    if (!drag) {
      return;
    }

    let delta = event.clientX - drag.startX;
    if (isRtl(root)) {
      // Moving the pointer towards the inline start grows an RTL column.
      delta = -delta;
    }

    const width = clamp(drag.startWidth + delta, drag.min, drag.max);
    drag.width = width;
    applyWidth(root, drag.columnId, width);
    event.preventDefault();
  };

  const finishDrag = (event) => {
    if (!drag) {
      return;
    }

    const { handle, columnId, width } = drag;
    drag = null;

    if (handle.hasPointerCapture?.(event.pointerId)) {
      handle.releasePointerCapture?.(event.pointerId);
    }

    delete handle.dataset.resizing;
    delete root.dataset.columnResizing;

    if (typeof width === "number" && Number.isFinite(width)) {
      applyWidth(root, columnId, width);
      notify(dotnet, columnId, width);
    }
  };

  const onKeyDown = (event) => {
    const target = event.target;
    const handle = typeof target?.closest === "function" ? target.closest(HANDLE_SELECTOR) : null;
    if (!handle || handle !== target || !root.contains(handle)) {
      return;
    }

    let direction = 0;
    if (event.key === "ArrowLeft") {
      direction = -1;
    } else if (event.key === "ArrowRight") {
      direction = 1;
    } else {
      return;
    }

    const columnId = handle.getAttribute("data-column-id");
    if (!columnId) {
      return;
    }

    event.preventDefault();
    if (isRtl(root)) {
      direction = -direction;
    }

    const step = event.shiftKey ? KEYBOARD_STEP_LARGE : KEYBOARD_STEP;
    const bounds = boundsOf(handle);
    const width = clamp(currentWidth(root, handle, columnId) + direction * step, bounds.min, bounds.max);
    applyWidth(root, columnId, width);
    notify(dotnet, columnId, width);
  };

  root.addEventListener("pointerdown", onPointerDown);
  root.addEventListener("pointermove", onPointerMove);
  root.addEventListener("pointerup", finishDrag);
  root.addEventListener("pointercancel", finishDrag);
  root.addEventListener("keydown", onKeyDown);

  bindings.set(root, { onPointerDown, onPointerMove, finishDrag, onKeyDown });
}

/**
 * Removes the delegated listeners of a table root. Safe to call for a root that was never bound.
 *
 * @param {Element} root the `[data-slot="data-table"]` wrapper.
 */
export function unbindColumnResize(root) {
  const binding = root ? bindings.get(root) : null;
  if (!binding) {
    return;
  }

  root.removeEventListener("pointerdown", binding.onPointerDown);
  root.removeEventListener("pointermove", binding.onPointerMove);
  root.removeEventListener("pointerup", binding.finishDrag);
  root.removeEventListener("pointercancel", binding.finishDrag);
  root.removeEventListener("keydown", binding.onKeyDown);
  delete root.dataset.columnResizing;

  bindings.delete(root);
}


/**
 * Scrolls a DataTable row into view, optionally moving keyboard focus into it.
 * The row is addressed by the data-row-id it renders from the table's RowId selector.
 */
export function scrollTableRow(root, rowId, focus = false) {
  const row = findRow(root, rowId);
  if (!row) {
    return false;
  }
  row.scrollIntoView({ block: "nearest", inline: "nearest" });
  if (focus) {
    if (!row.hasAttribute("tabindex")) {
      row.setAttribute("tabindex", "-1");
    }
    row.focus?.({ preventScroll: true });
  }
  return true;
}

/** Focuses a body cell of a DataTable row (adds a temporary tabindex when the cell has none). */
export function focusTableCell(root, rowId, columnId) {
  const row = findRow(root, rowId);
  if (!row) {
    return false;
  }
  const cell = byAttribute(row, "td[data-column-id]", "data-column-id", columnId);
  if (!cell) {
    return false;
  }
  cell.scrollIntoView({ block: "nearest", inline: "nearest" });
  if (!cell.hasAttribute("tabindex")) {
    cell.setAttribute("tabindex", "-1");
  }
  cell.focus?.({ preventScroll: true });
  return true;
}

function findRow(root, rowId) {
  if (!root || rowId === null || rowId === undefined) {
    return null;
  }
  const rows = root.querySelectorAll("tr[data-row-id]");
  for (let index = 0; index < rows.length; index += 1) {
    if (rows[index].getAttribute("data-row-id") === String(rowId)) {
      return rows[index];
    }
  }
  const cards = root.querySelectorAll('[data-slot="data-table-card"][data-row-id]');
  for (let index = 0; index < cards.length; index += 1) {
    if (cards[index].getAttribute("data-row-id") === String(rowId)) {
      return cards[index];
    }
  }
  return null;
}
