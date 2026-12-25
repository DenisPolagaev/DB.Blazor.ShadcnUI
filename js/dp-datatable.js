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

  syncPinnedOffsets(root);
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
 * Measures the natural width of one column: the widest content of its header/body cells plus
 * their horizontal padding and borders. Returns 0 when the column has no rendered cells.
 */
export function measureColumnWidth(root, columnId) {
  if (!root || !columnId || typeof root.querySelectorAll !== "function") {
    return 0;
  }

  const cells = [];
  for (const cell of root.querySelectorAll("th[data-column-id], td[data-column-id]")) {
    if (cell.getAttribute("data-column-id") === columnId) {
      cells.push(cell);
    }
  }

  if (cells.length === 0) {
    return 0;
  }

  // Measure clones in an off-screen auto-layout table: the cell's own rendered width cannot
  // constrain the clone, so repeated autosize reads the natural content width instead of
  // compounding the width it just applied.
  if (typeof document === "undefined" || typeof document.createElement !== "function" ||
      !document.body || typeof document.body.appendChild !== "function") {
    return 0;
  }

  const measurer = document.createElement("table");
  measurer.setAttribute("aria-hidden", "true");
  measurer.style.cssText =
    "position:fixed;left:-10000px;top:-10000px;visibility:hidden;pointer-events:none;" +
    "width:auto;max-width:none;table-layout:auto;";
  const body = document.createElement("tbody");
  measurer.appendChild(body);
  document.body.appendChild(measurer);

  let max = 0;
  try {
    for (const source of cells) {
      const clone = source.cloneNode(true);
      clone.removeAttribute("id");
      clone.removeAttribute("data-pinned");
      clone.style.width = "auto";
      clone.style.minWidth = "0";
      clone.style.maxWidth = "none";
      clone.style.whiteSpace = "nowrap";
      for (const handle of clone.querySelectorAll('[data-slot="data-table-resize-handle"]')) {
        handle.remove();
      }

      const row = document.createElement("tr");
      row.appendChild(clone);
      body.appendChild(row);
      const width = clone.getBoundingClientRect?.().width ?? 0;
      max = Math.max(max, Number.isFinite(width) ? width : 0);
      body.removeChild(row);
    }
  } finally {
    measurer.remove();
  }

  return Math.ceil(max);
}

/**
 * Applies cumulative sticky offsets to start/end pinned cells. The first pinned cell sticks at 0,
 * each following pinned cell sticks after the measured widths of the pinned cells before it; body
 * and footer cells reuse the offsets derived from the header row so every row lines up.
 */
export function syncPinnedOffsets(root) {
  if (!root || typeof root.querySelectorAll !== "function") {
    return;
  }

  const headerRow = root.querySelector('[data-slot="table-header"] tr');
  const sampleRow = headerRow ?? root.querySelector('[data-slot="table-body"] tr');
  if (!sampleRow) {
    return;
  }

  const start = new Map();
  const end = new Map();
  const sampleCells = Array.from(sampleRow.querySelectorAll("th[data-pinned], td[data-pinned]"));
  let startOffset = 0;
  for (const cell of sampleCells) {
    if (cell.getAttribute("data-pinned") !== "start") {
      continue;
    }

    const id = cell.getAttribute("data-column-id");
    const width = cell.getBoundingClientRect?.().width ?? 0;
    if (id) {
      start.set(id, startOffset);
    }

    startOffset += Number.isFinite(width) && width > 0 ? width : 0;
  }

  let endOffset = 0;
  for (let index = sampleCells.length - 1; index >= 0; index -= 1) {
    const cell = sampleCells[index];
    if (cell.getAttribute("data-pinned") !== "end") {
      continue;
    }

    const id = cell.getAttribute("data-column-id");
    const width = cell.getBoundingClientRect?.().width ?? 0;
    if (id) {
      end.set(id, endOffset);
    }

    endOffset += Number.isFinite(width) && width > 0 ? width : 0;
  }

  const cells = root.querySelectorAll("th[data-column-id], td[data-column-id]");
  for (const cell of cells) {
    const id = cell.getAttribute("data-column-id");
    if (start.has(id)) {
      cell.style.insetInlineStart = `${Math.round(start.get(id))}px`;
      cell.style.removeProperty("inset-inline-end");
    } else if (end.has(id)) {
      cell.style.insetInlineEnd = `${Math.round(end.get(id))}px`;
      cell.style.removeProperty("inset-inline-start");
    } else {
      cell.style.removeProperty("inset-inline-start");
      cell.style.removeProperty("inset-inline-end");
    }
  }
}

const announceTimers = new WeakMap();

/**
 * Debounces the screen-reader announcement: replaces any pending timer for this table and, after
 * `delay` milliseconds, writes `text` into the table's polite live region without a .NET round trip.
 */
export function announce(root, text, delay = 500) {
  if (!root || typeof root.querySelector !== "function") {
    return;
  }

  const previous = announceTimers.get(root);
  if (previous) {
    clearTimeout(previous);
  }

  const wait = Number.isFinite(delay) && delay >= 0 ? delay : 0;
  const timer = setTimeout(() => {
    announceTimers.delete(root);
    const region = root.querySelector('[data-slot="data-table-live-region"]');
    if (region) {
      region.textContent = typeof text === "string" ? text : "";
    }
  }, wait);
  announceTimers.set(root, timer);
}

const shortcutBindings = new WeakMap();
let shortcutActiveRoot = null;

function shortcutNotify(dotnet, action) {
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function") {
    return;
  }

  try {
    const result = dotnet.invokeMethodAsync("OnShortcutAsync", action);
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break keyboard navigation */
  }
}

function isEditableTarget(target) {
  if (!target) {
    return false;
  }

  const tag = target.tagName;
  return target.isContentEditable === true || tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT";
}

/**
 * Binds the table's global keyboard shortcuts: Ctrl/Cmd+K and Ctrl/Cmd+Shift+F toggle the filter
 * palette when enabled, Escape clears the row selection while focus is inside the table, and
 * Delete/Backspace removes a focused filter chip.
 */
export function bindShortcuts(root, dotnet, options = {}) {
  unbindShortcuts(root);
  if (!root || typeof document === "undefined" || typeof document.addEventListener !== "function") {
    return;
  }

  const commandFilter = options.commandFilter === true;
  const undoRedo = options.undoRedo === true;

  const onPointerDown = () => {
    shortcutActiveRoot = root;
  };

  const onKeyDown = (event) => {
    const key = typeof event.key === "string" ? event.key.toLowerCase() : "";
    const modifier = event.ctrlKey || event.metaKey;
    if (commandFilter && modifier && !event.altKey &&
        ((key === "k" && !event.shiftKey) || (key === "f" && event.shiftKey))) {
      event.preventDefault();
      shortcutNotify(dotnet, "command-filter");
      return;
    }

    if (undoRedo && modifier && !event.altKey && !isEditableTarget(event.target)) {
      const active = typeof document.activeElement === "object" ? document.activeElement : null;
      const inside =
        shortcutActiveRoot === root ||
        (event.target && root.contains(event.target)) ||
        (active && root.contains(active));
      if (inside && key === "z" && !event.shiftKey) {
        event.preventDefault();
        shortcutNotify(dotnet, "undo");
        return;
      }
      if (inside && ((key === "z" && event.shiftKey) || key === "y")) {
        event.preventDefault();
        shortcutNotify(dotnet, "redo");
        return;
      }
    }

    const target = event.target;
    if (!target || !root.contains(target)) {
      return;
    }

    if (event.key === "Escape") {
      const active = typeof document.activeElement === "object" ? document.activeElement : null;
      if (isEditableTarget(active)) {
        return;
      }

      if (active && typeof active.closest === "function" &&
          active.closest('[data-slot="dropdown-menu-content"],[data-slot="popover-content"],[data-slot="dialog-content"],[data-slot="sheet-content"],[data-slot="drawer-content"]')) {
        return;
      }

      shortcutNotify(dotnet, "clear-selection");
      return;
    }

    if ((event.key === "Delete" || event.key === "Backspace") && !isEditableTarget(target)) {
      const chip = typeof target.closest === "function" ? target.closest("[data-filter-chip]") : null;
      if (chip) {
        event.preventDefault();
        chip.click?.();
      }
    }
  };

  if (typeof root.addEventListener === "function") {
    root.addEventListener("pointerdown", onPointerDown);
  }
  document.addEventListener("keydown", onKeyDown);
  shortcutBindings.set(root, { onKeyDown, onPointerDown });
}

/** Removes the global keyboard listeners bound to a table root. */
export function unbindShortcuts(root) {
  const timer = root ? announceTimers.get(root) : null;
  if (timer) {
    clearTimeout(timer);
    announceTimers.delete(root);
  }

  const binding = root ? shortcutBindings.get(root) : null;
  if (!binding) {
    return;
  }

  if (typeof document !== "undefined" && typeof document.removeEventListener === "function") {
    document.removeEventListener("keydown", binding.onKeyDown);
  }

  if (binding.onPointerDown && typeof root.removeEventListener === "function") {
    root.removeEventListener("pointerdown", binding.onPointerDown);
  }

  if (shortcutActiveRoot === root) {
    shortcutActiveRoot = null;
  }

  shortcutBindings.delete(root);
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

// ---------------------------------------------------------------------------------------------
// Master-detail split panel resizing
// ---------------------------------------------------------------------------------------------

const detailBindings = new WeakMap();
const DETAIL_RESIZER = '[data-slot="data-table-detail-resizer"]';
const DETAIL_PANEL = '[data-slot="data-table-detail-panel"]';

function notifyMethod(dotnet, method, ...args) {
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function") {
    return;
  }
  try {
    const result = dotnet.invokeMethodAsync(method, ...args);
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break page interactions */
  }
}

export function bindDetailResize(root, dotnet) {
  unbindDetailResize(root);
  if (!root || typeof root.addEventListener !== "function") {
    return;
  }

  let drag = null;

  const onPointerDown = (event) => {
    if (event.button !== undefined && event.button !== 0) {
      return;
    }
    const target = event.target;
    const handle = typeof target?.closest === "function" ? target.closest(DETAIL_RESIZER) : null;
    if (!handle || !root.contains(handle)) {
      return;
    }
    const panel = root.querySelector(DETAIL_PANEL);
    if (!panel) {
      return;
    }
    event.preventDefault();
    drag = {
      handle,
      panel,
      pointerId: event.pointerId,
      startX: event.clientX,
      startWidth: panel.getBoundingClientRect().width || toNumber(panel.style.width) || 360,
      min: Math.max(80, toNumber(handle.dataset.minWidth) ?? 240),
      max: toNumber(handle.dataset.maxWidth) ?? Number.POSITIVE_INFINITY,
      width: panel.getBoundingClientRect().width || 360,
    };
    handle.setPointerCapture?.(event.pointerId);
    root.dataset.detailResizing = "true";
  };

  const onPointerMove = (event) => {
    if (!drag) {
      return;
    }
    // The panel sits to the inline end of the table in LTR: dragging its start edge left widens it.
    let delta = drag.startX - event.clientX;
    if (isRtl(root)) {
      delta = -delta;
    }
    const width = clamp(drag.startWidth + delta, drag.min, drag.max);
    drag.width = width;
    drag.panel.style.width = `${Math.round(width)}px`;
    event.preventDefault();
  };

  const finishDrag = (event) => {
    if (!drag) {
      return;
    }
    const { handle, width, pointerId } = drag;
    drag = null;
    if (handle.hasPointerCapture?.(pointerId)) {
      handle.releasePointerCapture?.(pointerId);
    }
    delete root.dataset.detailResizing;
    if (Number.isFinite(width)) {
      notifyMethod(dotnet, "OnDetailResize", round(width));
    }
  };

  const onKeyDown = (event) => {
    const target = event.target;
    const handle = typeof target?.closest === "function" ? target.closest(DETAIL_RESIZER) : null;
    if (!handle || handle !== target || !root.contains(handle)) {
      return;
    }
    let direction = 0;
    if (event.key === "ArrowLeft") {
      direction = 1; // widen the panel (its start edge moves left)
    } else if (event.key === "ArrowRight") {
      direction = -1;
    } else {
      return;
    }
    const panel = root.querySelector(DETAIL_PANEL);
    if (!panel) {
      return;
    }
    event.preventDefault();
    if (isRtl(root)) {
      direction = -direction;
    }
    const current = panel.getBoundingClientRect().width || toNumber(panel.style.width) || 360;
    const min = Math.max(80, toNumber(handle.dataset.minWidth) ?? 240);
    const max = toNumber(handle.dataset.maxWidth) ?? Number.POSITIVE_INFINITY;
    const width = clamp(current + direction * (event.shiftKey ? 48 : 16), min, max);
    panel.style.width = `${Math.round(width)}px`;
    notifyMethod(dotnet, "OnDetailResize", round(width));
  };

  root.addEventListener("pointerdown", onPointerDown);
  root.addEventListener("pointermove", onPointerMove);
  root.addEventListener("pointerup", finishDrag);
  root.addEventListener("pointercancel", finishDrag);
  root.addEventListener("keydown", onKeyDown);
  detailBindings.set(root, { onPointerDown, onPointerMove, finishDrag, onKeyDown });
}

export function unbindDetailResize(root) {
  const binding = root ? detailBindings.get(root) : null;
  if (!binding) {
    return;
  }
  root.removeEventListener("pointerdown", binding.onPointerDown);
  root.removeEventListener("pointermove", binding.onPointerMove);
  root.removeEventListener("pointerup", binding.finishDrag);
  root.removeEventListener("pointercancel", binding.finishDrag);
  root.removeEventListener("keydown", binding.onKeyDown);
  delete root.dataset.detailResizing;
  detailBindings.delete(root);
}

// ---------------------------------------------------------------------------------------------
// Cell range selection, clipboard copy/paste and fill handle
// ---------------------------------------------------------------------------------------------

const rangeBindings = new WeakMap();
let activeRangeRoot = null;
const FILL_HANDLE_SLOT = "data-table-fill-handle";

function gridMatrix(root) {
  const rows = [];
  const trs = root.querySelectorAll("tr[data-row-key]");
  for (const tr of trs) {
    const cells = Array.from(tr.querySelectorAll("td[data-grid-cell]"));
    if (cells.length === 0) {
      continue;
    }
    rows.push({ tr, rowKey: tr.getAttribute("data-row-key") || "", cells });
  }
  return rows;
}

function cellInfo(matrix, cell) {
  for (let rowIndex = 0; rowIndex < matrix.length; rowIndex += 1) {
    const row = matrix[rowIndex];
    const colIndex = row.cells.indexOf(cell);
    if (colIndex >= 0) {
      return {
        rowIndex,
        colIndex,
        rowKey: row.rowKey,
        columnId: cell.getAttribute("data-column-id") || "",
        cell,
      };
    }
  }
  return null;
}

function normalizeRect(anchor, focus) {
  return {
    r1: Math.min(anchor.rowIndex, focus.rowIndex),
    r2: Math.max(anchor.rowIndex, focus.rowIndex),
    c1: Math.min(anchor.colIndex, focus.colIndex),
    c2: Math.max(anchor.colIndex, focus.colIndex),
  };
}

function cellValue(cell) {
  if (!cell) {
    return "";
  }
  if (cell.hasAttribute("data-cell-value")) {
    return cell.getAttribute("data-cell-value") ?? "";
  }
  return (cell.innerText ?? cell.textContent ?? "").trim();
}

function clearRangeMarks(root) {
  for (const cell of root.querySelectorAll("td[data-grid-cell]")) {
    cell.removeAttribute("data-range-selected");
    cell.removeAttribute("data-range-anchor");
    cell.removeAttribute("data-range-focus");
    cell.removeAttribute("data-fill-target");
  }
  for (const handle of root.querySelectorAll(`[data-slot="${FILL_HANDLE_SLOT}"]`)) {
    handle.remove();
  }
}

function renderSelection(root, state) {
  for (const cell of root.querySelectorAll("td[data-grid-cell]")) {
    cell.removeAttribute("data-range-selected");
    cell.removeAttribute("data-range-anchor");
    cell.removeAttribute("data-range-focus");
  }
  for (const handle of root.querySelectorAll(`[data-slot="${FILL_HANDLE_SLOT}"]`)) {
    handle.remove();
  }
  if (!state.anchor || !state.focus) {
    return;
  }
  const matrix = gridMatrix(root);
  const rect = normalizeRect(state.anchor, state.focus);
  for (let r = rect.r1; r <= rect.r2; r += 1) {
    const row = matrix[r];
    if (!row) continue;
    for (let c = rect.c1; c <= rect.c2; c += 1) {
      const cell = row.cells[c];
      if (!cell) continue;
      cell.setAttribute("data-range-selected", "true");
    }
  }
  const anchorCell = matrix[state.anchor.rowIndex]?.cells[state.anchor.colIndex];
  if (anchorCell) anchorCell.setAttribute("data-range-anchor", "true");
  const bottomRight = matrix[rect.r2]?.cells[rect.c2];
  if (!bottomRight) {
    return;
  }
  bottomRight.setAttribute("data-range-focus", "true");
  const handle = document.createElement("span");
  handle.setAttribute("data-slot", FILL_HANDLE_SLOT);
  handle.setAttribute("role", "presentation");
  handle.setAttribute("aria-hidden", "true");
  handle.style.cssText =
    "position:absolute;right:-4px;bottom:-4px;width:8px;height:8px;background:var(--primary);" +
    "border:1px solid var(--background);border-radius:1px;cursor:crosshair;z-index:6;";
  bottomRight.appendChild(handle);
}

function clearFillMarks(root) {
  for (const cell of root.querySelectorAll("td[data-fill-target]")) {
    cell.removeAttribute("data-fill-target");
  }
}

function cellUnderPoint(root, event) {
  if (typeof document === "undefined" || typeof document.elementFromPoint !== "function") {
    return null;
  }
  const element = document.elementFromPoint(event.clientX, event.clientY);
  const cell = typeof element?.closest === "function" ? element.closest("td[data-grid-cell]") : null;
  return cell && root.contains(cell) ? cell : null;
}

async function writeClipboard(text) {
  try {
    if (typeof navigator !== "undefined" && navigator.clipboard?.writeText) {
      await navigator.clipboard.writeText(text);
      return true;
    }
  } catch {
    /* fall through to the textarea fallback */
  }
  if (typeof document === "undefined" || typeof document.createElement !== "function") {
    return false;
  }
  const textarea = document.createElement("textarea");
  textarea.value = text;
  textarea.style.cssText = "position:fixed;left:-10000px;top:-10000px;";
  document.body.appendChild(textarea);
  textarea.select();
  let copied = false;
  try {
    copied = document.execCommand("copy");
  } catch {
    copied = false;
  }
  textarea.remove();
  return copied;
}

async function readClipboard() {
  if (typeof navigator !== "undefined" && navigator.clipboard?.readText) {
    try {
      return await navigator.clipboard.readText();
    } catch {
      /* permission denied or insecure context */
    }
  }
  return "";
}

function selectionTsv(root, state) {
  if (!state.anchor || !state.focus) {
    return "";
  }
  const matrix = gridMatrix(root);
  const rect = normalizeRect(state.anchor, state.focus);
  const lines = [];
  for (let r = rect.r1; r <= rect.r2; r += 1) {
    const row = matrix[r];
    if (!row) continue;
    const values = [];
    for (let c = rect.c1; c <= rect.c2; c += 1) {
      values.push(cellValue(row.cells[c]));
    }
    lines.push(values.join("\t"));
  }
  return lines.join("\n");
}

export async function copySelection(root) {
  const binding = root ? rangeBindings.get(root) : null;
  if (!binding || !binding.state.anchor || !binding.state.focus) {
    return false;
  }
  const text = selectionTsv(root, binding.state);
  if (!text) {
    return false;
  }
  return await writeClipboard(text);
}

async function pasteAtSelection(root, dotnet, binding) {
  const state = binding.state;
  if (!state.anchor) {
    return;
  }
  const text = await readClipboard();
  if (!text) {
    return;
  }
  const matrix = gridMatrix(root);
  const rect = normalizeRect(state.anchor, state.focus ?? state.anchor);
  const startRow = rect.r1;
  const startCol = rect.c1;
  const startRowKey = matrix[startRow]?.rowKey || "";
  const startColumnId = matrix[startRow]?.cells[startCol]?.getAttribute("data-column-id") || "";
  const lines = text.replace(/\r\n/g, "\n").replace(/\r/g, "\n").split("\n");
  if (lines.length > 0 && lines[lines.length - 1] === "") {
    lines.pop();
  }
  const updates = [];
  for (let r = 0; r < lines.length; r += 1) {
    const columnValues = lines[r].split("\t");
    const targetRow = matrix[startRow + r];
    if (!targetRow) break;
    for (let c = 0; c < columnValues.length; c += 1) {
      const targetCell = targetRow.cells[startCol + c];
      if (!targetCell) break;
      updates.push({
        rowKey: targetRow.rowKey,
        columnId: targetCell.getAttribute("data-column-id") || "",
        value: columnValues[c],
      });
    }
  }
  if (updates.length > 0) {
    notifyMethod(dotnet, "OnPasteCellsAsync", startRowKey, startColumnId, JSON.stringify(updates));
  }
}

function fillTargetRect(sourceRect, hover, matrix) {
  const info = cellInfo(matrix, hover);
  if (!info) {
    return null;
  }
  const vertical = Math.abs(info.rowIndex - sourceRect.r2) >= Math.abs(info.colIndex - sourceRect.c2);
  const target = { ...sourceRect, direction: vertical ? "vertical" : "horizontal" };
  if (vertical) {
    if (info.rowIndex > sourceRect.r2) {
      target.r1 = sourceRect.r1;
      target.r2 = info.rowIndex;
      target.c1 = sourceRect.c1;
      target.c2 = sourceRect.c2;
    } else if (info.rowIndex < sourceRect.r1) {
      target.r1 = info.rowIndex;
      target.r2 = sourceRect.r2;
      target.c1 = sourceRect.c1;
      target.c2 = sourceRect.c2;
    } else {
      return null;
    }
  } else if (info.colIndex > sourceRect.c2) {
    target.c1 = sourceRect.c1;
    target.c2 = info.colIndex;
    target.r1 = sourceRect.r1;
    target.r2 = sourceRect.r2;
  } else if (info.colIndex < sourceRect.c1) {
    target.c1 = info.colIndex;
    target.c2 = sourceRect.c2;
    target.r1 = sourceRect.r1;
    target.r2 = sourceRect.r2;
  } else {
    return null;
  }
  return target;
}

function applyFill(root, dotnet, sourceRect, targetRect, matrix) {
  if (!targetRect) {
    return;
  }
  const sourceHeight = sourceRect.r2 - sourceRect.r1 + 1;
  const sourceWidth = sourceRect.c2 - sourceRect.c1 + 1;
  const updates = [];
  const startRowKey = matrix[sourceRect.r1]?.rowKey || "";
  const startColumnId = matrix[sourceRect.r1]?.cells[sourceRect.c1]?.getAttribute("data-column-id") || "";
  for (let r = targetRect.r1; r <= targetRect.r2; r += 1) {
    const row = matrix[r];
    if (!row) continue;
    for (let c = targetRect.c1; c <= targetRect.c2; c += 1) {
      if (r >= sourceRect.r1 && r <= sourceRect.r2 && c >= sourceRect.c1 && c <= sourceRect.c2) {
        continue;
      }
      const targetCell = row.cells[c];
      if (!targetCell) continue;
      const sourceRow = sourceRect.r1 + ((r - sourceRect.r1) % sourceHeight + sourceHeight) % sourceHeight;
      const sourceCol = sourceRect.c1 + ((c - sourceRect.c1) % sourceWidth + sourceWidth) % sourceWidth;
      const value = cellValue(matrix[sourceRow]?.cells[sourceCol]);
      updates.push({
        rowKey: row.rowKey,
        columnId: targetCell.getAttribute("data-column-id") || "",
        value,
      });
    }
  }
  if (updates.length > 0) {
    notifyMethod(dotnet, "OnFillCellsAsync", startRowKey, startColumnId, JSON.stringify(updates));
  }
}

export function bindCellRange(root, dotnet, options = {}) {
  unbindCellRange(root);
  if (!root || typeof document === "undefined" || typeof document.addEventListener !== "function") {
    return;
  }

  const canCopy = options.copy !== false;
  const canPaste = options.paste !== false;
  const canFill = options.fill !== false;
  const state = {
    anchor: null,
    focus: null,
    dragging: false,
    fill: null,
  };

  const binding = { state, dotnet, onPointerDown: null, onPointerMove: null, onPointerUp: null, onKeyDown: null };
  rangeBindings.set(root, binding);

  const startSelection = (event, cell) => {
    const matrix = gridMatrix(root);
    const info = cellInfo(matrix, cell);
    if (!info) {
      return false;
    }
    if (event.shiftKey && state.anchor) {
      state.focus = info;
    } else {
      state.anchor = info;
      state.focus = info;
    }
    state.dragging = true;
    activeRangeRoot = root;
    root.dataset.rangeSelecting = "true";
    renderSelection(root, state);
    return true;
  };

  const onPointerDown = (event) => {
    if (event.button !== undefined && event.button !== 0) {
      return;
    }
    const target = event.target;
    if (typeof target?.closest !== "function") {
      return;
    }

    const handle = target.closest(`[data-slot="${FILL_HANDLE_SLOT}"]`);
    if (handle && root.contains(handle) && canFill && state.anchor && state.focus) {
      event.preventDefault();
      event.stopPropagation();
      const matrix = gridMatrix(root);
      state.fill = {
        pointerId: event.pointerId,
        source: normalizeRect(state.anchor, state.focus),
        target: null,
        matrix,
      };
      root.setPointerCapture?.(event.pointerId);
      return;
    }

    if (target.closest("input, textarea, select, button, a, [contenteditable='true']")) {
      return;
    }
    const cell = target.closest("td[data-grid-cell]");
    if (!cell || !root.contains(cell)) {
      return;
    }
    startSelection(event, cell);
  };

  const onPointerMove = (event) => {
    if (state.fill) {
      const hover = cellUnderPoint(root, event);
      const target = hover ? fillTargetRect(state.fill.source, hover, state.fill.matrix) : null;
      state.fill.target = target;
      clearFillMarks(root);
      if (target) {
        const matrix = state.fill.matrix;
        for (let r = target.r1; r <= target.r2; r += 1) {
          const row = matrix[r];
          if (!row) continue;
          for (let c = target.c1; c <= target.c2; c += 1) {
            if (r >= state.fill.source.r1 && r <= state.fill.source.r2 &&
                c >= state.fill.source.c1 && c <= state.fill.source.c2) {
              continue;
            }
            row.cells[c]?.setAttribute("data-fill-target", "true");
          }
        }
      }
      event.preventDefault();
      return;
    }
    if (!state.dragging) {
      return;
    }
    const cell = cellUnderPoint(root, event);
    if (!cell) {
      return;
    }
    const matrix = gridMatrix(root);
    const info = cellInfo(matrix, cell);
    if (!info) {
      return;
    }
    state.focus = info;
    renderSelection(root, state);
  };

  const finishPointer = (event) => {
    if (state.fill) {
      const fill = state.fill;
      state.fill = null;
      clearFillMarks(root);
      if (fill.target) {
        applyFill(root, dotnet, fill.source, fill.target, fill.matrix);
        const matrix = gridMatrix(root);
        const anchor = state.anchor ? cellInfo(matrix, state.anchor.cell) : null;
        const focus = state.focus ? cellInfo(matrix, state.focus.cell) : null;
        if (anchor && focus) {
          state.anchor = anchor;
          state.focus = focus;
          renderSelection(root, state);
        }
      }
      root.releasePointerCapture?.(fill.pointerId);
      event.preventDefault();
      return;
    }
    if (!state.dragging) {
      return;
    }
    state.dragging = false;
    delete root.dataset.rangeSelecting;
  };

  const onKeyDown = (event) => {
    if (activeRangeRoot !== root || !state.anchor || !state.focus) {
      return;
    }
    if (isEditableTarget(event.target)) {
      return;
    }
    const modifier = event.ctrlKey || event.metaKey;
    const key = typeof event.key === "string" ? event.key.toLowerCase() : "";
    if (!modifier || event.altKey) {
      return;
    }
    if (key === "c" && !event.shiftKey && canCopy) {
      event.preventDefault();
      copySelection(root).catch(() => {});
    } else if (key === "v" && !event.shiftKey && canPaste) {
      event.preventDefault();
      pasteAtSelection(root, dotnet, binding).catch(() => {});
    }
  };

  binding.onPointerDown = onPointerDown;
  binding.onPointerMove = onPointerMove;
  binding.onPointerUp = finishPointer;
  binding.onKeyDown = onKeyDown;

  root.addEventListener("pointerdown", onPointerDown);
  root.addEventListener("pointermove", onPointerMove);
  root.addEventListener("pointerup", finishPointer);
  root.addEventListener("pointercancel", finishPointer);
  document.addEventListener("keydown", onKeyDown);
  root.dataset.cellRangeBound = "true";
}

export function unbindCellRange(root) {
  const binding = root ? rangeBindings.get(root) : null;
  if (!binding) {
    return;
  }
  if (typeof document !== "undefined" && typeof document.removeEventListener === "function") {
    document.removeEventListener("keydown", binding.onKeyDown);
  }
  root.removeEventListener("pointerdown", binding.onPointerDown);
  root.removeEventListener("pointermove", binding.onPointerMove);
  root.removeEventListener("pointerup", binding.onPointerUp);
  root.removeEventListener("pointercancel", binding.onPointerUp);
  delete root.dataset.cellRangeBound;
  delete root.dataset.rangeSelecting;
  clearRangeMarks(root);
  if (activeRangeRoot === root) {
    activeRangeRoot = null;
  }
  rangeBindings.delete(root);
}

export function selectedCellCount(root) {
  if (!root || typeof root.querySelectorAll !== "function") {
    return 0;
  }
  return root.querySelectorAll('td[data-grid-cell][data-range-selected="true"]').length;
}
