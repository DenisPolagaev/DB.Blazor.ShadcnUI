// Writes an app shell (the published index.html) at every known documentation route, so a deep
// link is served as a normal 200 response by GitHub Pages instead of the 404 fallback.
//
//   node scripts/build-route-stubs.mjs <publish-dir>
//
// The catalogue supplies components, guides, AI elements, blocks, charts and graphs. Dynamic routes
// with query-string variants still use the 404 fallback, which is the same app shell.

import fs from "node:fs";
import path from "node:path";

const directory = process.argv[2];

if (!directory) {
  console.error("Usage: node scripts/build-route-stubs.mjs <publish-dir>");
  process.exit(1);
}

const index = fs.readFileSync(path.join(directory, "index.html"), "utf8");
const catalog = JSON.parse(fs.readFileSync("mcp/catalog.json", "utf8"));

const routes = new Set([
  "docs",
  "docs/components",
  "docs/ai-elements",
  "docs/charts",
  "docs/graph",
  "blocks",
  "typeset",
  "create",
  "builder",
  "builder/preview"
]);

for (const component of catalog.components) {
  routes.add(`docs/components/${component.slug}`);
}

for (const element of catalog.aiElements) {
  routes.add(`docs/ai-elements/${element.slug}`);
}

for (const guide of catalog.guides) {
  routes.add(`docs/${guide.slug}`);
}

for (const block of catalog.blocks) {
  routes.add(`blocks/${block.slug}`);
  routes.add(`blocks/${block.category}`);
}

for (const chart of catalog.charts) {
  routes.add(`docs/charts/${chart.type}`);
}

for (const graph of catalog.graphs) {
  routes.add(`docs/graph/${graph.slug}`);
}

// The Typeset and Create preview iframes are real routes in the app; give their known items a
// shell too, so the iframe does not start with a 404 response.
for (const item of ["docs", "chat", "article", "changelog", "notes"]) {
  routes.add(`preview/typeset/${item}`);
}

for (const item of ["preview", "preview-02", "preview-03"]) {
  routes.add(`preview/create/${item}`);
}

let written = 0;
for (const route of routes) {
  const target = path.join(directory, route, "index.html");
  fs.mkdirSync(path.dirname(target), { recursive: true });
  fs.writeFileSync(target, index);
  written++;
}

console.log(`Wrote ${written} route shells.`);
