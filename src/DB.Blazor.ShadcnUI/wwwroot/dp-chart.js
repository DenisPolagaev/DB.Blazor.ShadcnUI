// Recharts' ResponsiveContainer equivalent: report a chart container's content-box size to .NET so
// the chart can redraw in the measured box instead of staying in a fixed viewBox.
//
// The module is deliberately tiny and self-contained. It owns one ResizeObserver per container,
// coalesces reports to two decimals, and never throws into Blazor when the circuit is gone.

const entries = new WeakMap();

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
