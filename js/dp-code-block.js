// Optional syntax-highlighting bridge for <CodeBlockContent>.
//
// `CodeBlockContent` always renders plain text. This module is the only piece that can replace
// the line contents with highlighted HTML, and it does so only when a provider is connected:
//
//   1. language="ansi" is coloured by the built-in terminal palette below, without any provider;
//   2. window.DPShadcnCodeBlockHighlighter(code, language) -> { lines: string[] } | null;
//   3. or the optional dp-shiki-highlighter.js module (which registers the function above).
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

function escapeHtml(text) {
  return String(text)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;");
}

const ANSI_BASIC = [
  ["--ansi-black", "#24292f"],
  ["--ansi-red", "#cf222e"],
  ["--ansi-green", "#116329"],
  ["--ansi-yellow", "#953800"],
  ["--ansi-blue", "#0969da"],
  ["--ansi-magenta", "#8250df"],
  ["--ansi-cyan", "#1b7c83"],
  ["--ansi-white", "#6e7781"],
];

const ANSI_BRIGHT = [
  ["--ansi-bright-black", "#57606a"],
  ["--ansi-bright-red", "#a40e26"],
  ["--ansi-bright-green", "#1a7f37"],
  ["--ansi-bright-yellow", "#b35900"],
  ["--ansi-bright-blue", "#0550ae"],
  ["--ansi-bright-magenta", "#6639ba"],
  ["--ansi-bright-cyan", "#0f6e75"],
  ["--ansi-bright-white", "#8c959f"],
];

function paletteColor(index) {
  if (index >= 0 && index < 8) {
    const [name, fallback] = ANSI_BASIC[index];
    return `var(${name}, ${fallback})`;
  }
  if (index >= 8 && index < 16) {
    const [name, fallback] = ANSI_BRIGHT[index - 8];
    return `var(${name}, ${fallback})`;
  }
  if (index >= 16 && index <= 231) {
    const cube = index - 16;
    const levels = [0, 95, 135, 175, 215, 255];
    const red = levels[Math.floor(cube / 36)];
    const green = levels[Math.floor((cube % 36) / 6)];
    const blue = levels[cube % 6];
    return `rgb(${red} ${green} ${blue})`;
  }
  if (index >= 232 && index <= 255) {
    const level = 8 + (index - 232) * 10;
    return `rgb(${level} ${level} ${level})`;
  }
  return null;
}

function ansiState() {
  return { fg: null, bg: null, bold: false, dim: false, italic: false, underline: false, strike: false, inverse: false };
}

function applySgr(state, params) {
  const codes = params.length === 0 ? [0] : params;
  for (let index = 0; index < codes.length; index++) {
    const code = codes[index];
    if (code === 0) {
      Object.assign(state, ansiState());
    } else if (code === 1) {
      state.bold = true;
    } else if (code === 2) {
      state.dim = true;
    } else if (code === 3) {
      state.italic = true;
    } else if (code === 4) {
      state.underline = true;
    } else if (code === 7) {
      state.inverse = true;
    } else if (code === 9) {
      state.strike = true;
    } else if (code === 22) {
      state.bold = false;
      state.dim = false;
    } else if (code === 23) {
      state.italic = false;
    } else if (code === 24) {
      state.underline = false;
    } else if (code === 27) {
      state.inverse = false;
    } else if (code === 29) {
      state.strike = false;
    } else if (code >= 30 && code <= 37) {
      state.fg = paletteColor(code - 30);
    } else if (code === 39) {
      state.fg = null;
    } else if (code >= 40 && code <= 47) {
      state.bg = paletteColor(code - 40);
    } else if (code === 49) {
      state.bg = null;
    } else if (code >= 90 && code <= 97) {
      state.fg = paletteColor(code - 90 + 8);
    } else if (code >= 100 && code <= 107) {
      state.bg = paletteColor(code - 100 + 8);
    } else if (code === 38 || code === 48) {
      const target = code === 38 ? "fg" : "bg";
      const mode = codes[index + 1];
      if (mode === 5) {
        state[target] = paletteColor(codes[index + 2]);
        index += 2;
      } else if (mode === 2) {
        const r = codes[index + 2];
        const g = codes[index + 3];
        const b = codes[index + 4];
        if ([r, g, b].every((value) => Number.isInteger(value))) {
          state[target] = `rgb(${r} ${g} ${b})`;
        }
        index += 4;
      }
    }
  }
}

function ansiStyle(state) {
  const foreground = state.inverse ? state.bg ?? "var(--color-background, #ffffff)" : state.fg;
  const background = state.inverse ? state.fg ?? "var(--color-foreground, #24292f)" : state.bg;
  const declarations = [];
  if (foreground) declarations.push(`color:${foreground}`);
  if (background) declarations.push(`background-color:${background}`);
  if (state.bold) declarations.push("font-weight:600");
  if (state.dim) declarations.push("opacity:.7");
  if (state.italic) declarations.push("font-style:italic");
  const decorations = [];
  if (state.underline) decorations.push("underline");
  if (state.strike) decorations.push("line-through");
  if (decorations.length > 0) declarations.push(`text-decoration:${decorations.join(" ")}`);
  return declarations.join(";");
}

/**
 * Turns ANSI terminal output into one HTML string per line. Colours resolve through
 * `--ansi-*` CSS variables with light-theme defaults, so the block follows the host theme.
 */
export function parseAnsiLines(code) {
  const source = String(code ?? "");
  const lines = [];
  let html = "";
  let text = "";
  const state = ansiState();

  const flushText = () => {
    if (!text) return;
    const escaped = escapeHtml(text);
    const style = ansiStyle(state);
    html += style ? `<span style="${style}">${escaped}</span>` : escaped;
    text = "";
  };

  const flushLine = () => {
    flushText();
    lines.push(html);
    html = "";
  };

  // Strip non-SGR control sequences (OSC title changes, cursor moves) before parsing SGR codes.
  const cleaned = source
    .replace(/\u001b\][^\u0007\u001b]*(?:\u0007|\u001b\\)/g, "")
    .replace(/\u001b\[[0-9;?]*[A-HfJKST]/g, "");

  for (let index = 0; index < cleaned.length; index++) {
    const char = cleaned[index];
    if (char === "\u001b" && cleaned[index + 1] === "[") {
      flushText();
      let end = index + 2;
      while (end < cleaned.length && /[0-9;]/.test(cleaned[end])) end++;
      if (cleaned[end] === "m") {
        const params = cleaned
          .slice(index + 2, end)
          .split(";")
          .filter((part) => part.length > 0)
          .map((part) => Number.parseInt(part, 10))
          .filter((value) => Number.isFinite(value));
        applySgr(state, params);
        index = end;
        continue;
      }
      // Unknown control sequence: drop it instead of leaking escape bytes into the block.
      index = end;
      continue;
    }
    if (char === "\r") {
      continue;
    }
    if (char === "\n") {
      flushLine();
      continue;
    }
    text += char;
  }
  flushLine();

  // `CodeBlockContent` strips one trailing newline before splitting; match the provider contract.
  if (lines.length > 1 && lines[lines.length - 1] === "" && source.endsWith("\n")) {
    lines.pop();
  }
  return lines;
}

function applyHighlightedLines(pre, lines) {
  const targets = pre.querySelectorAll("[data-slot='code-block-line-content']");
  for (let index = 0; index < targets.length; index++) {
    const html = lines[index];
    if (typeof html === "string") {
      targets[index].innerHTML = html;
    }
  }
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

  if (language.trim().toLowerCase() === "ansi") {
    try {
      const lines = parseAnsiLines(code);
      if (!pre.isConnected || requested.get(pre) !== nextKey) {
        return;
      }
      applyHighlightedLines(pre, lines);
      bound.set(pre, nextKey);
      pre.dataset.highlighted = "true";
    } catch {
      // The plain text remains the fallback when the sequence cannot be parsed.
    }
    return;
  }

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

    applyHighlightedLines(pre, lines);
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
