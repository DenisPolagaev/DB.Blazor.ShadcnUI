// Optional syntax-highlighting bridge for <CodeBlockContent>.
//
// `CodeBlockContent` always renders plain text. This module is the only piece that can replace
// the line contents with highlighted HTML, and it does so only when a provider is connected:
//
//   1. window.DPShadcnCodeBlockHighlighter(code, language) -> { lines: string[] } | null
//   2. or the optional dp-shiki-highlighter.js module (which registers the function above).
//
// If neither is present, nothing changes: the code block stays plain text.

const bound = new WeakMap();
const requested = new WeakMap();
// `pre -> { code, language }`: keyed by the element so a re-render of the same block does not
// queue the node twice, and a node that left the DOM can be dropped instead of retained forever.
const pending = new Map();

async function provider() {
  if (typeof window.DPShadcnCodeBlockHighlighter === "function") {
    return window.DPShadcnCodeBlockHighlighter;
  }
  return null;
}

function key(code, language) {
  return `${language ?? ""}\u0000${code ?? ""}`;
}

/**
 * Highlights the rendered `<pre>` in place. Safe to call on every render: the result is cached by
 * the code/language pair, and all failures leave the plain text untouched.
 */
export async function bindCodeBlockContent(pre, code, language) {
  if (!pre || typeof code !== "string" || !language) {
    return;
  }

  const nextKey = key(code, language);
  if (bound.get(pre) === nextKey) {
    return;
  }

  requested.set(pre, nextKey);
  const highlight = await provider();
  if (!highlight) {
    // A host may load shiki after the first render; keep the node and retry on the ready event.
    if (pre.isConnected && requested.get(pre) === nextKey) {
      pending.set(pre, { code, language });
    }
    return;
  }

  pending.delete(pre);

  try {
    const result = await highlight(code, language);
    if (!pre.isConnected || requested.get(pre) !== nextKey) {
      return;
    }

    const lines = Array.isArray(result) ? result : result?.lines;
    if (!Array.isArray(lines)) {
      return;
    }

    const targets = pre.querySelectorAll("[data-slot='code-block-line-content']");
    for (let index = 0; index < targets.length; index++) {
      const html = lines[index];
      if (typeof html === "string") {
        targets[index].innerHTML = html;
      }
    }
    bound.set(pre, nextKey);
    pre.dataset.highlighted = "true";
  } catch {
    // A missing grammar / failed import is not an error for the component.
  }
}

if (typeof window !== "undefined") {
  window.addEventListener("dp-shadcn-highlighter-ready", () => {
    for (const [pre, item] of Array.from(pending)) {
      pending.delete(pre);
      // The block may have been replaced (a page navigation) while the highlighter was loading.
      if (pre.isConnected) {
        bindCodeBlockContent(pre, item.code, item.language);
      }
    }
  });
}
