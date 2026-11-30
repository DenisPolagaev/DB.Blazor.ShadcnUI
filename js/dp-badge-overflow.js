// DB.Blazor.ShadcnUI — the badge overflow behaviour.
//
// DiceUI's BadgeOverflow measures its badges in the browser and renders only the ones that fit.
// Blazor cannot do that during server rendering, so the port splits the work:
//   - the component renders at most `Max` badges and the `+N` counter itself, which keeps the
//     server-rendered markup (and the no-JS page) correct;
//   - this module measures the row and hides the badges that no longer fit in a narrow container,
//     keeps the counter in sync and rewrites the full item list into `title`/`aria-label`.
//
// Contract (called from BadgeOverflow.razor):
//   bindBadgeOverflow(root, dotnet)
//   unbindBadgeOverflow(root)
//
// The module never touches Blazor's render tree: it only toggles `hidden` on the rendered badges,
// edits/creates the count element and writes the accessible name. Every function tolerates a
// missing root, a prerendered page and a zero-width container.

const COUNT_SLOT = "badge-overflow-count";
const TOTAL_ATTRIBUTE = "data-badge-overflow-total";
const ITEMS_ATTRIBUTE = "data-badge-overflow-items";
const COUNT_CLASSES =
  "inline-flex h-5 w-fit shrink-0 items-center justify-center rounded-4xl border border-transparent bg-muted px-2 text-xs font-medium text-muted-foreground";

// One state object per root element. WeakMap so an unmounted root is collectable even if the host
// forgets to call unbindBadgeOverflow.
const bindings = new WeakMap();

function readNumber(value, fallback) {
  const number = typeof value === "number" ? value : Number.parseFloat(value);
  return Number.isFinite(number) ? number : fallback;
}

/** The rendered badge elements: every child except the counter. */
function readItems(root) {
  return Array.from(root.children || []).filter(
    (child) => child.getAttribute("data-slot") !== COUNT_SLOT,
  );
}

/** The total item count the server rendered; never less than the badges present in the DOM. */
function readTotal(root, items) {
  const total = Number.parseInt(root.getAttribute(TOTAL_ATTRIBUTE) ?? "", 10);
  return Number.isFinite(total) && total >= items.length ? total : items.length;
}

/** The full label list the component serialized, used to rebuild title/aria-label. */
function readLabels(root) {
  const raw = root.getAttribute(ITEMS_ATTRIBUTE);
  if (!raw) {
    return [];
  }
  try {
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed.map((value) => String(value)) : [];
  } catch {
    return [];
  }
}

function writeAccessibleName(root) {
  const labels = readLabels(root);
  if (labels.length === 0) {
    return;
  }
  const text = labels.join(", ");
  root.setAttribute("title", text);
  root.setAttribute("aria-label", text);
}

/** Returns the counter element, creating it when the server did not render one. */
function ensureCount(root, state) {
  if (state.count && state.count.isConnected) {
    return state.count;
  }

  let count = Array.from(root.children || []).find(
    (child) => child.getAttribute("data-slot") === COUNT_SLOT,
  );
  if (!count) {
    count = root.ownerDocument.createElement("span");
    count.setAttribute("data-slot", COUNT_SLOT);
    count.className = COUNT_CLASSES;
    root.appendChild(count);
  }

  state.count = count;
  return count;
}

/** Measures the row and hides the badges that do not fit; runs on every resize. */
function layout(state) {
  const { root } = state;
  if (state.disposed || !root.isConnected) {
    return;
  }

  const items = readItems(root);
  state.items = items;
  const total = readTotal(root, items);

  const view = root.ownerDocument?.defaultView;
  const style = view?.getComputedStyle ? view.getComputedStyle(root) : null;
  const gap = style ? readNumber(style.columnGap || style.gap, 0) : 0;
  const padding = style
    ? readNumber(style.paddingLeft, 0) + readNumber(style.paddingRight, 0)
    : 0;
  const available = root.clientWidth - padding;

  const count = state.count && state.count.isConnected ? state.count : null;

  let used = 0;
  let visible = 0;
  for (let index = 0; index < items.length; index += 1) {
    const width = items[index].offsetWidth;
    // Hidden badges still need the counter next to them, so reserve its width from the point
    // where the row is already truncated.
    const more = total - (index + 1) > 0;
    const reserve = more && count ? count.offsetWidth + gap : 0;
    const next = visible === 0 ? width : used + gap + width;
    if (available > 0 && next + reserve > available) {
      break;
    }
    used = next;
    visible += 1;
  }

  const hidden = Math.max(0, total - visible);
  for (let index = 0; index < items.length; index += 1) {
    items[index].hidden = index >= visible;
  }

  if (hidden > 0) {
    const element = ensureCount(root, state);
    element.hidden = false;
    element.textContent = `+${hidden}`;
  } else if (state.count) {
    state.count.hidden = true;
    state.count.textContent = "";
  }

  writeAccessibleName(root);
}

/** Coalesces layout passes on requestAnimationFrame (falling back to a direct call). */
function schedule(state) {
  if (state.disposed || state.frame) {
    return;
  }

  const view = state.root.ownerDocument?.defaultView;
  if (!view || typeof view.requestAnimationFrame !== "function") {
    layout(state);
    return;
  }

  state.frame = view.requestAnimationFrame(() => {
    state.frame = 0;
    layout(state);
  });
}

/**
 * Binds the overflow measurement to a root element. Re-binding the same root is a no-op apart from
 * a fresh layout, so a rerender can call it unconditionally.
 */
export function bindBadgeOverflow(root, dotnet) {
  if (!root || typeof root.getAttribute !== "function") {
    return;
  }

  const existing = bindings.get(root);
  if (existing) {
    existing.dotnet = dotnet ?? existing.dotnet;
    schedule(existing);
    return;
  }

  const state = {
    root,
    dotnet: dotnet ?? null,
    count: null,
    items: [],
    observer: null,
    frame: 0,
    disposed: false,
  };

  bindings.set(root, state);

  const view = root.ownerDocument?.defaultView;
  if (view && typeof view.ResizeObserver === "function") {
    state.observer = new view.ResizeObserver(() => schedule(state));
    state.observer.observe(root);
  }

  schedule(state);
}

/** Stops observing a root that is leaving the render tree. */
export function unbindBadgeOverflow(root) {
  const state = root ? bindings.get(root) : null;
  if (!state) {
    return;
  }

  bindings.delete(root);
  state.disposed = true;
  state.observer?.disconnect();
  state.observer = null;

  if (state.frame) {
    const view = state.root.ownerDocument?.defaultView;
    if (view && typeof view.cancelAnimationFrame === "function") {
      view.cancelAnimationFrame(state.frame);
    }
    state.frame = 0;
  }
}
