// Textarea auto-grow and focus helpers for <PromptInput>.
//
// The composer deliberately keeps file input in Blazor (`InputFile`): drag/drop and the picker are
// native, so this module only owns the two things CSS cannot do reliably - measuring
// `scrollHeight` for the auto-growing textarea and moving focus into it when the frame is clicked.
//
// Every export is safe to call before the node exists and with a missing module (prerender, a
// disconnected circuit): the component swallows the interop failure and the markup stays usable.

// `textarea -> { maxHeight, resize, observer }`; a WeakMap so a removed composer is not retained.
const bound = new WeakMap();

function measure(textarea, maxHeight) {
  // The height must collapse before reading `scrollHeight`, otherwise the box only grows.
  textarea.style.height = "auto";

  const limit = typeof maxHeight === "number" && maxHeight > 0 ? maxHeight : 0;
  const height = limit > 0 ? Math.min(textarea.scrollHeight, limit) : textarea.scrollHeight;

  textarea.style.height = `${height}px`;
  textarea.style.overflowY = limit > 0 && textarea.scrollHeight > limit ? "auto" : "hidden";
}

/**
 * Re-measures one textarea. Called by the component after every render that changed the value.
 * @param {HTMLTextAreaElement | null} textarea
 * @param {number} maxHeight - the tallest the box may grow to, in pixels (0 = unlimited).
 */
export function promptInputResize(textarea, maxHeight) {
  if (!textarea) {
    return;
  }

  const entry = bound.get(textarea);
  if (entry) {
    entry.maxHeight = maxHeight;
  }

  measure(textarea, maxHeight);
}

/**
 * Binds the auto-grow behaviour: an `input` listener plus a `ResizeObserver` on the node, so a
 * width change (a responsive layout, a sidebar toggle) re-measures a wrapped value as well.
 * @param {HTMLTextAreaElement | null} textarea
 * @param {number} maxHeight
 */
export function promptInputBind(textarea, maxHeight) {
  if (!textarea) {
    return;
  }

  const existing = bound.get(textarea);
  if (existing) {
    promptInputResize(textarea, maxHeight);
    return;
  }

  const entry = { maxHeight, observer: null, resize: null };
  entry.resize = () => measure(textarea, entry.maxHeight);
  textarea.addEventListener("input", entry.resize);

  if (typeof ResizeObserver === "function") {
    entry.observer = new ResizeObserver(entry.resize);
    entry.observer.observe(textarea);
  }

  bound.set(textarea, entry);
  entry.resize();
}

/**
 * Disconnects the listener and the observer of a textarea that is leaving the render tree.
 * @param {HTMLTextAreaElement | null} textarea
 */
export function promptInputUnbind(textarea) {
  const entry = textarea ? bound.get(textarea) : null;
  if (!entry) {
    return;
  }

  textarea.removeEventListener("input", entry.resize);
  entry.observer?.disconnect();
  bound.delete(textarea);
}

/**
 * Moves focus into the composer (a click on the frame, or the imperative `FocusAsync`).
 * @param {HTMLElement | null} element
 */
export function promptInputFocus(element) {
  element?.focus?.();
}
