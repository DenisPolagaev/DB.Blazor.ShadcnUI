// DB.Blazor.ShadcnUI — the responsive dialog breakpoint bridge.
//
// shadcn/ui's ResponsiveDialog renders the desktop Dialog or the mobile Drawer from a
// `matchMedia` subscription. A Blazor component cannot evaluate media queries while rendering (and
// the prerender has no window at all), so the C# side renders the desktop tree first and this
// module flips it afterwards: one listener per host element calls back into
// `[JSInvokable] OnBreakpointChanged(bool isDesktop)` whenever the viewport crosses the breakpoint.
//
// Contract (called from ResponsiveDialog.razor.cs):
//   bindResponsiveDialog(element, dotnet, { breakpoint })
//   unbindResponsiveDialog(element)
//
// There is no global namespace and no dependency: the file is imported as an ES module. Every
// function tolerates a prerendered page, a missing `matchMedia` (old engine or a bare test runtime)
// and a disconnected circuit: the desktop tree simply stays rendered, which is the server snapshot.

const responsiveDialogBindings = new WeakMap();

const DEFAULT_BREAKPOINT = 768;

/** Reads a positive integer breakpoint, falling back to 768 (upstream's default). */
function normalizeBreakpoint(value) {
  const breakpoint = Number(value);
  return Number.isFinite(breakpoint) && breakpoint > 0 ? Math.floor(breakpoint) : DEFAULT_BREAKPOINT;
}

/** Tells the component which tree to render; a dead circuit is not an error. */
function report(binding, isDesktop) {
  if (!binding || binding.disposed || binding.isDesktop === isDesktop) {
    return;
  }

  binding.isDesktop = isDesktop;
  try {
    const promise = binding.dotnet?.invokeMethodAsync?.("OnBreakpointChanged", isDesktop);
    promise?.catch?.(() => {});
  } catch {
    // The circuit is gone (navigation, prerender hand-off): the markup stays as it is.
  }
}

/** The `matchMedia` query of the mobile side: everything strictly below the breakpoint. */
function mobileQuery(breakpoint) {
  return `(max-width: ${breakpoint - 1}px)`;
}

/**
 * Subscribes to the breakpoint and reports the current side. Safe to call more than once: a
 * previous binding on the same element is released first.
 */
export function bindResponsiveDialog(element, dotnet, options) {
  if (!element) {
    return;
  }

  unbindResponsiveDialog(element);

  const binding = {
    element,
    dotnet,
    breakpoint: normalizeBreakpoint(options?.breakpoint),
    media: null,
    listener: null,
    isDesktop: true,
    disposed: false,
  };
  responsiveDialogBindings.set(element, binding);

  const view = element.ownerDocument?.defaultView ?? (typeof window !== "undefined" ? window : null);
  if (!view?.matchMedia) {
    // No media queries: keep the server's desktop snapshot and report nothing.
    return;
  }

  try {
    binding.media = view.matchMedia(mobileQuery(binding.breakpoint));
  } catch {
    // A runtime that advertises matchMedia but rejects the query: keep the desktop snapshot.
    return;
  }

  binding.listener = () => report(binding, !binding.media.matches);
  if (binding.media.addEventListener) {
    binding.media.addEventListener("change", binding.listener);
  } else if (binding.media.addListener) {
    // Safari < 14 and old WebKit expose the deprecated listener API only.
    binding.media.addListener(binding.listener);
  }

  report(binding, !binding.media.matches);
}

/** Releases the listener. Safe when the element was never bound or `matchMedia` was absent. */
export function unbindResponsiveDialog(element) {
  if (!element) {
    return;
  }

  const binding = responsiveDialogBindings.get(element);
  if (!binding) {
    return;
  }

  responsiveDialogBindings.delete(element);
  binding.disposed = true;
  binding.dotnet = null;

  if (binding.media && binding.listener) {
    if (binding.media.removeEventListener) {
      binding.media.removeEventListener("change", binding.listener);
    } else if (binding.media.removeListener) {
      binding.media.removeListener(binding.listener);
    }
  }

  binding.media = null;
  binding.listener = null;
}
