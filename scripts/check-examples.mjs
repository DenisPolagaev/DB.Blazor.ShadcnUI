// Coverage check: upstream shadcn/ui v4 examples vs the Blazor docs pages.
// Usage: node scripts/check-examples.mjs <examples-dir>
// <examples-dir> holds the upstream "<component>-example.tsx" files.
import fs from "node:fs";
import path from "node:path";

const examplesDir = process.argv[2] ?? path.join(process.env.TEMP ?? "", "shadcn-examples");
const docsDir = "samples/DB.Blazor.ShadcnUI.Demo.Client/Docs";

function titles(text) {
  const decode = (value) =>
    value
      .replaceAll("&amp;", "&")
      .replaceAll("&#39;", "'")
      .replaceAll("&quot;", '"')
      .trim();
  const out = [];
  const re = /<Example\b[^>]*?\btitle="([^"]+)"/g;
  for (const m of text.matchAll(re)) out.push(decode(m[1]));
  const re2 = /<Example\b[^>]*?\btitle=\{"([^"]+)"\}/g;
  for (const m of text.matchAll(re2)) out.push(decode(m[1]));
  return out;
}

const upstream = {};
for (const file of fs.readdirSync(examplesDir).filter((f) => f.endsWith("-example.tsx"))) {
  const slug = file.replace("-example.tsx", "");
  upstream[slug] = titles(fs.readFileSync(path.join(examplesDir, file), "utf8"));
}

const ours = {};
for (const file of fs.readdirSync(docsDir).filter((f) => f.endsWith("Docs.razor"))) {
  const text = fs.readFileSync(path.join(docsDir, file), "utf8");
  const marks = [...text.matchAll(/(?:@if|else if) \(Slug == "([\w-]+)"\)/g)].map((m) => ({
    slug: m[1],
    index: m.index,
  }));
  for (let i = 0; i < marks.length; i++) {
    const body = text.slice(marks[i].index, i + 1 < marks.length ? marks[i + 1].index : text.length);
    ours[marks[i].slug] = [...body.matchAll(/<h3 class="docs-example-title">\s*([^<]*?)\s*<\/h3>/g)].map((m) =>
      m[1].replaceAll("&amp;", "&").trim(),
    );
  }
}

let missing = 0;
let extra = 0;
for (const [slug, list] of Object.entries(upstream).sort()) {
  const page = ours[slug];
  if (!page) {
    console.log(`${slug}: NO DOCS PAGE (upstream ${list.length})`);
    missing += list.length;
    continue;
  }
  const have = new Set(page.map((t) => t.toLowerCase()));
  const gone = list.filter((t) => !have.has(t.toLowerCase()));
  const add = page.filter((t) => !list.some((u) => u.toLowerCase() === t.toLowerCase()));
  missing += gone.length;
  extra += add.length;
  const state = gone.length === 0 ? "ok" : `missing ${gone.length}`;
  console.log(`${slug}: up=${list.length} ours=${page.length} ${state}${gone.length ? " -> " + gone.join(" | ") : ""}`);
  if (add.length) console.log(`    extra: ${add.join(" | ")}`);
}
console.log(`\nTotal upstream examples: ${Object.values(upstream).reduce((a, b) => a + b.length, 0)}`);
console.log(`Missing upstream titles: ${missing}; extra titles: ${extra}`);
