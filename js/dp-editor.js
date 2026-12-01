// DB.Blazor.ShadcnUI — contenteditable engine for the RichTextEditor.
//
// `document.execCommand` still ships in every browser the toolkit supports, so it performs the text
// formatting, the link/image insertion and undo/redo; the table commands execCommand never covered
// (add/delete row, add/delete column, delete table) are manual DOM edits. This module is the only
// owner of the DOM below `[data-slot="rich-text-content"]`: .NET sends a command and receives the
// resulting HTML, and the user's typing is reported as one debounced callback instead of one
// round-trip per keystroke.
//
// The selection is saved on every `selectionchange` inside the editor and restored before a command
// runs, so pressing a toolbar button (which moves focus to the button in some browsers) does not
// lose the caret. Paste is converted to plain text unless the host opts out.
//
// `bindEditor` is idempotent — it updates the options of an existing binding instead of adding a
// second set of listeners — and `unbindEditor` removes every listener. There is no global namespace
// and no dependency: the file is an ES module.

const bindings = new WeakMap();

const CONTENT_SELECTOR = '[data-slot="rich-text-content"]';
const NOTIFY_DELAY = 250;
const BLOCK_TAGS = new Set(["p", "div", "h1", "h2", "h3", "h4", "blockquote", "pre"]);

function contentOf(root) {
  return root?.querySelector?.(CONTENT_SELECTOR) ?? null;
}

// A contenteditable that the user emptied still contains "<br>" (or "<p><br></p>"); the bound value
// should be the empty string, not markup that a consumer would have to strip.
function readHtml(root) {
  const content = contentOf(root);
  if (!content) {
    return "";
  }

  if (content.textContent.trim() === "" && !content.querySelector("img,table,hr,iframe")) {
    return "";
  }

  return content.innerHTML;
}

function isEditable(content) {
  if (!content) {
    return false;
  }

  return String(content.getAttribute("contenteditable")).toLowerCase() !== "false";
}

function selectionOf(root) {
  const content = contentOf(root);
  const selection = typeof document.getSelection === "function" ? document.getSelection() : null;
  if (!content || !selection || selection.rangeCount === 0) {
    return null;
  }

  const range = selection.getRangeAt(0);
  const node = range.commonAncestorContainer;
  return node === content || content.contains(node) ? range : null;
}

function saveRange(root) {
  const binding = bindings.get(root);
  if (!binding) {
    return;
  }

  const range = selectionOf(root);
  if (range) {
    binding.range = range.cloneRange();
  }
}

function placeCaretAtEnd(content) {
  const range = document.createRange();
  range.selectNodeContents(content);
  range.collapse(false);
  const selection = document.getSelection();
  selection?.removeAllRanges();
  selection?.addRange(range);
  return range;
}

function restoreRange(root) {
  const binding = bindings.get(root);
  const content = contentOf(root);
  if (!content) {
    return;
  }

  try {
    content.focus({ preventScroll: true });
  } catch {
    content.focus();
  }

  const selection = typeof document.getSelection === "function" ? document.getSelection() : null;
  if (!selection) {
    return;
  }

  const saved = binding?.range;
  if (saved && content.contains(saved.commonAncestorContainer)) {
    selection.removeAllRanges();
    selection.addRange(saved);
    return;
  }

  if (selectionOf(root)) {
    return;
  }

  if (binding) {
    binding.range = placeCaretAtEnd(content);
  }
}

function invoke(dotnet, method, ...args) {
  try {
    const result = dotnet?.invokeMethodAsync?.(method, ...args);
    // The circuit may be gone by the time a keystroke lands; that is not an error worth surfacing.
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break typing */
  }
}

function notifyContent(root) {
  const binding = bindings.get(root);
  if (!binding?.dotnet) {
    return;
  }

  const html = readHtml(root);
  if (html === binding.lastSent) {
    return;
  }

  binding.lastSent = html;
  invoke(binding.dotnet, "OnContentChangedAsync", html);
}

function scheduleNotify(root) {
  const binding = bindings.get(root);
  if (!binding?.dotnet) {
    return;
  }

  if (binding.timer) {
    clearTimeout(binding.timer);
  }

  binding.timer = setTimeout(() => {
    binding.timer = null;
    notifyContent(root);
  }, NOTIFY_DELAY);
}

function flushNotify(root) {
  const binding = bindings.get(root);
  if (!binding) {
    return;
  }

  if (binding.timer) {
    clearTimeout(binding.timer);
    binding.timer = null;
  }

  notifyContent(root);
}

function queryState(command) {
  try {
    return document.queryCommandState(command) === true;
  } catch {
    return false;
  }
}

function closestElement(root, selector) {
  const range = selectionOf(root) ?? bindings.get(root)?.range ?? null;
  if (!range) {
    return null;
  }

  let node = range.startContainer;
  if (node.nodeType === 3) {
    node = node.parentElement;
  }

  const element = node?.closest?.(selector) ?? null;
  const content = contentOf(root);
  return element && content && content.contains(element) ? element : null;
}

function formatsOf(root) {
  const active = [];

  if (queryState("bold")) {
    active.push("bold");
  }

  if (queryState("italic")) {
    active.push("italic");
  }

  if (queryState("underline")) {
    active.push("underline");
  }

  if (queryState("strikeThrough")) {
    active.push("strike");
  }

  if (queryState("insertUnorderedList")) {
    active.push("unorderedList");
  }

  if (queryState("insertOrderedList")) {
    active.push("orderedList");
  }

  if (closestElement(root, "h1")) {
    active.push("h1");
  }

  if (closestElement(root, "h2")) {
    active.push("h2");
  }

  if (closestElement(root, "blockquote")) {
    active.push("blockquote");
  }

  if (closestElement(root, "pre")) {
    active.push("code");
  }

  if (closestElement(root, "a")) {
    active.push("link");
  }

  return active.join(",");
}

function updateState(root) {
  const binding = bindings.get(root);
  if (!binding?.dotnet || !selectionOf(root)) {
    return;
  }

  const formats = formatsOf(root);
  if (formats === binding.formats) {
    return;
  }

  binding.formats = formats;
  invoke(binding.dotnet, "OnSelectionChangedAsync", formats);
}

function handlePaste(root, event) {
  const binding = bindings.get(root);
  const content = contentOf(root);
  if (!binding?.pasteAsPlainText || !content || !isEditable(content)) {
    return;
  }

  if (!content.contains(event.target)) {
    return;
  }

  const clipboard = event.clipboardData ?? (typeof window !== "undefined" ? window.clipboardData : null);
  const text = clipboard?.getData?.("text/plain") ?? "";
  if (!text) {
    return;
  }

  event.preventDefault();
  restoreRange(root);

  let inserted = false;
  try {
    inserted = document.execCommand("insertText", false, text);
  } catch {
    inserted = false;
  }

  if (!inserted) {
    insertHtmlAtRange(root, escapeHtml(text).replace(/\r?\n/g, "<br>"));
  }

  flushNotify(root);
}

function escapeHtml(value) {
  return String(value)
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

function normalizeUrl(value) {
  const text = String(value ?? "").trim();
  if (!text) {
    return null;
  }

  if (/^javascript:/i.test(text) || /^vbscript:/i.test(text)) {
    return null;
  }

  if (
    /^(https?:|mailto:|tel:)/i.test(text) ||
    /^data:image\//i.test(text) ||
    text.startsWith("/") ||
    text.startsWith("#")
  ) {
    return text;
  }

  if (text.includes(".") && !/\s/.test(text)) {
    return `https://${text}`;
  }

  return null;
}

function escapeAttribute(value) {
  return escapeHtml(value);
}

function insertHtmlAtRange(root, html) {
  const range = selectionOf(root);
  if (!range) {
    return;
  }

  const template = document.createElement("template");
  template.innerHTML = html;
  const fragment = template.content;
  const last = fragment.lastChild;

  range.deleteContents();
  range.insertNode(fragment);

  if (last) {
    const after = document.createRange();
    after.setStartAfter(last);
    after.collapse(true);
    const selection = document.getSelection();
    selection?.removeAllRanges();
    selection?.addRange(after);
  }
}

function focusNode(node, collapseToEnd) {
  if (!node) {
    return;
  }

  const range = document.createRange();
  range.selectNodeContents(node);
  range.collapse(collapseToEnd);
  const selection = document.getSelection();
  selection?.removeAllRanges();
  selection?.addRange(range);
}

function tableHtml(rows, cols) {
  const header = [];
  for (let column = 0; column < cols; column++) {
    header.push("<th><br></th>");
  }

  const body = [];
  for (let row = 0; row < rows; row++) {
    const cells = [];
    for (let column = 0; column < cols; column++) {
      cells.push("<td><br></td>");
    }

    body.push(`<tr>${cells.join("")}</tr>`);
  }

  return `<table><thead><tr>${header.join("")}</tr></thead><tbody>${body.join("")}</tbody></table><p><br></p>`;
}

function clearFormatting(root) {
  const range = selectionOf(root);
  const content = contentOf(root);
  if (!range || !content) {
    return;
  }

  if (range.collapsed) {
    const block = closestElement(root, "h1,h2,h3,blockquote,pre");
    if (block && BLOCK_TAGS.has(block.tagName.toLowerCase())) {
      const paragraph = document.createElement("p");
      paragraph.innerHTML = block.innerHTML;
      block.replaceWith(paragraph);
      focusNode(paragraph, true);
    }

    return;
  }

  const fragment = range.extractContents();
  for (const node of Array.from(fragment.querySelectorAll("b,strong,i,em,u,s,strike,font,mark"))) {
    node.replaceWith(...node.childNodes);
  }

  range.insertNode(fragment);
  focusNode(fragment, true);
}

/**
 * Binds the editor root. Repeated calls update the existing binding (options, DotNet reference)
 * without adding a second set of listeners.
 *
 * @param {HTMLElement} root The `[data-slot="rich-text-editor"]` element.
 * @param {object} dotnet The `DotNetObjectReference` of the component.
 * @param {object} [options] `{ html, placeholder, pasteAsPlainText, readOnly, disabled }`.
 * @returns {boolean} True when the root is a valid editor.
 */
export function bindEditor(root, dotnet, options = {}) {
  if (!root) {
    return false;
  }

  let binding = bindings.get(root);
  if (!binding) {
    binding = {
      dotnet: null,
      range: null,
      formats: null,
      lastSent: null,
      timer: null,
      pasteAsPlainText: true,
      initialized: false,
    };

    binding.onInput = () => scheduleNotify(root);
    binding.onFocusOut = () => flushNotify(root);
    binding.onPaste = (event) => handlePaste(root, event);
    binding.onSelectionChange = () => {
      if (!selectionOf(root)) {
        return;
      }

      saveRange(root);
      updateState(root);
    };

    bindings.set(root, binding);
    root.addEventListener("input", binding.onInput);
    root.addEventListener("focusout", binding.onFocusOut);
    root.addEventListener("paste", binding.onPaste);
    document.addEventListener("selectionchange", binding.onSelectionChange);
  }

  binding.dotnet = dotnet ?? binding.dotnet;
  binding.pasteAsPlainText = options.pasteAsPlainText !== false;

  const content = contentOf(root);
  if (content) {
    content.setAttribute("contenteditable", options.disabled || options.readOnly ? "false" : "true");

    // The initial HTML is applied exactly once. Afterwards .NET owns external updates through
    // `setEditorHtml` (a blind re-apply on every re-bind would clobber a keystroke still waiting in
    // the debounce window).
    if (!binding.initialized) {
      if (typeof options.html === "string") {
        content.innerHTML = options.html;
      }

      binding.initialized = true;
      binding.lastSent = content.innerHTML;
    }
  }

  return true;
}

/**
 * Removes every listener added by {@link bindEditor}; safe to call twice.
 *
 * @param {HTMLElement} root The editor root.
 */
export function unbindEditor(root) {
  const binding = bindings.get(root);
  if (!binding) {
    return;
  }

  if (binding.timer) {
    clearTimeout(binding.timer);
  }

  root.removeEventListener("input", binding.onInput);
  root.removeEventListener("focusout", binding.onFocusOut);
  root.removeEventListener("paste", binding.onPaste);
  if (typeof document.removeEventListener === "function") {
    document.removeEventListener("selectionchange", binding.onSelectionChange);
  }

  bindings.delete(root);
}

/**
 * Runs a `document.execCommand` command on the saved selection.
 *
 * @param {HTMLElement} root The editor root.
 * @param {string} command The execCommand name (`bold`, `formatBlock`, `createLink`, `undo`, …).
 * @param {string|null} [value] The command argument, e.g. `<h1>` for `formatBlock`.
 * @returns {string} The resulting editor HTML.
 */
export function execEditor(root, command, value) {
  const content = contentOf(root);
  if (!content || !isEditable(content)) {
    return readHtml(root);
  }

  restoreRange(root);

  let argument = value === null || value === undefined ? null : String(value);
  if (command === "createLink") {
    argument = normalizeUrl(argument);
    if (!argument) {
      return readHtml(root);
    }
  }

  if (command === "formatBlock" && argument) {
    const tag = argument.replace(/[<>]/g, "").trim().toLowerCase() || "p";
    // Clicking "H1" while already inside an H1 removes the block (the toggle the toolbar promises).
    argument = tag !== "p" && closestElement(root, tag) ? "<p>" : `<${tag}>`;
  }

  let executed = false;
  try {
    executed = document.execCommand(command, false, argument);
  } catch {
    executed = false;
  }

  if (!executed && command === "removeFormat") {
    clearFormatting(root);
  }

  saveRange(root);
  updateState(root);
  return readHtml(root);
}

/**
 * Returns the current HTML of the editor content.
 *
 * @param {HTMLElement} root The editor root.
 * @returns {string} The normalized HTML (empty when the editor only holds a placeholder break).
 */
export function getEditorHtml(root) {
  return readHtml(root);
}

/**
 * Replaces the editor content without touching the `.NET` value directly.
 *
 * @param {HTMLElement} root The editor root.
 * @param {string|null} html The new HTML.
 */
export function setEditorHtml(root, html) {
  const content = contentOf(root);
  if (!content) {
    return;
  }

  content.innerHTML = typeof html === "string" ? html : "";

  const binding = bindings.get(root);
  if (binding) {
    binding.range = null;
    binding.formats = null;
    binding.lastSent = content.innerHTML;
  }
}

/**
 * Focuses the editor and restores the saved caret (or puts it at the end).
 *
 * @param {HTMLElement} root The editor root.
 */
export function focusEditor(root) {
  const content = contentOf(root);
  if (!content) {
    return;
  }

  restoreRange(root);
}

/**
 * Source-mode entry point: flushes a pending edit and returns the HTML the textarea should show.
 *
 * @param {HTMLElement} root The editor root.
 * @returns {string} The current HTML.
 */
export function startSource(root) {
  flushNotify(root);
  return readHtml(root);
}

/**
 * Source-mode exit point: writes the textarea HTML back into the content and focuses it.
 *
 * @param {HTMLElement} root The editor root.
 * @param {string|null} html The HTML typed in the source textarea.
 */
export function applySource(root, html) {
  setEditorHtml(root, html);

  const content = contentOf(root);
  if (content) {
    try {
      content.focus({ preventScroll: true });
    } catch {
      content.focus();
    }

    placeCaretAtEnd(content);
  }
}

/**
 * Inserts a `rows × cols` table (with a header row) at the caret.
 *
 * @param {HTMLElement} root The editor root.
 * @param {number} [rows] Body rows, `3` by default.
 * @param {number} [cols] Columns, `3` by default.
 * @returns {string} The resulting HTML.
 */
export function insertTable(root, rows = 3, cols = 3) {
  const content = contentOf(root);
  if (!content || !isEditable(content)) {
    return readHtml(root);
  }

  const safeRows = Math.min(Math.max(Number(rows) || 3, 1), 20);
  const safeCols = Math.min(Math.max(Number(cols) || 3, 1), 20);
  const html = tableHtml(safeRows, safeCols);

  restoreRange(root);

  let inserted = false;
  try {
    inserted = document.execCommand("insertHTML", false, html);
  } catch {
    inserted = false;
  }

  if (!inserted) {
    insertHtmlAtRange(root, html);
  }

  saveRange(root);
  updateState(root);
  return readHtml(root);
}

/**
 * The manual table commands execCommand does not provide.
 *
 * @param {HTMLElement} root The editor root.
 * @param {"addRowBefore"|"addRowAfter"|"deleteRow"|"addColumnBefore"|"addColumnAfter"|"deleteColumn"|"deleteTable"} operation
 * @returns {string} The resulting HTML.
 */
export function tableOperation(root, operation) {
  const content = contentOf(root);
  if (!content || !isEditable(content)) {
    return readHtml(root);
  }

  restoreRange(root);

  const cell = closestElement(root, "td,th");
  const table = cell?.closest?.("table") ?? null;
  if (!cell || !table) {
    // Outside a table the "add" commands create one, so a toolbar click is never a silent no-op.
    return operation === "addRowAfter" || operation === "addColumnAfter"
      ? insertTable(root)
      : readHtml(root);
  }

  const row = cell.parentElement;
  if (!row) {
    return readHtml(root);
  }

  switch (operation) {
    case "addRowBefore":
    case "addRowAfter": {
      const index = row.rowIndex + (operation === "addRowAfter" ? 1 : 0);
      const created = table.insertRow(index);
      const cells = Math.max(row.cells.length, 1);
      for (let column = 0; column < cells; column++) {
        created.insertCell(column).innerHTML = "<br>";
      }

      focusNode(created.cells[0], true);
      break;
    }

    case "deleteRow":
      if (table.rows.length > 1) {
        table.deleteRow(row.rowIndex);
      }

      break;

    case "addColumnBefore":
    case "addColumnAfter": {
      const index = cell.cellIndex + (operation === "addColumnAfter" ? 1 : 0);
      for (const tableRow of Array.from(table.rows)) {
        const position = Math.min(index, tableRow.cells.length);
        tableRow.insertCell(position).innerHTML = "<br>";
      }

      const targetRow = cell.parentElement;
      focusNode(targetRow?.cells?.[Math.min(index, (targetRow?.cells?.length ?? 1) - 1)] ?? null, true);
      break;
    }

    case "deleteColumn": {
      const index = cell.cellIndex;
      const width = table.rows[0]?.cells.length ?? 0;
      if (width > 1) {
        for (const tableRow of Array.from(table.rows)) {
          tableRow.deleteCell(index);
        }
      } else {
        table.remove();
        focusNode(content, true);
      }

      break;
    }

    case "deleteTable":
      table.remove();
      focusNode(content, true);
      break;

    default:
      break;
  }

  saveRange(root);
  updateState(root);
  return readHtml(root);
}

/**
 * Inserts an image by URL (the URL is validated before it reaches the DOM).
 *
 * @param {HTMLElement} root The editor root.
 * @param {string|null} url An http(s), data:image or relative URL.
 * @returns {string} The resulting HTML.
 */
export function insertImage(root, url) {
  const content = contentOf(root);
  const src = normalizeUrl(url);
  if (!content || !src || !isEditable(content)) {
    return readHtml(root);
  }

  restoreRange(root);

  const html = `<img src="${escapeAttribute(src)}" alt="" />`;
  let inserted = false;
  try {
    inserted = document.execCommand("insertHTML", false, html);
  } catch {
    inserted = false;
  }

  if (!inserted) {
    insertHtmlAtRange(root, html);
  }

  saveRange(root);
  return readHtml(root);
}
