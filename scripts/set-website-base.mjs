// Rewrites the published website for a GitHub Pages base path.
//
//   node scripts/set-website-base.mjs <publish-dir> /<repository>/
//
// GitHub Pages serves a project site from https://<user>.github.io/<repository>/, so the base href
// and the static 404 shim must point there. Local builds keep "/".

import fs from "node:fs";
import path from "node:path";

const directory = process.argv[2];
const base = process.argv[3] ?? "/";
const build = process.argv[4] ?? process.env.GITHUB_SHA ?? "dev";

if (!directory) {
  console.error("Usage: node scripts/set-website-base.mjs <publish-dir> [base]");
  process.exit(1);
}

const normalizedBase = base.startsWith("/") ? base : `/${base}`;
const withSlash = normalizedBase.endsWith("/") ? normalizedBase : `${normalizedBase}/`;

const indexPath = path.join(directory, "index.html");
const notFoundPath = path.join(directory, "404.html");

if (!fs.existsSync(indexPath)) {
  console.error(`index.html not found in ${directory}`);
  process.exit(1);
}

const index = fs.readFileSync(indexPath, "utf8")
  .replace(/<base href="[^"]*"\s*\/?>/i, `<base href="${withSlash}" />`)
  .replaceAll("__BUILD__", build);
fs.writeFileSync(indexPath, index);

if (fs.existsSync(notFoundPath)) {
  const notFound = fs.readFileSync(notFoundPath, "utf8").replaceAll("__BASE__", withSlash);
  fs.writeFileSync(notFoundPath, notFound);
}

console.log(`Website base path set to ${withSlash}`);
