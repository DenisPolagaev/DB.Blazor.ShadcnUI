// Rewrites the published website for a GitHub Pages base path.
//
//   node scripts/set-website-base.mjs <publish-dir> /<repository>/ <build-id>
//
// GitHub Pages serves a project site from https://<user>.github.io/<repository>/. The base href
// makes every relative URL resolve under that path. 404.html is a copy of the app shell: Pages
// returns it for a deep link, the app boots at the requested URL, and no redirect is needed.

import fs from "node:fs";
import path from "node:path";

const directory = process.argv[2];
const base = process.argv[3] ?? "/";
const build = process.argv[4] ?? process.env.GITHUB_SHA ?? "dev";

if (!directory) {
  console.error("Usage: node scripts/set-website-base.mjs <publish-dir> [base] [build]");
  process.exit(1);
}

const normalizedBase = base.startsWith("/") ? base : `/${base}`;
const withSlash = normalizedBase.endsWith("/") ? normalizedBase : `${normalizedBase}/`;

const indexPath = path.join(directory, "index.html");

if (!fs.existsSync(indexPath)) {
  console.error(`index.html not found in ${directory}`);
  process.exit(1);
}

const index = fs.readFileSync(indexPath, "utf8")
  .replace(/<base href="[^"]*"\s*\/?>/i, `<base href="${withSlash}" />`)
  .replaceAll("__BUILD__", build);

fs.writeFileSync(indexPath, index);
fs.writeFileSync(path.join(directory, "404.html"), index);

console.log(`Website base path set to ${withSlash}`);
