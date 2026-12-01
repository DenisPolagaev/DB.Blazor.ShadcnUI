// DB.Blazor.ShadcnUI — textarea selection/undo bridge for the MarkdownEditor.
//
// The component owns the Markdown model; this module only owns what a textarea exposes to the
// browser: the selection range and the native undo stack. `applyValue` replaces the whole value
// through `document.execCommand("insertText")`, so a toolbar command becomes one undoable step
// instead of a value assignment that wipes the history.
//
// A toolbar button steals focus before Blazor runs the click handler, and some browsers collapse
// the textarea selection on blur. The `select`/`keyup`/`mouseup`/`blur` listeners therefore remember
// the last real range, and `getSelection` falls back to it when the live range is collapsed. The
// module has no global namespace and no dependency: it is an ES module.
//
// All functions are safe to call with a missing or detached element: a component that was disposed
// mid-command must not throw.

const bindings = new WeakMap();

function inputOf(root) {
  if (!root) {
    return null;
  }

  if (typeof root.matches === "function" && root.matches('[data-slot="markdown-editor-input"]')) {
    return root;
  }

  return root.querySelector?.('[data-slot="markdown-editor-input"]') ?? null;
}

function exec(command, value) {
  try {
    return document.execCommand(command, false, value);
  } catch {
    return false;
  }
}

function stateOf(root) {
  let state = bindings.get(root);
  if (!state) {
    state = { range: null, bound: false };
    bindings.set(root, state);
  }

  return state;
}

function liveRange(input) {
  return [input.selectionStart ?? 0, input.selectionEnd ?? 0];
}

function remember(root) {
  const input = inputOf(root);
  if (!input) {
    return;
  }

  stateOf(root).range = liveRange(input);
}

/**
 * Binds the selection listeners once per textarea. Idempotent.
 *
 * @param {HTMLElement} root The `[data-slot="markdown-editor"]` element.
 * @returns {boolean} True when the textarea exists.
 */
export function bindEditor(root) {
  const input = inputOf(root);
  if (!input) {
    return false;
  }

  const state = stateOf(root);
  if (state.bound) {
    return true;
  }

  state.bound = true;
  state.range = liveRange(input);

  const track = () => remember(root);
  input.addEventListener("select", track);
  input.addEventListener("keyup", track);
  input.addEventListener("mouseup", track);
  input.addEventListener("blur", track);

  return true;
}

/**
 * Focuses the Markdown source textarea without scrolling the page.
 *
 * @param {HTMLElement} root The editor root.
 */
export function focusEditor(root) {
  const input = inputOf(root);
  if (!input) {
    return;
  }

  try {
    input.focus({ preventScroll: true });
  } catch {
    input.focus();
  }
}

/**
 * Reads the current selection range, falling back to the last remembered range when the button
 * click collapsed it.
 *
 * @param {HTMLElement} root The editor root.
 * @returns {number[] | null} `[start, end]`, or `null` when the textarea is not rendered.
 */
export function getSelection(root) {
  const input = inputOf(root);
  if (!input) {
    return null;
  }

  const state = stateOf(root);
  const live = liveRange(input);
  const active = typeof document !== "undefined" && document.activeElement === input;

  if (!active && live[0] === live[1] && state.range && state.range[0] !== state.range[1]) {
    return [state.range[0], state.range[1]];
  }

  return live;
}

/**
 * Restores a selection range and focuses the textarea.
 *
 * @param {HTMLElement} root The editor root.
 * @param {number} start The selection start.
 * @param {number} end The selection end.
 */
export function setSelection(root, start, end) {
  const input = inputOf(root);
  if (!input) {
    return;
  }

  focusEditor(root);

  const length = input.value.length;
  const from = Math.max(0, Math.min(Number(start) || 0, length));
  const to = Math.max(0, Math.min(Number(end) || 0, length));

  try {
    input.setSelectionRange(Math.min(from, to), Math.max(from, to));
  } catch {
    /* a hidden textarea cannot hold a selection */
  }

  stateOf(root).range = liveRange(input);
}

/**
 * Returns the textarea value (used after the native undo/redo commands).
 *
 * @param {HTMLElement} root The editor root.
 * @returns {string | null} The value, or `null` when the textarea is not rendered.
 */
export function getValue(root) {
  const input = inputOf(root);
  return input ? input.value : null;
}

/**
 * Replaces the complete value as one undoable edit and restores the caret.
 *
 * @param {HTMLElement} root The editor root.
 * @param {string} text The new Markdown source.
 * @param {number} selectionStart The caret/anchor start in `text`.
 * @param {number} selectionEnd The caret/anchor end in `text`.
 * @returns {boolean} True when the browser applied the edit through its undo stack.
 */
export function applyValue(root, text, selectionStart, selectionEnd) {
  const input = inputOf(root);
  if (!input) {
    return false;
  }

  const next = typeof text === "string" ? text : "";
  focusEditor(root);

  try {
    input.setSelectionRange(0, input.value.length);
  } catch {
    return false;
  }

  const applied = next.length > 0 ? exec("insertText", next) : exec("delete");
  if (!applied) {
    // `delete`/`insertText` can be unavailable in an embedded browser; the component then rewrites
    // the value itself, which is correct but resets the undo stack.
    input.value = next;
  }

  const length = next.length;
  const from = Math.max(0, Math.min(Number(selectionStart) || 0, length));
  const to = Math.max(0, Math.min(Number(selectionEnd) || 0, length));

  try {
    input.setSelectionRange(Math.min(from, to), Math.max(from, to));
  } catch {
    /* best-effort */
  }

  stateOf(root).range = liveRange(input);
  return applied;
}

/**
 * Runs the browser's native undo on the textarea.
 *
 * @param {HTMLElement} root The editor root.
 * @returns {string | null} The value after the command, or `null` when it did not run.
 */
export function undo(root) {
  const input = inputOf(root);
  if (!input) {
    return null;
  }

  focusEditor(root);
  return exec("undo") ? input.value : null;
}

/**
 * Runs the browser's native redo on the textarea.
 *
 * @param {HTMLElement} root The editor root.
 * @returns {string | null} The value after the command, or `null` when it did not run.
 */
export function redo(root) {
  const input = inputOf(root);
  if (!input) {
    return null;
  }

  focusEditor(root);
  return exec("redo") ? input.value : null;
}
