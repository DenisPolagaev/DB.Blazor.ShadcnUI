// DB.Blazor.ShadcnUI — trigger ARIA adoption.
//
// A trigger component renders a renderless wrapper (`<span class="contents">`) and the consumer
// passes the real control — a `<button>`, a link, an input — as `ChildContent`. The wrapper owns
// the state (`aria-expanded`, `aria-controls`, `data-state`…), but `display: contents` gives it no
// box and no accessibility role: assistive technology announces the child, which knows nothing
// about the state. This module copies the state onto the first focusable descendant so the control
// the user actually focuses is the one that carries the ARIA state, and keeps the copy in sync
// with a `MutationObserver` because Blazor re-renders the wrapper on every open/close.
//
// When the consumer rendered plain text instead of a control, the wrapper itself becomes the
// button (`role`, `tabindex`, Enter/Space), which is the only focusable element there is.
//
// No namespace, no dependency: imported as an ES module, one instance per runtime.

const FOCUSABLE =
  "button, a[href], [role='button'], input, select, textarea, [tabindex]:not([tabindex='-1'])";

// The state a trigger owns. `id` is deliberately absent: the wrapper's id is the component's
// `TriggerId` and copying it would duplicate an id in the document.
const STATE_ATTRIBUTES = [
  "aria-haspopup",
  "aria-expanded",
  "aria-controls",
  "aria-disabled",
  "aria-describedby",
  "data-state",
  "data-disabled",
];

// The attributes that must not stay on a generic `display: contents` wrapper: axe reports
// `aria-expanded`/`aria-haspopup`/`aria-controls` on an element without a widget role, and the
// wrapper is not in the accessibility tree anyway. They live on the adopted control only.
const HOST_ONLY_ATTRIBUTES = [
  "aria-haspopup",
  "aria-expanded",
  "aria-controls",
  "aria-disabled",
  "aria-describedby",
];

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

/**
 * Copies one attribute without producing a mutation record when nothing changed: the observer
 * below also sees the child, so an unconditional `setAttribute` would re-trigger itself forever.
 */
function copyAttribute(source, target, name) {
  const value = source.getAttribute(name);
  if (value === null) {
    if (target.hasAttribute(name)) {
      target.removeAttribute(name);
    }
    return;
  }

  if (target.getAttribute(name) !== value) {
    target.setAttribute(name, value);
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

function applyFallback(binding) {
  if (binding.fallback) {
    return;
  }

  binding.fallback = true;
  binding.host.setAttribute("role", "button");
  binding.host.setAttribute("tabindex", "0");
  binding.host.addEventListener("keydown", binding.onKeyDown);
}

function clearFallback(binding) {
  if (!binding.fallback) {
    return;
  }

  binding.fallback = false;
  binding.host.removeAttribute("role");
  binding.host.removeAttribute("tabindex");
  binding.host.removeEventListener("keydown", binding.onKeyDown);
}

/** Re-resolves the focusable child and copies the wrapper's state onto it. */
function sync(binding) {
  const child = firstFocusable(binding.host);
  if (!child) {
    // Nothing to focus: the wrapper has to carry the role and the keyboard behaviour instead.
    binding.child = null;
    applyFallback(binding);
    return;
  }

  clearFallback(binding);
  binding.child = child;
  for (const name of STATE_ATTRIBUTES) {
    copyAttribute(binding.host, child, name);
  }

  // Removing the wrapper attributes is our own mutation: disconnect the observer for the write so
  // it cannot interpret the removal as a new state and copy the missing value back onto the child.
  const observer = binding.observer;
  observer?.disconnect();
  for (const name of HOST_ONLY_ATTRIBUTES) {
    binding.host.removeAttribute(name);
  }

  if (observer) {
    observer.observe(binding.host, {
      attributes: true,
      attributeFilter: STATE_ATTRIBUTES,
      childList: true,
      subtree: true,
    });
  }
}

/**
 * Adopts the wrapper's ARIA state on its first focusable descendant and starts observing the
 * wrapper. `host` is the `ElementReference` of the trigger's wrapper element.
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
      observer: null,
      onKeyDown: activateOnKey,
    };
    bindings.set(host, binding);

    if (typeof MutationObserver !== "undefined") {
      binding.observer = new MutationObserver(() => sync(binding));
      binding.observer.observe(host, {
        attributes: true,
        attributeFilter: STATE_ATTRIBUTES,
        childList: true,
        subtree: true,
      });
    }
  }

  sync(binding);
}

/** Disconnects the observer of a wrapper that is going away. Safe on an unbound wrapper. */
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
