/*
 * DB.Blazor.ShadcnUI.Builder - pointer drag and drop and the canvas overlay.
 *
 * Two gestures share one engine: moving a node already on the canvas and dropping a new node from
 * the palette. Pointer events, not HTML5 drag and drop: the target container and the insertion index
 * must be computed inside nested containers, and the payload cannot travel through Blazor's
 * DataTransfer. The deepest node under the pointer picks the list, the nearest sibling picks the gap.
 *
 * The module also owns the overlay: label chips and the drag handle are drawn above the page, outside
 * the components' DOM, because a component such as Card clips its own overflow and would cut a chip
 * rendered inside it. Everything is styled with the same Tailwind utilities the page uses.
 */

const PALETTE_THRESHOLD = 6;
const CHIP_OFFSET = 24;
const NODE_SELECTOR = "[data-node-id]";

let listener = null;
let hovered = null;
let hoverFrame = 0;
let syncFrame = 0;
let dotNetRef = null;
let observer = null;
const chips = new Map();

export function attach(dotNet, root) {
    detach();

    dotNetRef = dotNet;

    const onPointerDown = (event) => {
        if (event.button !== 0 || !event.isPrimary) {
            return;
        }

        const handle = event.target.closest("[data-drag-handle]");

        if (handle && root.contains(handle)) {
            // A handle inside an overlay chip drags the node the chip belongs to.
            const chip = handle.closest("[data-slot=builder-overlay-chip]");
            const node = chip?.__node ?? handle.closest(NODE_SELECTOR);

            if (!node) {
                return;
            }

            event.preventDefault();
            event.stopPropagation();
            start(dotNet, {
                kind: "move",
                id: node.dataset.nodeId,
                node,
                title: node.dataset.nodeTitle || "Move",
            }, event);
            return;
        }

        const paletteItem = event.target.closest("[data-palette-slug]");

        if (paletteItem) {
            beginPaletteDrag(dotNet, paletteItem, event);
        }
    };

    const onPointerMove = (event) => hover(event);
    const onPointerLeave = () => clearHover();
    const onKeyDown = (event) => shortcuts(event, dotNet, root);
    const onResize = () => scheduleSync();

    root.addEventListener("pointerdown", onPointerDown, true);
    root.addEventListener("pointermove", onPointerMove);
    root.addEventListener("pointerleave", onPointerLeave);
    window.addEventListener("keydown", onKeyDown);
    window.addEventListener("resize", onResize);

    // Blazor owns `data-selected`; the overlay follows it and the node list, whatever changed them.
    observer = new MutationObserver(() => scheduleSync());
    observer.observe(root, {
        subtree: true,
        childList: true,
        attributes: true,
        attributeFilter: ["data-selected"],
    });

    listener = { root, onPointerDown, onPointerMove, onPointerLeave, onKeyDown, onResize };
    scheduleSync();
}

export function detach() {
    if (listener) {
        listener.root.removeEventListener("pointerdown", listener.onPointerDown, true);
        listener.root.removeEventListener("pointermove", listener.onPointerMove);
        listener.root.removeEventListener("pointerleave", listener.onPointerLeave);
        window.removeEventListener("keydown", listener.onKeyDown);
        window.removeEventListener("resize", listener.onResize);
        listener = null;
    }

    observer?.disconnect();
    observer = null;

    clearHover();
    clearChips();
    dotNetRef = null;
}

/* The freshly added node is scrolled into view, so a long page does not hide it. */
export function reveal() {
    const node = document.querySelector("[data-slot=builder-node][data-selected=true]");

    if (node) {
        node.scrollIntoView({ block: "nearest", behavior: "smooth" });
    }
}

/* ------------------------------------------------------------------------------------------- */
/* Overlay: one chip per hovered/selected node, positioned over the page.                        */
/* ------------------------------------------------------------------------------------------- */

function scheduleSync() {
    if (syncFrame) {
        return;
    }

    syncFrame = requestAnimationFrame(() => {
        syncFrame = 0;
        syncOverlay();
    });
}

function syncOverlay() {
    const root = listener?.root;
    const canvas = root?.querySelector("[data-slot=builder-canvas]");
    const overlay = canvas?.querySelector("[data-slot=builder-overlay]");

    if (!overlay) {
        clearChips();
        return;
    }

    const wanted = [];

    for (const node of canvas.querySelectorAll("[data-slot=builder-node]")) {
        if (node.dataset.selected === "true") {
            wanted.push({ node, role: "selected" });
        } else if (node.dataset.hover === "true") {
            wanted.push({ node, role: "hover" });
        }
    }

    const seen = new Set();

    for (const item of wanted) {
        const key = `${item.node.dataset.nodeId}:${item.role}`;
        seen.add(key);

        let chip = chips.get(key);

        if (!chip) {
            chip = createChip(item.node, item.role);
            overlay.appendChild(chip);
            chips.set(key, chip);
        }

        positionChip(overlay, chip, item.node);
    }

    for (const [key, chip] of chips) {
        if (!seen.has(key)) {
            chip.remove();
            chips.delete(key);
        }
    }
}

function createChip(node, role) {
    const selected = role === "selected";

    const chip = document.createElement("div");
    chip.dataset.slot = "builder-overlay-chip";
    chip.dataset.chip = role;
    chip.dataset.nodeId = node.dataset.nodeId;
    chip.className = selected
        ? "pointer-events-auto absolute flex h-6 items-center gap-0.5 rounded-md bg-primary px-1 text-primary-foreground shadow-md"
        : "pointer-events-auto absolute flex h-6 items-center gap-0.5 rounded-md bg-card px-1 shadow-sm ring-1 ring-border";
    chip.__node = node;

    const handle = document.createElement("button");
    handle.type = "button";
    handle.dataset.dragHandle = "";
    handle.className = "inline-flex size-5 shrink-0 cursor-grab touch-none items-center justify-center rounded text-xs leading-none opacity-70 hover:opacity-100 active:cursor-grabbing";
    handle.setAttribute("aria-label", `Drag ${node.dataset.nodeTitle || "node"}`);
    handle.textContent = "⠿";

    const kind = document.createElement("span");
    kind.className = selected
        ? "px-1 text-[0.6rem] font-semibold uppercase tracking-[0.08em] opacity-80"
        : "px-1 text-[0.6rem] font-semibold uppercase tracking-[0.08em] text-muted-foreground";
    kind.textContent = node.dataset.nodeKind || "block";

    const name = document.createElement("span");
    name.className = "max-w-48 truncate pr-1 text-xs font-medium";
    name.textContent = node.dataset.nodeTitle || node.dataset.nodeId;

    chip.addEventListener("click", (event) => {
        event.stopPropagation();
        Promise.resolve(dotNetRef?.invokeMethodAsync("SelectNode", node.dataset.nodeId)).catch(() => { });
    });

    chip.append(handle, kind, name);
    return chip;
}

function positionChip(overlay, chip, node) {
    const overlayRect = overlay.getBoundingClientRect();
    const rect = node.getBoundingClientRect();

    chip.style.left = `${Math.max(0, Math.round(rect.left - overlayRect.left))}px`;
    chip.style.top = `${Math.max(0, Math.round(rect.top - overlayRect.top - CHIP_OFFSET))}px`;
}

function clearChips() {
    for (const chip of chips.values()) {
        chip.remove();
    }

    chips.clear();
}

/* ------------------------------------------------------------------------------------------- */
/* Hover: exactly one node - the deepest under the pointer - gets `data-hover`.                 */
/* ------------------------------------------------------------------------------------------- */

function hover(event) {
    if (hoverFrame) {
        return;
    }

    const x = event.clientX;
    const y = event.clientY;

    hoverFrame = requestAnimationFrame(() => {
        hoverFrame = 0;

        // Keep the node while the pointer is on its overlay chip.
        if (hovered) {
            const rect = hovered.getBoundingClientRect();

            if (x >= rect.left && x <= rect.right && y >= rect.top - CHIP_OFFSET && y <= rect.bottom) {
                return;
            }
        }

        const chip = document.elementFromPoint(x, y)?.closest?.("[data-slot=builder-overlay-chip]");
        const candidates = nodesAt(x, y);
        const deepest = chip
            ? chip.__node
            : candidates.reduce((current, node) => !current || depth(node) > depth(current) ? node : current, null);

        if (!deepest) {
            clearHover();
            return;
        }

        if (deepest === hovered) {
            return;
        }

        clearHover();
        hovered = deepest;
        hovered.dataset.hover = "true";
        scheduleSync();
    });
}

function clearHover() {
    if (!hovered) {
        return;
    }

    delete hovered.dataset.hover;
    hovered = null;
    scheduleSync();
}

function nodesAt(x, y) {
    return Array.from(document.querySelectorAll(NODE_SELECTOR)).filter((node) => {
        const rect = node.getBoundingClientRect();

        return rect.width > 0 && rect.height > 0 &&
            x >= rect.left && x <= rect.right && y >= rect.top && y <= rect.bottom;
    });
}

function depth(node) {
    let distance = 0;

    for (let parent = node.parentElement; parent; parent = parent.parentElement) {
        if (parent.hasAttribute("data-node-id")) {
            distance++;
        }
    }

    return distance;
}

/* ------------------------------------------------------------------------------------------- */
/* Keyboard: Delete, undo/redo and Escape. Typing in a field wins.                              */
/* ------------------------------------------------------------------------------------------- */

function shortcuts(event, dotNet, root) {
    const element = event.target instanceof Element ? event.target : null;

    if (element && element.closest("input, textarea, select, [contenteditable=true]")) {
        return;
    }

    if (element && !root.contains(element) && element !== document.body) {
        return;
    }

    const invoke = (name) => {
        Promise.resolve(dotNet.invokeMethodAsync(name)).catch(() => { });
    };

    const mod = event.ctrlKey || event.metaKey;
    const key = (event.key || "").toLowerCase();

    if (mod && key === "z") {
        event.preventDefault();
        invoke(event.shiftKey ? "RedoShortcut" : "UndoShortcut");
        return;
    }

    if (mod && key === "y") {
        event.preventDefault();
        invoke("RedoShortcut");
        return;
    }

    if (event.key === "Delete" || event.key === "Backspace") {
        event.preventDefault();
        invoke("DeleteSelected");
        return;
    }

    if (event.key === "Escape") {
        invoke("ClearSelection");
    }
}

/* ------------------------------------------------------------------------------------------- */
/* Palette drag: a small threshold separates a click (add) from a drag (insert at the target).   */
/* ------------------------------------------------------------------------------------------- */

function beginPaletteDrag(dotNet, item, downEvent) {
    const startX = downEvent.clientX;
    const startY = downEvent.clientY;

    const cleanup = () => {
        window.removeEventListener("pointermove", onMove);
        window.removeEventListener("pointerup", cleanup);
        window.removeEventListener("pointercancel", cleanup);
    };

    const onMove = (event) => {
        if (Math.hypot(event.clientX - startX, event.clientY - startY) < PALETTE_THRESHOLD) {
            return;
        }

        cleanup();
        suppressNextClick(item);
        start(dotNet, {
            kind: "insert",
            id: item.dataset.paletteSlug,
            node: null,
            title: item.dataset.blockTitle || "Add",
        }, event);
    };

    window.addEventListener("pointermove", onMove);
    window.addEventListener("pointerup", cleanup);
    window.addEventListener("pointercancel", cleanup);
}

function suppressNextClick(element) {
    const handler = (event) => {
        event.preventDefault();
        event.stopPropagation();
        element.removeEventListener("click", handler, true);
    };

    element.addEventListener("click", handler, true);
    setTimeout(() => element.removeEventListener("click", handler, true), 1000);
}

/* ------------------------------------------------------------------------------------------- */
/* Drag session                                                                                 */
/* ------------------------------------------------------------------------------------------- */

function start(dotNet, source, downEvent) {
    const ghost = document.createElement("div");
    ghost.dataset.slot = "builder-ghost";
    ghost.className =
        "pointer-events-none fixed top-0 left-0 z-[9999] rounded-full bg-primary px-2.5 py-1 " +
        "text-xs font-medium text-primary-foreground shadow-lg";
    ghost.textContent = source.title;
    document.body.appendChild(ghost);

    if (source.node) {
        source.node.dataset.dragSource = "true";
    }

    document.body.classList.add("cursor-grabbing", "select-none");

    let target = null;
    let cancelled = false;

    const mark = (next) => {
        if (target?.indicator === next?.indicator && target?.marker === next?.marker) {
            target = next;
            return;
        }

        clearMark(target);

        if (next?.indicator) {
            next.indicator.dataset.drop = next.marker;
        }

        target = next;
    };

    const clearMark = (marked) => {
        if (marked?.indicator) {
            delete marked.indicator.dataset.drop;
        }
    };

    const onMove = (event) => {
        ghost.style.left = `${event.clientX + 14}px`;
        ghost.style.top = `${event.clientY + 14}px`;

        if (!ghost.isConnected) {
            return;
        }

        mark(findTarget(event.clientX, event.clientY, source.node));
        autoScroll(event.clientY);
    };

    const onUp = () => {
        const drop = target;
        stop();
        ghost.remove();

        if (cancelled || !drop) {
            return;
        }

        const call = source.kind === "insert"
            ? dotNet.invokeMethodAsync("AddNode", source.id, drop.parentId, drop.index)
            : dotNet.invokeMethodAsync("DropNode", source.id, drop.parentId, drop.index);

        Promise.resolve(call).catch((error) => console.error("shadcn builder: the drop was rejected", error));
    };

    const onKey = (event) => {
        if (event.key !== "Escape") {
            return;
        }

        cancelled = true;
        clearMark(target);
        target = null;
    };

    const stop = () => {
        window.removeEventListener("pointermove", onMove);
        window.removeEventListener("pointerup", onUp);
        window.removeEventListener("pointercancel", onUp);
        window.removeEventListener("keydown", onKey);
        clearMark(target);

        if (source.node) {
            delete source.node.dataset.dragSource;
        }

        document.body.classList.remove("cursor-grabbing", "select-none");
    };

    window.addEventListener("pointermove", onMove);
    window.addEventListener("pointerup", onUp);
    window.addEventListener("pointercancel", onUp);
    window.addEventListener("keydown", onKey);

    onMove(downEvent);
}

function findTarget(x, y, dragged) {
    const candidates = nodesAt(x, y).filter((node) => !dragged || (node !== dragged && !dragged.contains(node)));
    const root = document.querySelector('[data-drop-parent="root"]');

    if (!root) {
        return null;
    }

    if (candidates.length === 0) {
        // A pointer at the very edge can miss every rect by a pixel (and auto-scroll moves the page
        // between events); fall back to what is painted under the pointer.
        const hovered = document.elementFromPoint(x, y)?.closest?.(NODE_SELECTOR);

        if (hovered && hovered !== dragged && !dragged?.contains(hovered)) {
            return resolve(hovered.parentElement.closest("[data-drop-parent]"), x, y);
        }

        // Dropped past the last node: append to the page instead of jumping to the top.
        const siblings = Array.from(root.children).filter((child) => child.hasAttribute("data-node-id"));

        return { parentId: null, index: siblings.length, indicator: root, marker: "target" };
    }

    const deepest = candidates.reduce((current, node) => depth(node) > depth(current) ? node : current);

    if (deepest.dataset.children === "true") {
        const list = deepest.querySelector("[data-slot=builder-node-body] [data-drop-parent]");

        if (list) {
            return resolve(list, x, y);
        }
    }

    const container = deepest.parentElement?.closest("[data-drop-parent]");

    return container ? resolve(container, x, y) : null;
}

function resolve(list, x, y) {
    const raw = list.dataset.dropParent;
    const parentId = !raw || raw === "root" ? null : raw;

    const siblings = Array.from(list.children).filter((child) => child.hasAttribute("data-node-id"));

    if (siblings.length === 0) {
        return { parentId, index: 0, indicator: list, marker: "target" };
    }

    let best = null;
    let bestDistance = Number.POSITIVE_INFINITY;

    for (const sibling of siblings) {
        const rect = sibling.getBoundingClientRect();
        const dx = Math.max(rect.left - x, 0, x - rect.right);
        const dy = Math.max(rect.top - y, 0, y - rect.bottom);
        const distance = dx * dx + dy * dy;

        if (distance < bestDistance) {
            bestDistance = distance;
            best = sibling;
        }
    }

    const rect = best.getBoundingClientRect();
    const after = y > rect.top + rect.height / 2;

    return {
        parentId,
        index: siblings.indexOf(best) + (after ? 1 : 0),
        indicator: best,
        marker: after ? "after" : "before",
    };
}

function autoScroll(y) {
    const stage = document.querySelector("[data-slot=builder-stage]");

    if (!stage) {
        return;
    }

    const rect = stage.getBoundingClientRect();

    if (y < rect.top + 56) {
        stage.scrollTop -= 16;
    } else if (y > rect.bottom - 56) {
        stage.scrollTop += 16;
    }
}
