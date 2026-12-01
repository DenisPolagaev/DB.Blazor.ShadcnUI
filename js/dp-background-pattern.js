// DB.Blazor.ShadcnUI — pointer highlight for the BackgroundPattern interactive grid.
//
// Magic UI's `InteractiveGridPattern` stores the hovered square in React state, which re-renders a
// 24x24 grid of `<rect>` elements on every pointer move. The port keeps the same DOM and CSS, but
// hit-tests the pointer against the SVG here and flips a single `data-active` attribute, so Blazor
// never re-renders while the pointer moves.
//
// No global namespace, no dependency: an ES module.

const bindings = new WeakMap();

function activeIndex(event, columns, rows, bounds) {
  if (!bounds.width || !bounds.height) {
    return -1;
  }

  const column = Math.floor(((event.clientX - bounds.left) / bounds.width) * columns);
  const row = Math.floor(((event.clientY - bounds.top) / bounds.height) * rows);
  if (column < 0 || row < 0 || column >= columns || row >= rows) {
    return -1;
  }

  return (row * columns) + column;
}

function highlight(state, index) {
  if (state.active === index) {
    return;
  }

  const previous = state.active >= 0 ? state.squares[state.active] : null;
  if (previous) {
    previous.removeAttribute("data-active");
  }

  state.active = index;
  const next = index >= 0 ? state.squares[index] : null;
  if (next) {
    next.setAttribute("data-active", "true");
  }
}

/**
 * Binds the pointer highlight of an interactive grid. Calling it twice for the same SVG is a no-op.
 *
 * @param {SVGSVGElement} svg The `[data-slot='background-pattern-interactive']` element.
 */
export function bindInteractiveGrid(svg) {
  if (!svg || bindings.has(svg)) {
    return;
  }

  const state = {
    svg,
    active: -1,
    squares: Array.from(svg.querySelectorAll("[data-grid-index]")),
  };

  const columns = () => Math.max(1, Number(svg.dataset.columns) || 24);
  const rows = () => Math.max(1, Number(svg.dataset.rows) || 24);

  const onMove = (event) => {
    const bounds = svg.getBoundingClientRect();
    highlight(state, activeIndex(event, columns(), rows(), bounds));
  };

  const onLeave = () => highlight(state, -1);

  svg.addEventListener("pointermove", onMove);
  svg.addEventListener("pointerdown", onMove);
  svg.addEventListener("pointerleave", onLeave);
  svg.addEventListener("pointercancel", onLeave);

  state.remove = () => {
    svg.removeEventListener("pointermove", onMove);
    svg.removeEventListener("pointerdown", onMove);
    svg.removeEventListener("pointerleave", onLeave);
    svg.removeEventListener("pointercancel", onLeave);
  };

  bindings.set(svg, state);
}

/**
 * Removes the pointer listeners and clears the highlight; safe for an unbound grid.
 *
 * @param {SVGSVGElement} svg The interactive grid.
 */
export function unbindInteractiveGrid(svg) {
  const state = svg ? bindings.get(svg) : null;
  if (!state) {
    return;
  }

  state.remove?.();
  highlight(state, -1);
  bindings.delete(svg);
}
