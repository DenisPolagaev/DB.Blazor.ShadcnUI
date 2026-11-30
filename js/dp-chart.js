// Recharts' ResponsiveContainer equivalent: report a chart container's content-box size to .NET so
// the chart can redraw in the measured box instead of staying in a fixed viewBox. The same module
// positions a cartesian chart's HTML tooltip next to the pointer.
//
// The module is deliberately tiny and self-contained. It owns one ResizeObserver per container,
// coalesces reports to two decimals, and never throws into Blazor when the circuit is gone.

const entries = new WeakMap();

/**
 * Chart tooltip placement (the port of Recharts' TooltipBoundingBox):
 * - the category axis is fixed at the active band (`--chart-tooltip-left` for a horizontal
 *   layout, `--chart-tooltip-top` for a vertical one);
 * - the value axis follows the pointer (or the plot center for a `defaultIndex` tooltip);
 * - the box is offset by 10 px and flipped to the other side of the pointer when it would leave
 *   the plot rectangle.
 * The chart binds this once; the tooltip element only exists while a category is active.
 */
const tooltipRoots = new WeakMap();

function chartPercent(style, name, fallback) {
  const value = Number.parseFloat(style.getPropertyValue(name));
  return Number.isFinite(value) ? value / 100 : fallback;
}

/**
 * The plot rectangle as fractions of the layer box. The `--chart-plot-*` variables are written by
 * the chart's own markup, so they only change when the chart re-renders (a `style` mutation, which
 * the observer below catches) — not on the pointer frames that ask for them.
 */
function plotRatios(entry, layer) {
  if (entry.plotRatios && entry.plotLayer === layer) {
    return entry.plotRatios;
  }

  const style = getComputedStyle(layer);
  entry.plotLayer = layer;
  entry.plotRatios = {
    left: chartPercent(style, "--chart-plot-left", 0),
    top: chartPercent(style, "--chart-plot-top", 0),
    right: chartPercent(style, "--chart-plot-right", 1),
    bottom: chartPercent(style, "--chart-plot-bottom", 1),
  };
  return entry.plotRatios;
}

function placeChartTooltip(entry) {
  const anchor = entry.root.querySelector('[data-slot="chart-tooltip-anchor"]');
  if (!anchor) {
    return;
  }

  const host = anchor.querySelector('[data-slot="chart-tooltip"]');
  const layer = anchor.parentElement;
  if (!host || !layer) {
    // No active category (or the tooltip box has not rendered): the anchor must not keep the
    // previous placement visible, or the next hover would flash the box at the old spot.
    anchor.style.visibility = "hidden";
    return;
  }

  const layerRect = layer.getBoundingClientRect();
  const width = layerRect.width;
  const height = layerRect.height;
  const tooltipWidth = host.offsetWidth;
  const tooltipHeight = host.offsetHeight;
  if (!(width > 0) || !(height > 0) || !(tooltipWidth > 0) || !(tooltipHeight > 0)) {
    anchor.style.visibility = "hidden";
    return;
  }

  const hostStyle = getComputedStyle(host);
  const vertical = host.getAttribute("data-layout") === "vertical";
  const band = Number.parseFloat(
    hostStyle.getPropertyValue(vertical ? "--chart-tooltip-top" : "--chart-tooltip-left"),
  );

  const plot = plotRatios(entry, layer);
  const plotLeft = width * plot.left;
  const plotTop = height * plot.top;
  const plotRight = width * plot.right;
  const plotBottom = height * plot.bottom;

  const pointerX = entry.hasPointer ? entry.clientX - layerRect.left : (plotLeft + plotRight) / 2;
  const pointerY = entry.hasPointer ? entry.clientY - layerRect.top : (plotTop + plotBottom) / 2;
  const x = vertical ? pointerX : width * (Number.isFinite(band) ? band / 100 : 0.5);
  const y = vertical ? height * (Number.isFinite(band) ? band / 100 : 0.5) : pointerY;

  const offset = 10;

  const left = x + offset + tooltipWidth > plotRight
    ? Math.max(x - tooltipWidth - offset, plotLeft)
    : Math.max(x + offset, plotLeft);
  const top = y + offset + tooltipHeight > plotBottom
    ? Math.max(y - tooltipHeight - offset, plotTop)
    : Math.max(y + offset, plotTop);

  anchor.style.transform = `translate(${Math.round(left)}px, ${Math.round(top)}px)`;
  anchor.style.visibility = "visible";
}

/**
 * Binds the pointer-driven placement of a cartesian chart's tooltip. Safe to call repeatedly for
 * the same root; `unbindChartTooltip` releases the listeners and the mutation observer.
 */
export function bindChartTooltip(root) {
  if (!root || tooltipRoots.has(root)) {
    return;
  }

  const entry = {
    root,
    clientX: 0,
    clientY: 0,
    hasPointer: false,
    frame: 0,
    plotLayer: null,
    plotRatios: null,
    schedule() {
      if (entry.frame) {
        return;
      }
      entry.frame = requestAnimationFrame(() => {
        entry.frame = 0;
        placeChartTooltip(entry);
      });
    },
  };

  entry.onMove = (event) => {
    entry.clientX = event.clientX;
    entry.clientY = event.clientY;
    entry.hasPointer = true;
    entry.schedule();
  };
  entry.onLeave = () => {
    entry.hasPointer = false;
    entry.schedule();
  };

  root.addEventListener("pointermove", entry.onMove);
  root.addEventListener("pointerleave", entry.onLeave);

  entry.observer = new MutationObserver((records) => {
    for (const record of records) {
      const target = record.target;
      // The transform/visibility written by placeChartTooltip must not re-trigger placement, but a
      // tooltip box that Blazor just inserted or removed inside the anchor must.
      if (
        record.type === "attributes" &&
        target instanceof Element &&
        target.getAttribute("data-slot") === "chart-tooltip-anchor"
      ) {
        continue;
      }
      // A re-render can rewrite the plot variables (`--chart-plot-*`): re-read them next frame.
      if (record.attributeName === "style") {
        entry.plotRatios = null;
      }
      entry.schedule();
      break;
    }
  });
  entry.observer.observe(root, {
    childList: true,
    subtree: true,
    characterData: true,
    attributes: true,
    attributeFilter: ["style"],
  });

  if (typeof ResizeObserver !== "undefined") {
    entry.resizeObserver = new ResizeObserver(() => entry.schedule());
    entry.resizeObserver.observe(root);
  }

  tooltipRoots.set(root, entry);
  entry.schedule();
}

/** Releases the tooltip placement binding for a chart container. */
export function unbindChartTooltip(root) {
  const entry = root && tooltipRoots.get(root);
  if (!entry) {
    return;
  }

  root.removeEventListener("pointermove", entry.onMove);
  root.removeEventListener("pointerleave", entry.onLeave);
  entry.observer?.disconnect();
  entry.resizeObserver?.disconnect();
  if (entry.frame) {
    cancelAnimationFrame(entry.frame);
  }
  tooltipRoots.delete(root);
}

function report(entry, width, height) {
  if (!(width > 0) || !(height > 0) || !Number.isFinite(width) || !Number.isFinite(height)) {
    return;
  }

  const roundedWidth = Math.round(width * 100) / 100;
  const roundedHeight = Math.round(height * 100) / 100;
  if (entry.width === roundedWidth && entry.height === roundedHeight) {
    return;
  }

  entry.width = roundedWidth;
  entry.height = roundedHeight;
  entry.dotnet
    .invokeMethodAsync("OnChartResize", roundedWidth, roundedHeight)
    .catch(() => {
      // A disconnected circuit: the last measured box stays in effect.
    });
}

/**
 * Observes a chart container and calls `OnChartResize(width, height)` on the supplied .NET object.
 * Calling it again for the same element re-binds the reference and reports the current size.
 */
export function observeChartResize(element, dotnet) {
  if (!element || !dotnet) {
    return;
  }

  const existing = entries.get(element);
  if (existing) {
    existing.dotnet = dotnet;
    const rect = element.getBoundingClientRect();
    report(existing, rect.width, rect.height);
    return;
  }

  const entry = {
    dotnet,
    width: 0,
    height: 0,
    observer: null,
  };
  entries.set(element, entry);

  if (typeof ResizeObserver !== "undefined") {
    entry.observer = new ResizeObserver((records) => {
      const record = records[records.length - 1];
      if (!record) {
        return;
      }

      const box = record.contentRect ?? record.borderBoxSize?.[0];
      if (!box) {
        return;
      }

      report(entry, box.width, box.height);
    });
    entry.observer.observe(element);
  }

  const rect = element.getBoundingClientRect();
  report(entry, rect.width, rect.height);
}

/** Stops observing a container; safe to call more than once. */
export function unobserveChartResize(element) {
  const entry = entries.get(element);
  if (!entry) {
    return;
  }

  entry.observer?.disconnect();
  entries.delete(element);
}
