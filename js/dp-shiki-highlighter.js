// Optional shiki bridge for <CodeBlockContent Language="...">.
//
// The component works without this file: it renders plain text. When the host wants real
// syntax highlighting it loads this module (or registers its own function):
//
//     <script type="module" src="_content/DB.Blazor.ShadcnUI/dp-shiki-highlighter.js"></script>
//
// The module imports the same library shadcn/ui uses (shiki, JavaScript regex engine) from the
// bare specifier "shiki". A host that does not provide an import map / bundler for it will get a
// harmless failed import and the component stays plain text, which is the required fallback.
//
// A host can also register a custom highlighter:
//
//     window.DPShadcnCodeBlockHighlighter = async (code, language) => ({ lines: ["<span>…</span>"] });

let highlighterPromise;

async function getHighlighter() {
  highlighterPromise ??= (async () => {
    const [{ createHighlighterCore }, { createJavaScriptRegexEngine }, light, dark] = await Promise.all([
      import("shiki/core"),
      import("shiki/engine/javascript"),
      import("shiki/themes/github-light.mjs"),
      import("shiki/themes/github-dark.mjs"),
    ]);
    const languages = {
      bash: () => import("shiki/langs/shellscript.mjs"),
      csharp: () => import("shiki/langs/csharp.mjs"),
      css: () => import("shiki/langs/css.mjs"),
      diff: () => import("shiki/langs/diff.mjs"),
      html: () => import("shiki/langs/html.mjs"),
      javascript: () => import("shiki/langs/javascript.mjs"),
      json: () => import("shiki/langs/json.mjs"),
      jsx: () => import("shiki/langs/jsx.mjs"),
      markdown: () => import("shiki/langs/markdown.mjs"),
      python: () => import("shiki/langs/python.mjs"),
      sql: () => import("shiki/langs/sql.mjs"),
      tsx: () => import("shiki/langs/tsx.mjs"),
      typescript: () => import("shiki/langs/typescript.mjs"),
      yaml: () => import("shiki/langs/yaml.mjs"),
    };
    const aliases = { cs: "csharp", js: "javascript", md: "markdown", py: "python", sh: "bash", shell: "bash", shellscript: "bash", ts: "typescript", yml: "yaml", zsh: "bash", razor: "html" };
    const core = await createHighlighterCore({
      themes: [light.default ?? light, dark.default ?? dark],
      langs: [],
      engine: createJavaScriptRegexEngine({ forgiving: true }),
    });
    return { core, languages, aliases };
  })();
  return highlighterPromise;
}

function resolveLanguage(language, aliases) {
  const name = (language || "").toLowerCase();
  return aliases[name] ?? name;
}

// Small bounded memo: re-renders and replaying the same snippet (a docs page with several
// identical examples, a tab switch) skip the Shiki pass. Streaming snippets are unique keys, so
// old entries are evicted oldest-first to keep the cache bounded.
const resultCache = new Map();
const RESULT_CACHE_LIMIT = 64;

function remember(key, result) {
  if (resultCache.has(key)) {
    resultCache.delete(key);
  }
  resultCache.set(key, result);
  while (resultCache.size > RESULT_CACHE_LIMIT) {
    resultCache.delete(resultCache.keys().next().value);
  }
}

export async function highlight(code, language) {
  const { core, languages, aliases } = await getHighlighter();
  const lang = resolveLanguage(language, aliases);
  const loader = languages[lang];
  if (!loader) {
    return null;
  }
  const cacheKey = `${lang}\u0000${code ?? ""}`;
  const cached = resultCache.get(cacheKey);
  if (cached) {
    // Refresh LRU position.
    resultCache.delete(cacheKey);
    resultCache.set(cacheKey, cached);
    return cached;
  }
  if (!core.getLoadedLanguages().includes(lang)) {
    const mod = await loader();
    await core.loadLanguage(mod);
  }

  const tokens = core.codeToTokens(code, {
    lang,
    themes: { light: "github-light", dark: "github-dark" },
    defaultColor: false,
  }).tokens;

  const escape = (text) =>
    String(text)
      .replaceAll("&", "&amp;")
      .replaceAll("<", "&lt;")
      .replaceAll(">", "&gt;");

  // shiki 3 returns `htmlStyle` as a CSS-custom-property map for multiple themes and as a plain
  // string for a single theme; both become the inline style the token class colours.
  const styleOf = (token) => {
    const htmlStyle = token.htmlStyle;
    if (typeof htmlStyle === "string") {
      return htmlStyle.replace(/(^|;)\s*color:/g, "$1--shiki-light:");
    }
    if (htmlStyle && typeof htmlStyle === "object") {
      return Object.entries(htmlStyle)
        .map(([name, value]) => `${name}:${value}`)
        .join(";");
    }
    return "";
  };

  const result = {
    lines: tokens.map((line) =>
      line
        .map((token) => {
          const style = styleOf(token);
          return `<span class="cn-code-block-token"${style ? ` style="${style}"` : ""}>${escape(token.content)}</span>`;
        })
        .join(""),
    ),
  };
  remember(cacheKey, result);
  return result;
}

window.DPShadcnCodeBlockHighlighter = highlight;
window.dispatchEvent(new Event("dp-shadcn-highlighter-ready"));
