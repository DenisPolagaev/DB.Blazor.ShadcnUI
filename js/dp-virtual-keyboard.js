// DB.Blazor.ShadcnUI — caret-aware edits for the virtual keyboard.
//
// The keyboard is a Blazor component: it owns the value, the modifier state and the key grid. This
// module is only the browser half of "insert at the caret", because a Blazor event handler cannot
// read `selectionStart`/`selectionEnd` from an arbitrary `<input>`/`<textarea>`.
//
// Contract (called from `Components/VirtualKeyboard/VirtualKeyboard.razor.cs`):
//   insertText(target, text)      -> { value, caret }
//   deleteBackward(target)        -> { value, caret }
//   clear(target)                 -> { value, caret }
//   moveCaret(target, direction)  -> { value, caret }   direction: left|right|start|end
//   moveCaretBy(target, offset)   -> { value, caret }
//   focusKey(root, index)         -> focuses [data-vk-index="index"]
//   attachPanel(root, target)     -> reserves space for the floating panel and reveals the target
//   detachPanel(root)             -> restores the space reserved by attachPanel
//
// Every edit writes through the native value setter, restores the caret and dispatches a bubbling
// `input` event, so a consumer's `@bind-Value` on the target updates exactly as if the user typed.

function resolve(target) {
  if (!target) {
    return null;
  }

  if (typeof target === "string") {
    return document.getElementById(target);
  }

  return target instanceof Element ? target : null;
}

function selection(input) {
  let start = null;
  let end = null;

  try {
    start = input.selectionStart;
    end = input.selectionEnd;
  } catch {
    // `number`/`date` inputs reject selection APIs; the caret falls back to the end.
  }

  if (start == null || end == null) {
    start = end = input.value.length;
  }

  return { start, end };
}

function result(input, caret) {
  return { value: input.value, caret };
}

function setValue(input, value, caret) {
  const prototype =
    input.tagName === "TEXTAREA" ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
  const descriptor = Object.getOwnPropertyDescriptor(prototype, "value");

  if (descriptor && descriptor.set) {
    descriptor.set.call(input, value);
  } else {
    input.value = value;
  }

  try {
    input.setSelectionRange(caret, caret);
  } catch {
    // Types without a selection still receive the value change.
  }

  input.dispatchEvent(new Event("input", { bubbles: true }));
}

/** Inserts `text` at the current selection. */
export function insertText(target, text) {
  const input = resolve(target);
  if (!input) {
    return null;
  }

  const range = selection(input);
  const value = input.value.slice(0, range.start) + text + input.value.slice(range.end);
  if (input.maxLength > 0 && value.length > input.maxLength) {
    return result(input, range.start);
  }

  const caret = range.start + text.length;
  setValue(input, value, caret);
  return result(input, caret);
}

/** Deletes the selection, or one character before a collapsed caret. */
export function deleteBackward(target) {
  const input = resolve(target);
  if (!input) {
    return null;
  }

  const range = selection(input);
  if (range.start === range.end && range.start === 0) {
    return result(input, 0);
  }

  const start = range.start === range.end ? range.start - 1 : range.start;
  const value = input.value.slice(0, start) + input.value.slice(range.end);
  setValue(input, value, start);
  return result(input, start);
}

/** Empties the target. */
export function clear(target) {
  const input = resolve(target);
  if (!input) {
    return null;
  }

  setValue(input, "", 0);
  return result(input, 0);
}

/** Moves the caret to a logical position. */
export function moveCaret(target, direction) {
  const input = resolve(target);
  if (!input) {
    return null;
  }

  const range = selection(input);
  const length = input.value.length;
  let caret;

  switch (direction) {
    case "start":
      caret = 0;
      break;
    case "end":
      caret = length;
      break;
    case "left":
      caret = Math.max(0, range.start === range.end ? range.start - 1 : range.start);
      break;
    case "right":
      caret = Math.min(length, range.start === range.end ? range.end + 1 : range.end);
      break;
    default:
      caret = range.start;
      break;
  }

  try {
    input.setSelectionRange(caret, caret);
  } catch {
    // See setValue: every caller still gets a caret to keep the model in sync.
  }

  return result(input, caret);
}

/** Moves the caret by `offset` characters (negative moves left). */
export function moveCaretBy(target, offset) {
  const input = resolve(target);
  if (!input) {
    return null;
  }

  const range = selection(input);
  const caret = Math.max(0, Math.min(input.value.length, range.start + (offset || 0)));

  try {
    input.setSelectionRange(caret, caret);
  } catch {
    // See setValue.
  }

  return result(input, caret);
}

/** Focuses the key at `index` so arrow-key navigation can move the real DOM focus. */
export function focusKey(root, index) {
  const key = root?.querySelector?.(`[data-vk-index="${index}"]`);
  key?.focus?.({ preventScroll: true });
}

/**
 * Scrolls the target input out from under the floating panel. The panel is pinned to the bottom of
 * the viewport, so a target that sits behind it cannot be clicked; centring the target keeps it
 * visible while the keyboard is open. No-op when the target is already clear of the panel.
 */
export function revealTarget(root, target) {
  const input = resolve(target);
  const panel = root?.querySelector?.('[data-slot="virtual-keyboard-panel"]');

  if (!input || !panel) {
    return;
  }

  const panelRect = panel.getBoundingClientRect();
  const inputRect = input.getBoundingClientRect();
  const obscured = inputRect.bottom > panelRect.top && inputRect.top < panelRect.bottom;

  if (obscured) {
    input.scrollIntoView({ block: "center", inline: "nearest", behavior: "auto" });
  }
}

// The floating panel overlays the page, so the last rows of a scrolled document would sit behind
// it. `attachPanel` pads the body by the panel height while a floating keyboard is open (the
// "bottom sheet" pattern), which both exposes the covered content and lets `revealTarget` scroll.
const padded = new WeakSet();
let paddingBase = null;
let paddingCount = 0;

/** Reserves room for the floating panel and reveals `target` if the panel covers it. */
export function attachPanel(root, target) {
  const panel = root?.querySelector?.('[data-slot="virtual-keyboard-panel"]');

  if (!panel || padded.has(root)) {
    return;
  }

  if (paddingCount === 0) {
    paddingBase = document.body.style.paddingBottom;
  }

  paddingCount += 1;
  padded.add(root);
  document.body.style.paddingBottom = `${panel.getBoundingClientRect().height}px`;

  revealTarget(root, target);
}

/** Restores the page padding once the floating panel closes or unmounts. */
export function detachPanel(root) {
  if (!padded.delete(root)) {
    return;
  }

  paddingCount = Math.max(0, paddingCount - 1);

  if (paddingCount === 0) {
    document.body.style.paddingBottom = paddingBase ?? "";
    paddingBase = null;
  }
}
