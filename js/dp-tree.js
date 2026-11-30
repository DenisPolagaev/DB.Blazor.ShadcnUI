// DB.Blazor.ShadcnUI — focus and scroll support for the Tree family.
//
// The tree's keyboard model lives in .NET: a key press changes the component state, and Blazor
// re-renders the roving `tabindex`. This module owns the two DOM operations the renderer cannot
// express: moving focus to the node whose `data-tree-key` the component chose, and stopping the
// page from scrolling while the arrow keys drive the tree. There is no global namespace and no
// dependency: the file is an ES module.

const ROOT_SELECTOR = '[data-slot="tree"]';
const ITEM_SELECTOR = '[role="treeitem"]';

// Keys the .NET keyboard model consumes. Preventing their default stops the page from scrolling
// under a focused node; a control inside the node keeps its own keys because only the treeitem
// itself counts.
const HANDLED_KEYS = new Set([
  "ArrowUp",
  "ArrowDown",
  "ArrowLeft",
  "ArrowRight",
  "Home",
  "End",
  " ",
  "Enter",
  "*",
]);

// Weak on purpose: a tree whose `unbindTree` call never arrived (a closed circuit) must still be
// collectable.
const bindings = new WeakMap();

function isTreeItem(element) {
  return !!element && element.getAttribute?.("role") === "treeitem";
}

function itemsOf(root) {
  if (!root || typeof root.querySelectorAll !== "function") {
    return [];
  }

  return Array.from(root.querySelectorAll(ITEM_SELECTOR));
}

/**
 * Binds the default-prevention listener of one tree. Calling it twice re-binds from scratch.
 *
 * @param {Element} root the `role="tree"` element.
 */
export function bindTree(root) {
  if (!root || typeof root.addEventListener !== "function") {
    return;
  }

  unbindTree(root);

  const onKeyDown = (event) => {
    const target = event.target;
    if (!isTreeItem(target)) {
      return;
    }

    if (target.getAttribute("aria-disabled") === "true") {
      return;
    }

    if (HANDLED_KEYS.has(event.key)) {
      event.preventDefault();
    }
  };

  root.addEventListener("keydown", onKeyDown);
  bindings.set(root, { onKeyDown });
}

/**
 * Removes the listener `bindTree` added. Safe to call for an element that was never bound.
 *
 * @param {Element} root the `role="tree"` element.
 */
export function unbindTree(root) {
  const binding = root ? bindings.get(root) : null;
  if (!binding) {
    return;
  }

  root.removeEventListener("keydown", binding.onKeyDown);
  bindings.delete(root);
}

/**
 * Focuses the tree item with the given key and scrolls it into view. Returns false when the node
 * is not rendered (a collapsed branch), so the caller can leave focus where it is.
 *
 * @param {Element} root the `role="tree"` element.
 * @param {string} key the node's `data-tree-key`.
 * @returns {boolean} whether a node was focused.
 */
export function focusTreeItem(root, key) {
  if (!root || typeof key !== "string" || !key) {
    return false;
  }

  const item = itemsOf(root).find((element) => element.dataset.treeKey === key);
  if (!item) {
    return false;
  }

  item.focus({ preventScroll: true });
  item.scrollIntoView({ block: "nearest", inline: "nearest" });
  return true;
}

/**
 * Scrolls a node into view without moving focus.
 *
 * @param {Element} root the `role="tree"` element.
 * @param {string} key the node's `data-tree-key`.
 * @returns {boolean} whether the node exists.
 */
export function scrollTreeItemIntoView(root, key) {
  if (!root || typeof key !== "string" || !key) {
    return false;
  }

  const item = itemsOf(root).find((element) => element.dataset.treeKey === key);
  if (!item) {
    return false;
  }

  item.scrollIntoView({ block: "nearest", inline: "nearest" });
  return true;
}

/** The root selector, exported so tests and hosts do not duplicate the string. */
export const TREE_ROOT_SELECTOR = ROOT_SELECTOR;
