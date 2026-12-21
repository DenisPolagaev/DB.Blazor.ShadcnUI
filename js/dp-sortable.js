// DB.Blazor.ShadcnUI — pointer and keyboard reordering for the Sortable family.
//
// The component model cannot express a drag: the item must follow the pointer while its original
// place becomes a placeholder, and the neighbours must make room without a .NET round-trip. This
// module owns that DOM work and reports only the final old/new indices through
// `DotNet.invokeMethodAsync("OnReorderAsync", oldIndex, newIndex)`.
//
// Keyboard reordering follows dnd-kit: Space lifts, the arrow keys move, Space/Enter drops and
// Escape restores the original position. Every step is announced through the live region the
// component renders. There is no global namespace and no dependency: the file is an ES module.

const bindings = new WeakMap();

const ROOT_SELECTOR = '[data-slot="sortable"]';
const LIST_SELECTOR = '[data-slot="sortable-list"]';
const ITEM_SELECTOR = '[data-slot="sortable-item"]';
const HANDLE_SELECTOR = '[data-slot="sortable-handle"]';
const ANNOUNCEMENT_SELECTOR = '[data-slot="sortable-announcement"]';
const PLACEHOLDER_SLOT = "sortable-placeholder";

function allItems(root) {
  if (!root || !root.children) {
    return [];
  }

  return Array.from(root.children).filter(
    (element) => element.getAttribute?.("data-slot") === "sortable-item",
  );
}

function enabledItems(root) {
  return allItems(root).filter((item) => item.getAttribute("data-disabled") !== "true");
}

function indexOf(items, item) {
  return items.indexOf(item);
}

function labelOf(item) {
  const label = item?.querySelector?.('[data-slot="sortable-item-label"]');
  const text = label?.textContent?.trim();
  return text || item?.getAttribute?.("aria-label") || item?.dataset?.id || "Item";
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
  if (!root || !text) {
    return;
  }

  const region = root.querySelector(ANNOUNCEMENT_SELECTOR);
  if (!region) {
    return;
  }

  region.textContent = "";
  region.textContent = text;
}

function notify(dotnet, oldIndex, newIndex) {
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function" || oldIndex === newIndex) {
    return;
  }

  try {
    const result = dotnet.invokeMethodAsync("OnReorderAsync", oldIndex, newIndex);
    // The circuit may be gone by the time the drop lands; that is not an error worth surfacing.
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

function autoScroll(event, axis) {
  if (typeof window === "undefined") {
    return;
  }

  const edge = 48;
  const speed = 16;
  const vertical = axis !== "horizontal";
  const horizontal = axis !== "vertical";

  if (vertical) {
    if (event.clientY < edge) {
      window.scrollBy?.(0, -speed);
    } else if (event.clientY > window.innerHeight - edge) {
      window.scrollBy?.(0, speed);
    }
  }

  if (horizontal) {
    if (event.clientX < edge) {
      window.scrollBy?.(-speed, 0);
    } else if (event.clientX > window.innerWidth - edge) {
      window.scrollBy?.(speed, 0);
    }
  }
}

function makePlaceholder(root, item) {
  const rect = item.getBoundingClientRect();
  const placeholder = document.createElement("div");
  placeholder.setAttribute("data-slot", PLACEHOLDER_SLOT);
  placeholder.className = "cn-sortable-placeholder rounded-md border border-dashed border-border bg-muted/40";
  placeholder.style.width = `${rect.width}px`;
  placeholder.style.height = `${rect.height}px`;
  placeholder.style.pointerEvents = "none";
  placeholder.style.flexShrink = "0";
  placeholder.setAttribute("aria-hidden", "true");
  root.insertBefore(placeholder, item);
  return { placeholder, rect };
}

function positionOfPlaceholder(root, item, placeholder) {
  const others = allItems(root).filter((element) => element !== item);
  for (let index = 0; index < others.length; index += 1) {
    const relation = placeholder.compareDocumentPosition(others[index]);
    if (relation & Node.DOCUMENT_POSITION_FOLLOWING) {
      return index;
    }
  }

  return others.length;
}

function itemAfterPlaceholder(root, item, placeholder) {
  const others = allItems(root).filter((element) => element !== item);
  for (const other of others) {
    if (placeholder.compareDocumentPosition(other) & Node.DOCUMENT_POSITION_FOLLOWING) {
      return other;
    }
  }

  return null;
}

function resetItem(item, originalStyle) {
  if (!item) {
    return;
  }

  if (typeof originalStyle === "string") {
    item.setAttribute("style", originalStyle);
  } else {
    item.removeAttribute("style");
  }

  item.classList.remove("cn-sortable-item-dragging");
  delete item.dataset.dragging;
}

function restoreOriginalPosition(list, item, originalNext) {
  if (originalNext && originalNext.parentElement === list) {
    list.insertBefore(item, originalNext);
  } else {
    list.appendChild(item);
  }
}

/**
 * Binds one sortable list. Calling it twice re-binds from scratch.
 *
 * @param {Element} root the `data-slot="sortable"` element.
 * @param {object} dotnet the `DotNetObjectReference` of the `Sortable` component.
 * @param {object} options `{ axis, disabled, handleOnly, showHandle, animated, itemIds, labels }`.
 */
export function bindSortable(root, dotnet, options = {}) {
  if (!root || typeof root.addEventListener !== "function") {
    return;
  }

  unbindSortable(root);

  const axis = options.axis === "horizontal" || options.axis === "grid" ? options.axis : "vertical";
  const labels = options.labels ?? {};
  const container = root.querySelector(LIST_SELECTOR) ?? root;
  const disabled = () => options.disabled === true || container.getAttribute("aria-disabled") === "true";

  let drag = null;
  let keyboard = null;
  let moveFrame = 0;
  let pendingMove = null;

  const onPointerDown = (event) => {
    if (disabled() || (event.button !== undefined && event.button !== 0)) {
      return;
    }

    const target = event.target;
    if (typeof target?.closest !== "function") {
      return;
    }

    const item = target.closest(ITEM_SELECTOR);
    if (!item || item.parentElement !== container || item.getAttribute("data-disabled") === "true") {
      return;
    }

    if (options.handleOnly) {
      const handle = target.closest(HANDLE_SELECTOR);
      if (!handle || handle.closest(ITEM_SELECTOR) !== item || handle.disabled) {
        return;
      }
    }

    event.preventDefault();
    if (keyboard) {
      return;
    }

    const all = allItems(container);
    const oldIndex = indexOf(all, item);
    if (oldIndex < 0) {
      return;
    }

    const originalStyle = item.getAttribute("style");
    const { placeholder, rect } = makePlaceholder(container, item);
    item.style.position = "fixed";
    item.style.left = `${rect.left}px`;
    item.style.top = `${rect.top}px`;
    item.style.width = `${rect.width}px`;
    item.style.height = `${rect.height}px`;
    item.style.margin = "0";
    item.style.zIndex = "50";
    item.style.pointerEvents = "none";
    item.style.touchAction = "none";
    item.classList.add("cn-sortable-item-dragging");
    item.dataset.dragging = "true";
    root.dataset.dragging = "true";

    drag = {
      item,
      placeholder,
      oldIndex,
      originalStyle,
      startX: event.clientX,
      startY: event.clientY,
      left: rect.left,
      top: rect.top,
      pointerId: event.pointerId,
    };

    item.setPointerCapture?.(event.pointerId);
    announce(root, format(labels.grabbed, labelOf(item), oldIndex + 1, all.length));

    const handle = target.closest(HANDLE_SELECTOR);
    if (handle) {
      handle.dataset.dragging = "true";
    }
  };

  const applyMove = (event) => {
    if (!drag) {
      return;
    }

    const deltaX = event.clientX - drag.startX;
    const deltaY = event.clientY - drag.startY;
    const item = drag.item;

    if (axis === "vertical") {
      item.style.top = `${drag.top + deltaY}px`;
    } else if (axis === "horizontal") {
      item.style.left = `${drag.left + deltaX}px`;
    } else {
      item.style.left = `${drag.left + deltaX}px`;
      item.style.top = `${drag.top + deltaY}px`;
    }

    autoScroll(event, axis);

    const others = allItems(container).filter((element) => element !== item);
    const pointer = axis === "horizontal" ? event.clientX : event.clientY;
    let before = null;

    for (const candidate of others) {
      const rect = candidate.getBoundingClientRect();
      const midpoint = axis === "horizontal" ? rect.left + rect.width / 2 : rect.top + rect.height / 2;
      if (pointer < midpoint) {
        before = candidate;
        break;
      }
    }

    if (before) {
      container.insertBefore(drag.placeholder, before);
    } else {
      const last = others[others.length - 1];
      if (last) {
        last.after(drag.placeholder);
      } else {
        container.appendChild(drag.placeholder);
      }
    }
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

  const cancelPendingMove = () => {
    if (moveFrame && typeof cancelAnimationFrame === "function") {
      cancelAnimationFrame(moveFrame);
      moveFrame = 0;
    }

    pendingMove = null;
  };

  const onPointerMove = (event) => {
    if (!drag || (event.pointerId !== undefined && event.pointerId !== drag.pointerId)) {
      return;
    }

    event.preventDefault();
    pendingMove = event;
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

  const finishPointer = (event) => {
    if (!drag) {
      return;
    }

    flushMove();
    const { item, placeholder, oldIndex, originalStyle, pointerId } = drag;
    const newIndex = positionOfPlaceholder(container, item, placeholder);
    const before = itemAfterPlaceholder(container, item, placeholder);

    if (before) {
      container.insertBefore(item, before);
    } else {
      container.appendChild(item);
    }

    placeholder.remove();
    if (item.hasPointerCapture?.(pointerId)) {
      item.releasePointerCapture?.(pointerId);
    }

    resetItem(item, originalStyle);
    delete root.dataset.dragging;
    drag = null;
    item.focus?.({ preventScroll: true });
    announce(root, format(labels.dropped, labelOf(item), newIndex + 1, allItems(container).length));
    notify(dotnet, oldIndex, newIndex);
    event.preventDefault();
  };

  const cancelPointer = (event) => {
    if (!drag) {
      return;
    }

    cancelPendingMove();
    const { item, placeholder, originalStyle, pointerId } = drag;
    placeholder.remove();
    if (item.hasPointerCapture?.(pointerId)) {
      item.releasePointerCapture?.(pointerId);
    }

    resetItem(item, originalStyle);
    delete root.dataset.dragging;
    drag = null;
    item.focus?.({ preventScroll: true });
    announce(root, format(labels.cancelled, labelOf(item), ""));
    event.preventDefault();
  };

  const onKeyDown = (event) => {
    if (disabled()) {
      return;
    }

    const target = event.target;
    if (typeof target?.closest !== "function") {
      return;
    }

    const item = target.closest(ITEM_SELECTOR);
    if (!item || item.parentElement !== container || item.getAttribute("data-disabled") === "true") {
      return;
    }

    const isLift = (event.key === " " || event.key === "Enter") && !keyboard;
    if (isLift) {
      event.preventDefault();
      keyboard = {
        item,
        oldIndex: indexOf(allItems(container), item),
        originalNext: item.nextElementSibling,
        originalStyle: item.getAttribute("style"),
      };
      item.dataset.dragging = "true";
      item.classList.add("cn-sortable-item-dragging");
      item.focus?.({ preventScroll: true });
      announce(root, format(labels.grabbed, labelOf(item), keyboard.oldIndex + 1, allItems(container).length));
      return;
    }

    if (!keyboard) {
      return;
    }

    if (event.key === "Escape") {
      event.preventDefault();
      const { item: active, originalNext, originalStyle } = keyboard;
      restoreOriginalPosition(container, active, originalNext);
      resetItem(active, originalStyle);
      keyboard = null;
      active.focus?.({ preventScroll: true });
      announce(root, format(labels.cancelled, labelOf(active), ""));
      return;
    }

    if (event.key === " " || event.key === "Enter") {
      event.preventDefault();
      const { item: active, oldIndex, originalStyle } = keyboard;
      const newIndex = indexOf(allItems(container), active);
      resetItem(active, originalStyle);
      keyboard = null;
      active.focus?.({ preventScroll: true });
      announce(root, format(labels.dropped, labelOf(active), newIndex + 1, allItems(container).length));
      notify(dotnet, oldIndex, newIndex);
      return;
    }

    const direction = (() => {
      if (axis === "horizontal") {
        if (event.key === "ArrowLeft") return -1;
        if (event.key === "ArrowRight") return 1;
        return 0;
      }

      if (axis === "grid") {
        if (event.key === "ArrowLeft" || event.key === "ArrowUp") return -1;
        if (event.key === "ArrowRight" || event.key === "ArrowDown") return 1;
        return 0;
      }

      if (event.key === "ArrowUp") return -1;
      if (event.key === "ArrowDown") return 1;
      return 0;
    })();

    if (!direction) {
      return;
    }

    event.preventDefault();
    const list = allItems(container);
    let index = indexOf(list, keyboard.item);
    if (index < 0) {
      return;
    }

    let targetIndex = index + direction;
    while (targetIndex >= 0 && targetIndex < list.length) {
      const candidate = list[targetIndex];
      if (candidate === keyboard.item || candidate.getAttribute("data-disabled") === "true") {
        targetIndex += direction;
        continue;
      }

      if (direction > 0) {
        candidate.after(keyboard.item);
      } else {
        container.insertBefore(keyboard.item, candidate);
      }

      index = indexOf(allItems(container), keyboard.item);
      keyboard.item.focus?.({ preventScroll: true });
      announce(root, format(labels.moved, labelOf(keyboard.item), index + 1, list.length));
      return;
    }
  };

  root.addEventListener("pointerdown", onPointerDown);
  root.addEventListener("pointermove", onPointerMove);
  root.addEventListener("pointerup", finishPointer);
  root.addEventListener("pointercancel", cancelPointer);
  root.addEventListener("keydown", onKeyDown);

  bindings.set(root, {
    onPointerDown,
    onPointerMove,
    finishPointer,
    cancelPointer,
    onKeyDown,
    cancelPendingMove,
  });
}

/**
 * Removes the listeners of a sortable list and any in-flight placeholder. Safe to call for an
 * element that was never bound.
 *
 * @param {Element} root the `data-slot="sortable"` element.
 */
export function unbindSortable(root) {
  const binding = root ? bindings.get(root) : null;
  if (!binding) {
    return;
  }

  binding.cancelPendingMove?.();
  root.removeEventListener("pointerdown", binding.onPointerDown);
  root.removeEventListener("pointermove", binding.onPointerMove);
  root.removeEventListener("pointerup", binding.finishPointer);
  root.removeEventListener("pointercancel", binding.cancelPointer);
  root.removeEventListener("keydown", binding.onKeyDown);

  root.querySelectorAll(`[data-slot="${PLACEHOLDER_SLOT}"]`).forEach((placeholder) => placeholder.remove());
  root.querySelectorAll(`${ITEM_SELECTOR}[data-dragging="true"]`).forEach((item) => {
    item.classList.remove("cn-sortable-item-dragging");
    delete item.dataset.dragging;
    item.removeAttribute("style");
  });
  delete root.dataset.dragging;

  bindings.delete(root);
}

/** The root selector, exported so tests and hosts do not duplicate the string. */
export const SORTABLE_ROOT_SELECTOR = ROOT_SELECTOR;
