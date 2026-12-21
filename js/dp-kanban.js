// DB.Blazor.ShadcnUI — pointer and keyboard drag-and-drop for the Kanban family.
//
// The board must follow the pointer while a placeholder opens a gap in the target column and the
// board auto-scrolls near its edges. This module owns that DOM work and reports only the final
// position through `DotNet.invokeMethodAsync("OnMoveAsync", cardId, fromColumnId, fromIndex,
// toColumnId, toIndex)`. There is no .NET round-trip per frame.
//
// Keyboard movement follows dnd-kit: Space/Enter lifts a card, the arrow keys move it within and
// between columns, Space/Enter drops it, Escape restores it. Every step is announced through the
// live region the component renders. The file is an ES module: no global namespace and no
// dependency.

const bindings = new WeakMap();

const ROOT_SELECTOR = '[data-slot="kanban"]';
const COLUMN_SELECTOR = '[data-slot="kanban-column"]';
const CONTENT_SELECTOR = '[data-slot="kanban-column-content"]';
const CARD_SELECTOR = '[data-slot="kanban-card"]';
const EMPTY_SELECTOR = '[data-slot="kanban-empty"]';
const ANNOUNCER_SELECTOR = '[data-slot="kanban-announcer"]';
const PLACEHOLDER_SLOT = "kanban-placeholder";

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

function notify(dotnet, args) {
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function") {
    return;
  }

  try {
    const result = dotnet.invokeMethodAsync("OnMoveAsync", ...args);
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

function allColumns(root) {
  return Array.from(root.querySelectorAll(COLUMN_SELECTOR)).filter(
    (column) => column.parentElement === root || column.closest(ROOT_SELECTOR) === root,
  );
}

function columnOf(element) {
  return element?.closest?.(COLUMN_SELECTOR) ?? null;
}

function contentOf(column) {
  return column?.querySelector?.(CONTENT_SELECTOR) ?? column;
}

function cardsOf(content, exclude) {
  if (!content) {
    return [];
  }

  return Array.from(content.children).filter(
    (element) =>
      element.getAttribute?.("data-slot") === "kanban-card" && element !== exclude,
  );
}

function columnIdOf(column) {
  return column?.dataset?.columnId ?? "";
}

function cardLabel(card) {
  const title = card?.querySelector?.('[data-slot="kanban-card-title"]')?.textContent?.trim();
  return title || card?.getAttribute?.("aria-label") || card?.dataset?.cardId || "Card";
}

function createPlaceholder(card) {
  const rect = card.getBoundingClientRect();
  const placeholder = document.createElement("div");
  placeholder.setAttribute("data-slot", PLACEHOLDER_SLOT);
  placeholder.setAttribute("aria-hidden", "true");
  placeholder.style.width = `${rect.width}px`;
  placeholder.style.height = `${rect.height}px`;
  placeholder.style.pointerEvents = "none";
  placeholder.style.borderRadius = "0.375rem";
  placeholder.style.border = "1px dashed var(--border, currentColor)";
  placeholder.style.flexShrink = "0";
  return placeholder;
}

function showEmptySlots(content, hide) {
  content?.querySelectorAll?.(EMPTY_SELECTOR).forEach((empty) => {
    empty.style.display = hide ? "none" : "";
  });
}

function insertionIndex(content, card, pointerY) {
  const cards = cardsOf(content, card);
  for (let index = 0; index < cards.length; index += 1) {
    const rect = cards[index].getBoundingClientRect();
    if (pointerY < rect.top + rect.height / 2) {
      return index;
    }
  }

  return cards.length;
}

function placeholderIndex(content, placeholder, card) {
  if (!placeholder || placeholder.parentElement !== content) {
    return cardsOf(content, card).length;
  }

  const cards = cardsOf(content, card);
  for (let index = 0; index < cards.length; index += 1) {
    if (placeholder.compareDocumentPosition(cards[index]) & Node.DOCUMENT_POSITION_FOLLOWING) {
      return index;
    }
  }

  return cards.length;
}

function moveCardTo(content, card, index) {
  const cards = cardsOf(content, card);
  const before = cards[Math.min(Math.max(0, index), cards.length)] ?? null;
  content.insertBefore(card, before);
}

function highlightColumn(drag, column) {
  if (!column || drag.highlighted === column) {
    return;
  }

  if (drag.highlighted) {
    drag.highlighted.style.outline = drag.highlightedOutline ?? "";
    drag.highlighted.style.outlineOffset = drag.highlightedOffset ?? "";
  }

  drag.highlighted = column;
  drag.highlightedOutline = column.style.outline;
  drag.highlightedOffset = column.style.outlineOffset;
  column.style.outline = "2px solid var(--ring, currentColor)";
  column.style.outlineOffset = "-2px";
}

function clearHighlight(drag) {
  if (!drag?.highlighted) {
    return;
  }

  drag.highlighted.style.outline = drag.highlightedOutline ?? "";
  drag.highlighted.style.outlineOffset = drag.highlightedOffset ?? "";
  drag.highlighted = null;
}

function autoScroll(root, event) {
  if (!root || typeof root.scrollBy !== "function") {
    return;
  }

  const rect = root.getBoundingClientRect();
  const edge = 48;
  const speed = 18;
  let left = 0;
  let top = 0;

  if (event.clientX < rect.left + edge) {
    left = -speed;
  } else if (event.clientX > rect.right - edge) {
    left = speed;
  }

  if (event.clientY < rect.top + edge) {
    top = -speed;
  } else if (event.clientY > rect.bottom - edge) {
    top = speed;
  }

  if (left !== 0 || top !== 0) {
    root.scrollBy?.({ left, top });
  }
}

function resetCard(card) {
  if (!card) {
    return;
  }

  card.style.position = "";
  card.style.left = "";
  card.style.top = "";
  card.style.width = "";
  card.style.height = "";
  card.style.margin = "";
  card.style.zIndex = "";
  card.style.pointerEvents = "";
  card.style.touchAction = "";
  delete card.dataset.dragging;
  card.classList.remove("cn-kanban-card-dragging");
}

/**
 * Binds one Kanban board. Calling it twice re-binds from scratch.
 *
 * @param {Element} root the `data-slot="kanban"` element.
 * @param {object} dotnet the `DotNetObjectReference` of the `Kanban` component.
 * @param {object} options `{ disabled, sortable, orientation, columns, labels }`.
 */
export function bindKanban(root, dotnet, options = {}) {
  if (!root || typeof root.addEventListener !== "function") {
    return;
  }

  unbindKanban(root);

  const labels = options.labels ?? {};
  const disabled = () =>
    options.disabled === true
    || root.getAttribute("aria-disabled") === "true"
    || options.sortable === false;

  let drag = null;
  let keyboard = null;
  let cleanupWindow = null;
  const keyboardHighlight = { highlighted: null };

  const cleanup = () => {
    if (cleanupWindow) {
      cleanupWindow();
      cleanupWindow = null;
    }

    if (!drag) {
      return;
    }

    drag.placeholder?.remove();
    resetCard(drag.card);
    drag.card?.style.removeProperty("opacity");
    clearHighlight(drag);
    document.body.style.userSelect = drag.originalBodyUserSelect ?? "";
    drag = null;
  };

  const originalPositionOf = (card) => {
    const column = columnOf(card);
    const content = contentOf(column);
    return {
      column,
      content,
      index: cardsOf(content).indexOf(card),
    };
  };

  const onPointerDown = (event) => {
    if (disabled() || (event.button !== undefined && event.button !== 0) || keyboard) {
      return;
    }

    const target = event.target;
    if (typeof target?.closest !== "function") {
      return;
    }

    const card = target.closest(CARD_SELECTOR);
    if (!card || !root.contains(card) || card.getAttribute("data-disabled") === "true") {
      return;
    }

    const column = columnOf(card);
    const content = contentOf(column);
    if (!column || !content) {
      return;
    }

    const fromIndex = cardsOf(content).indexOf(card);
    if (fromIndex < 0) {
      return;
    }

    const rect = card.getBoundingClientRect();
    const placeholder = createPlaceholder(card);
    content.insertBefore(placeholder, card);
    showEmptySlots(content, true);

    card.style.position = "fixed";
    card.style.left = `${rect.left}px`;
    card.style.top = `${rect.top}px`;
    card.style.width = `${rect.width}px`;
    card.style.height = `${rect.height}px`;
    card.style.margin = "0";
    card.style.zIndex = "60";
    card.style.pointerEvents = "none";
    card.style.touchAction = "none";
    card.dataset.dragging = "true";
    card.classList.add("cn-kanban-card-dragging");
    root.dataset.dragging = "true";

    drag = {
      card,
      placeholder,
      fromColumn: column,
      fromColumnId: columnIdOf(column),
      fromIndex,
      originalBodyUserSelect: document.body.style.userSelect,
      startX: event.clientX,
      startY: event.clientY,
      left: rect.left,
      top: rect.top,
      highlighted: null,
    };

    document.body.style.userSelect = "none";
    announce(root, format(labels.grabbed, cardLabel(card), fromIndex + 1));

    let moveFrame = 0;
    let pendingMove = null;

    const applyMove = (moveEvent) => {
      if (!drag) {
        return;
      }

      drag.card.style.left = `${drag.left + (moveEvent.clientX - drag.startX)}px`;
      drag.card.style.top = `${drag.top + (moveEvent.clientY - drag.startY)}px`;
      autoScroll(root, moveEvent);

      const element = document.elementFromPoint?.(moveEvent.clientX, moveEvent.clientY);
      const targetColumn = columnOf(element);
      if (!targetColumn || !root.contains(targetColumn)) {
        return;
      }

      highlightColumn(drag, targetColumn);
      const targetContent = contentOf(targetColumn);
      showEmptySlots(targetContent, true);
      const index = insertionIndex(targetContent, drag.card, moveEvent.clientY);
      const cards = cardsOf(targetContent, drag.card);
      const before = cards[index] ?? null;
      targetContent.insertBefore(drag.placeholder, before);

      const targetLabel = targetColumn.querySelector('[data-slot="kanban-column-header"] h3')?.textContent?.trim()
        ?? columnIdOf(targetColumn)
        ?? "";
      announce(
        root,
        format(
          labels.moved,
          cardLabel(drag.card),
          targetLabel,
          index + 1,
          cards.length + 1,
        ),
      );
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
      if (!drag) {
        return;
      }

      flushMove();

      const element = document.elementFromPoint?.(upEvent.clientX, upEvent.clientY);
      let targetColumn = columnOf(element);
      if (!targetColumn || !root.contains(targetColumn)) {
        targetColumn = drag.placeholder.parentElement
          ? columnOf(drag.placeholder.parentElement)
          : drag.fromColumn;
      }

      const targetContent = contentOf(targetColumn);
      const toIndex = placeholderIndex(targetContent, drag.placeholder, drag.card);
      const toColumnId = columnIdOf(targetColumn);

      targetContent.insertBefore(drag.card, drag.placeholder);
      drag.placeholder.remove();
      resetCard(drag.card);
      showEmptySlots(targetContent, cardsOf(targetContent).length > 0);
      clearHighlight(drag);
      delete root.dataset.dragging;

      const fromColumnId = drag.fromColumnId;
      const fromIndex = drag.fromIndex;
      const card = drag.card;
      document.body.style.userSelect = drag.originalBodyUserSelect ?? "";
      drag = null;

      if (fromColumnId !== toColumnId || fromIndex !== toIndex) {
        notify(dotnet, [card.dataset.cardId ?? "", fromColumnId, fromIndex, toColumnId, toIndex]);
      }

      announce(root, format(labels.dropped, cardLabel(card), toColumnId, toIndex + 1));
      upEvent.preventDefault?.();
    };

    const onPointerCancel = () => {
      cancelMove();
      if (drag) {
        const { card, placeholder, fromColumn } = drag;
        const content = contentOf(fromColumn);
        if (placeholder.parentElement === content) {
          content.insertBefore(card, placeholder);
        }

        announce(root, labels.cancelled ?? "");
      }

      cleanup();
      delete root.dataset.dragging;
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
    if (disabled()) {
      return;
    }

    const target = event.target;
    if (typeof target?.closest !== "function") {
      return;
    }

    const card = target.closest(CARD_SELECTOR);
    if (!card || !root.contains(card)) {
      return;
    }

    const isLift = (event.key === " " || event.key === "Enter") && !keyboard;
    if (isLift) {
      event.preventDefault();
      const origin = originalPositionOf(card);
      keyboard = {
        card,
        fromColumn: origin.column,
        fromColumnId: columnIdOf(origin.column),
        fromIndex: origin.index,
        originalNext: card.nextElementSibling,
        originalParent: card.parentElement,
      };

      card.dataset.dragging = "true";
      card.classList.add("cn-kanban-card-dragging");
      card.focus?.({ preventScroll: true });
      announce(root, format(labels.grabbed, cardLabel(card), origin.index + 1));
      return;
    }

    if (!keyboard) {
      return;
    }

    if (event.key === "Escape") {
      event.preventDefault();
      const { card: active, originalNext, originalParent } = keyboard;
      if (originalParent) {
        if (originalNext && originalNext.parentElement === originalParent) {
          originalParent.insertBefore(active, originalNext);
        } else {
          originalParent.appendChild(active);
        }
      }

      resetCard(active);
      keyboard = null;
      clearHighlight(keyboardHighlight);
      active.focus?.({ preventScroll: true });
      announce(root, labels.cancelled ?? "");
      return;
    }

    if (event.key === " " || event.key === "Enter") {
      event.preventDefault();
      const { card: active, fromColumnId, fromIndex } = keyboard;
      const column = columnOf(active);
      const content = contentOf(column);
      const toIndex = cardsOf(content).indexOf(active);
      const toColumnId = columnIdOf(column);
      resetCard(active);
      keyboard = null;
      clearHighlight(keyboardHighlight);
      active.focus?.({ preventScroll: true });

      if (fromColumnId !== toColumnId || fromIndex !== toIndex) {
        notify(dotnet, [active.dataset.cardId ?? "", fromColumnId, fromIndex, toColumnId, toIndex]);
      }

      announce(root, format(labels.dropped, cardLabel(active), toColumnId, toIndex + 1));
      return;
    }

    if (event.key !== "ArrowUp"
      && event.key !== "ArrowDown"
      && event.key !== "ArrowLeft"
      && event.key !== "ArrowRight") {
      return;
    }

    event.preventDefault();
    const active = keyboard.card;
    const column = columnOf(active);
    const content = contentOf(column);
    const cards = cardsOf(content, active);
    const index = cardsOf(content).indexOf(active);

    if (event.key === "ArrowUp") {
      moveCardTo(content, active, Math.max(0, index - 1));
    } else if (event.key === "ArrowDown") {
      moveCardTo(content, active, Math.min(cards.length, index + 1));
    } else {
      const columns = allColumns(root);
      const current = columns.indexOf(column);
      const step = event.key === "ArrowLeft" ? -1 : 1;
      const next = columns[current + step];
      if (next) {
        const nextContent = contentOf(next);
        const targetIndex = Math.min(cardsOf(nextContent, active).length, Math.max(0, index));
        moveCardTo(nextContent, active, targetIndex);
        highlightColumn(keyboardHighlight, next);
      }
    }

    active.focus?.({ preventScroll: true });
    const updatedColumn = columnOf(active);
    const updatedContent = contentOf(updatedColumn);
    const updatedIndex = cardsOf(updatedContent).indexOf(active);
    const columnLabel = updatedColumn?.querySelector('[data-slot="kanban-column-header"] h3')?.textContent?.trim()
      ?? columnIdOf(updatedColumn)
      ?? "";
    announce(
      root,
      format(labels.moved, cardLabel(active), columnLabel, updatedIndex + 1, cardsOf(updatedContent).length),
    );
  };

  root.addEventListener("pointerdown", onPointerDown);
  root.addEventListener("keydown", onKeyDown);

  bindings.set(root, { onPointerDown, onKeyDown, cleanup, keyboardHighlight });
}

/**
 * Removes the listeners of a board and any in-flight placeholder. Safe to call for an element that
 * was never bound.
 *
 * @param {Element} root the `data-slot="kanban"` element.
 */
export function unbindKanban(root) {
  const binding = root ? bindings.get(root) : null;
  if (!binding) {
    return;
  }

  root.removeEventListener("pointerdown", binding.onPointerDown);
  root.removeEventListener("keydown", binding.onKeyDown);
  binding.cleanup?.();
  clearHighlight(binding.keyboardHighlight);
  delete root.dataset.dragging;
  root.querySelectorAll(`[data-slot="${PLACEHOLDER_SLOT}"]`).forEach((placeholder) => placeholder.remove());
  root.querySelectorAll(`${CARD_SELECTOR}[data-dragging="true"]`).forEach((card) => resetCard(card));
  root.querySelectorAll(EMPTY_SELECTOR).forEach((empty) => {
    empty.style.display = "";
  });

  bindings.delete(root);
}

/** The root selector, exported so tests and hosts do not duplicate the string. */
export const KANBAN_ROOT_SELECTOR = ROOT_SELECTOR;
