// Rewrites component docs examples into <DocExample> cards (Preview/Code toggle) and emits the
// code shown behind each card from the example's own Razor preview markup.
//
//   node scripts/port-example-cards.mjs
//
// Every `<h3 class="docs-example-title">Title</h3>` is followed by a `.docs-preview` block; the
// block's body becomes the ChildContent of `<DocExample Page="File" Title="Title">`, and the body
// text is recorded in Docs/ExampleCode.cs keyed by `File|Title`.

import fs from "node:fs";
import path from "node:path";

const docsDir = "samples/DB.Blazor.ShadcnUI.Demo.Client/Docs";
const output = path.join(docsDir, "ExampleCode.cs");
const EXCLUDED = new Set(["DocPage.razor"]);

const decodeEntities = (value) =>
  value
    .replaceAll("&quot;", '"')
    .replaceAll("&#39;", "'")
    .replaceAll("&lt;", "<")
    .replaceAll("&gt;", ">")
    .replaceAll("&amp;", "&");

const encodeAttribute = (value) =>
  value.replaceAll("&", "&amp;").replaceAll('"', "&quot;").replaceAll("<", "&lt;").replaceAll(">", "&gt;");

const attrs = (tag) => {
  const result = {};
  const re = /([a-zA-Z:_-][\w:.-]*)\s*=\s*"([^"]*)"/g;
  let match;
  while ((match = re.exec(tag))) result[match[1]] = match[2];
  return result;
};

const dedent = (text) => {
  const lines = text.replaceAll("\r\n", "\n").split("\n");
  while (lines.length && lines[0].trim() === "") lines.shift();
  while (lines.length && lines[lines.length - 1].trim() === "") lines.pop();
  const indents = lines.filter((line) => line.trim() !== "").map((line) => line.match(/^\s*/)[0].length);
  const min = indents.length ? Math.min(...indents) : 0;
  return lines.map((line) => line.slice(min)).join("\n");
};

function findDiv(text, start) {
  const tagRe = /<\/?div\b[^>]*>/g;
  tagRe.lastIndex = start;
  const openMatch = tagRe.exec(text);
  if (!openMatch || openMatch.index !== start || openMatch[0].startsWith("</")) return null;

  const openTag = openMatch[0];
  const openEnd = start + openTag.length;
  if (openTag.trimEnd().endsWith("/>")) {
    return { openEnd, closeStart: openEnd, closeEnd: openEnd };
  }

  let depth = 1;
  let match;
  while ((match = tagRe.exec(text))) {
    const tag = match[0];
    if (tag.startsWith("</")) {
      depth -= 1;
      if (depth === 0) {
        return { openEnd, closeStart: match.index, closeEnd: match.index + tag.length };
      }
    } else if (!tag.trimEnd().endsWith("/>")) {
      depth += 1;
    }
  }
  return null;
}

function rewrite(text, page) {
  const entries = [];
  const replacements = [];
  const titleRe = /<h3 class="docs-example-title">([\s\S]*?)<\/h3>/g;
  let title;
  while ((title = titleRe.exec(text))) {
    const after = title.index + title[0].length;
    const previewStart = text.indexOf('<div class="docs-preview">', after);
    if (previewStart < 0) continue;

    const previewOpenEnd = text.indexOf(">", previewStart) + 1;
    const previewOpenTag = text.slice(previewStart, previewOpenEnd);
    const preview = findDiv(text, previewStart);
    if (!preview) continue;

    // The preview's body is its first child div (usually `.docs-preview-body`).
    const block = text.slice(previewOpenEnd, preview.closeStart);
    const bodyStartInBlock = block.search(/<div\b/);
    if (bodyStartInBlock < 0) continue;
    const bodyStart = previewOpenEnd + bodyStartInBlock;
    const body = findDiv(text, bodyStart);
    if (!body) continue;

    const bodyOpenTag = text.slice(bodyStart, body.openEnd);
    const bodyClass = attrs(bodyOpenTag)["class"] ?? "docs-preview-body";
    const inner = text.slice(body.openEnd, body.closeStart);
    const titleText = decodeEntities(title[1].trim());
    const code = dedent(inner);

    entries.push({ key: `${page}|${titleText}`, code });
    replacements.push({
      start: previewStart,
      end: preview.closeEnd,
      value:
        `<DocExample Page="${page}" Title="${encodeAttribute(titleText)}" BodyClass="${encodeAttribute(bodyClass)}">` +
        inner +
        "</DocExample>",
      preview: previewOpenTag,
    });
  }

  for (const replacement of replacements.sort((a, b) => b.start - a.start)) {
    text = text.slice(0, replacement.start) + replacement.value + text.slice(replacement.end);
  }
  return { text, entries };
}

function collectFromDocExamples(text, page) {
  const entries = [];
  const openRe = /<DocExample\b([^>]*)>/g;
  let open;
  while ((open = openRe.exec(text))) {
    const attributes = attrs(open[1]);
    const close = text.indexOf("</DocExample>", open.index + open[0].length);
    if (close < 0 || !attributes["Title"]) continue;
    const inner = text.slice(open.index + open[0].length, close);
    entries.push({
      key: `${page}|${decodeEntities(attributes["Title"])}`,
      code: dedent(inner),
    });
    openRe.lastIndex = close + "</DocExample>".length;
  }
  return entries;
}

const all = [];
for (const file of fs.readdirSync(docsDir).filter((name) => name.endsWith(".razor") && !EXCLUDED.has(name))) {
  const full = path.join(docsDir, file);
  const original = fs.readFileSync(full, "utf8");
  if (!original.includes('<h3 class="docs-example-title">') && !original.includes("<DocExample ")) continue;
  const page = path.basename(file, ".razor");
  const { text, entries } = rewrite(original, page);
  if (entries.length === 0) {
    // Already wrapped by a previous run: regenerate the code table from the card markup.
    const collected = collectFromDocExamples(original, page);
    if (collected.length === 0) continue;
    all.push(...collected);
    console.log(`${file}: ${collected.length} example cards (existing)`);
    continue;
  }
  fs.writeFileSync(full, text, "utf8");
  all.push(...entries);
  console.log(`${file}: ${entries.length} example cards`);
}

const escapeKey = (value) => value.replaceAll("\\", "\\\\").replaceAll('"', '\\"');
const fence = (code) => {
  let longest = 0;
  for (const run of code.match(/"{3,}/g) ?? []) longest = Math.max(longest, run.length);
  return '"'.repeat(Math.max(3, longest + 1));
};

const body = all
  .map(({ key, code }) => {
    const quotes = fence(code);
    const indented = code
      .split("\n")
      .map((line) => (line.length ? `        ${line}` : ""))
      .join("\n");
    return `        ["${escapeKey(key)}"] =\n            ${quotes}\n${indented}\n        ${quotes},`;
  })
  .join("\n\n");

const source = `namespace DB.Blazor.ShadcnUI.Demo.Client.Docs;

/// <summary>
/// The Razor code behind every component example card, keyed by \`Page|Title\`. Generated by
/// <c>scripts/port-example-cards.mjs</c> from the example preview markup; do not edit by hand.
/// </summary>
public static class ExampleCode
{
    private static readonly Dictionary<string, string> Codes = new(StringComparer.Ordinal)
    {
${body}
    };

    /// <summary>The example source, or an empty string when the key is unknown.</summary>
    public static string Get(string? page, string? title) =>
        page is not null && title is not null && Codes.TryGetValue($"{page}|{title}", out var code)
            ? code
            : string.Empty;
}
`;

fs.writeFileSync(output, source, "utf8");
console.log(`\n${all.length} example code entries -> ${output}`);
