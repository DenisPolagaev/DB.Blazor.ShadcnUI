// DB.Blazor.ShadcnUI — trigger ARIA adoption.
//
// A trigger component renders a renderless wrapper (`<span class="contents">`) and the consumer
// passes the real control — a `<button>`, a link, an input — as `ChildContent`. The wrapper owns
// the state, but it keeps it in `data-a11y-*` attributes instead of ARIA: `display: contents` gives
// it no box and no accessibility role, so `aria-expanded` on the wrapper is invalid markup (axe
// reports `aria-expanded` is not allowed on a generic element) and assistive technology announces
// the child, which knows nothing about the state. This module maps every `data-a11y-*` onto the
// matching `aria-*` of the first focusable descendant — the control the user actually focuses — and
// keeps the mapping in sync with a `MutationObserver`, because Blazor re-renders the wrapper on
// every open/close. The server markup therefore never carries widget ARIA, so it is valid before
// the first interop call and without JavaScript at all.
//
// When the consumer rendered plain text instead of a control, the wrapper itself becomes the
// button (`role`, `tabindex`, Enter/Space) and carries the ARIA, which is the only element there is.
//
// No namespace, no dependency: imported as an ES module, one instance per runtime.

const FOCUSABLE =
  "button, a[href], [role='button'], input, select, textarea, [tabindex]:not([tabindex='-1'])";

// The wrapper's state attribute -> the ARIA attribute the adopted control has to carry. The wrapper
// is the source of truth: it is what Blazor re-renders, and it stays readable in the DOM.
const ARIA_MAP = [
  ["data-a11y-haspopup", "aria-haspopup"],
  ["data-a11y-expanded", "aria-expanded"],
  ["data-a11y-controls", "aria-controls"],
  ["data-a11y-disabled", "aria-disabled"],
  ["data-a11y-describedby", "aria-describedby"],
];

// The state a trigger mirrors onto its control as data attributes (the presets style them). `id` is
// deliberately absent: the wrapper's id is the component's `TriggerId` and copying it would
// duplicate an id in the document.
const MIRRORED_DATA_ATTRIBUTES = ["data-state", "data-disabled"];

// What the observer watches: every wrapper attribute the mapping reads, so a re-render is picked up.
const OBSERVED_ATTRIBUTES = [...ARIA_MAP.map(([dataName]) => dataName), ...MIRRORED_DATA_ATTRIBUTES];

const bindings = new WeakMap();

/** The first focusable descendant of the wrapper, or null when it renders only content. */
function firstFocusable(host) {
  for (const candidate of host.querySelectorAll(FOCUSABLE)) {
    if (!candidate.hasAttribute("inert")) {
      return candidate;
    }
  }
  return null;
}

/** Writes one attribute without producing a mutation record when nothing changed. */
function setAttributeIfChanged(element, name, value) {
  if (value === null) {
    if (element.hasAttribute(name)) {
      element.removeAttribute(name);
    }
    return;
  }

  if (element.getAttribute(name) !== value) {
    element.setAttribute(name, value);
  }
}

/** Enter/Space on a wrapper that had to become the button itself. */
function activateOnKey(event) {
  if (event.key !== "Enter" && event.key !== " " && event.key !== "Spacebar") {
    return;
  }

  // Space would scroll the page and Enter would submit an enclosing form; the wrapper's own
  // Blazor click handler is what opens the panel.
  event.preventDefault();
  event.currentTarget.click();
}

/**
 * Records the wrapper's own value before the fallback overwrites or removes it, so a wrapper that
 * later gains a real control gets its original attributes back instead of ours. The fallback is the
 * one case where the module owns the wrapper's widget ARIA — it is the button then.
 */
function setHostAria(binding, name, value) {
  if (!binding.hostAria.has(name)) {
    binding.hostAria.set(name, binding.host.getAttribute(name));
  }

  setAttributeIfChanged(binding.host, name, value);
}

function restoreHostAria(binding) {
  for (const [name, value] of binding.hostAria) {
    setAttributeIfChanged(binding.host, name, value);
  }

  binding.hostAria.clear();
}

function applyFallback(binding) {
  if (binding.fallback) {
    return;
  }

  binding.fallback = true;
  binding.savedRole = binding.host.getAttribute("role");
  binding.savedTabIndex = binding.host.getAttribute("tabindex");
  binding.host.setAttribute("role", "button");
  binding.host.setAttribute("tabindex", "0");
  binding.host.addEventListener("keydown", binding.onKeyDown);
}

/** Undoes the fallback: the wrapper's own role/tabindex and ARIA come back, ours go. */
function clearFallback(binding) {
  if (!binding.fallback) {
    return;
  }

  binding.fallback = false;
  setAttributeIfChanged(binding.host, "role", binding.savedRole);
  setAttributeIfChanged(binding.host, "tabindex", binding.savedTabIndex);
  binding.host.removeEventListener("keydown", binding.onKeyDown);
  restoreHostAria(binding);
}

/** Re-resolves the focusable child and maps the wrapper's state onto it. */
function sync(binding) {
  const child = firstFocusable(binding.host);

  if (!child) {
    // Nothing to focus: the wrapper has to carry the role, the keyboard behaviour and the ARIA.
    binding.child = null;
    applyFallback(binding);
    for (const [dataName, ariaName] of ARIA_MAP) {
      setHostAria(binding, ariaName, binding.host.getAttribute(dataName));
    }
    return;
  }

  clearFallback(binding);
  binding.child = child;

  for (const [dataName, ariaName] of ARIA_MAP) {
    setAttributeIfChanged(child, ariaName, binding.host.getAttribute(dataName));
  }

  for (const name of MIRRORED_DATA_ATTRIBUTES) {
    setAttributeIfChanged(child, name, binding.host.getAttribute(name));
  }
}

/**
 * Adopts the wrapper's `data-a11y-*` state on its first focusable descendant and starts observing
 * the wrapper. `host` is the `ElementReference` of the trigger's wrapper element.
 */
export function adoptTrigger(host) {
  if (!host) {
    return;
  }

  let binding = bindings.get(host);
  if (!binding) {
    binding = {
      host,
      child: null,
      fallback: false,
      // The wrapper ARIA this module wrote in the fallback, with the value it replaced.
      hostAria: new Map(),
      savedRole: null,
      savedTabIndex: null,
      observer: null,
      onKeyDown: activateOnKey,
    };
    bindings.set(host, binding);

    if (typeof MutationObserver !== "undefined") {
      binding.observer = new MutationObserver(() => sync(binding));
      binding.observer.observe(host, {
        attributes: true,
        attributeFilter: OBSERVED_ATTRIBUTES,
        childList: true,
        subtree: true,
      });
    }
  }

  sync(binding);
}

/**
 * Disconnects the observer of a wrapper that is going away and removes the fallback it applied:
 * the `role`/`tabindex`/keyboard behaviour and the ARIA the mapping put on the wrapper.
 * Safe on an unbound wrapper.
 */
export function releaseTrigger(host) {
  const binding = host ? bindings.get(host) : null;
  if (!binding) {
    return;
  }

  binding.observer?.disconnect();
  clearFallback(binding);
  bindings.delete(host);
}

/**
 * The adopted control's viewport rectangle as `[left, top, right, bottom]`, or null. A
 * `display: contents` wrapper has no box, so keyboard-opened panels measure the child instead.
 */
export function triggerRect(host) {
  const binding = host ? bindings.get(host) : null;
  const target = binding?.child ?? host;
  if (!target?.getBoundingClientRect) {
    return null;
  }

  const rect = target.getBoundingClientRect();
  return [rect.left, rect.top, rect.right, rect.bottom];
}
