// Builds the per-preset stylesheets: `styles/dp-shadcn.css` with the other seven preset imports
// removed, so a consumer can load `presets/nova.css` instead of the 2.2 MB all-in-one bundle.
//
// The source of truth stays `styles/dp-shadcn.css` (tokens, variants, utilities, `@source` list);
// this script only rewrites its preset section per output. It also writes `presets/nova-wcag.css`
// as a named entry point for the WCAG overlay that every preset file already contains.
//
// Run with `npm run build:presets` after `npm install`. The generated files are committed, exactly
// like `wwwroot/dp-shadcn.css`, so `dotnet build`/`dotnet pack` need no Node.

import { existsSync } from "node:fs";
import { mkdir, readFile, rm, stat, writeFile } from "node:fs/promises";
import path from "node:path";
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const sourceFile = path.join(root, "styles", "dp-shadcn.css");
const outputDir = path.join(root, "src", "DB.Blazor.ShadcnUI", "wwwroot", "presets");

const presets = ["nova", "luma", "lyra", "maia", "mira", "rhea", "sera", "vega"];

const tailwind = path.join(
  root,
  "node_modules",
  ".bin",
  process.platform === "win32" ? "tailwindcss.cmd" : "tailwindcss",
);

if (!existsSync(tailwind)) {
  console.error("Tailwind CLI is not installed. Run `npm install` in the repository root first.");
  process.exit(1);
}

const source = await readFile(sourceFile, "utf8");
const presetImport = (name, flags = "") =>
  new RegExp(`^@import "\\./style-${name}\\.css" layer\\(base\\);\\s*$`, flags);

// Keep every non-preset import (tokens, utilities, the WCAG overlay, @source and custom variants).
let common = source;
for (const name of presets) {
  if (!presetImport(name, "m").test(common)) {
    console.error(`styles/dp-shadcn.css no longer imports ./style-${name}.css; update build-presets.mjs.`);
    process.exit(1);
  }

  common = common.replace(presetImport(name, "gm"), "");
}

await mkdir(outputDir, { recursive: true });

let before = 0;
let after = 0;

try {
  for (const name of presets) {
    const entryFile = path.join(root, "styles", `.preset-${name}.entry.css`);
    const outputFile = path.join(outputDir, `${name}.css`);
    const entry = `${common.trimEnd()}\n\n@import "./style-${name}.css" layer(base);\n`;

    await writeFile(entryFile, entry, "utf8");

    const result = spawnSync(
      tailwind,
      ["-i", entryFile, "-o", outputFile, "--minify"],
      { cwd: root, stdio: "inherit", shell: process.platform === "win32" },
    );

    if (result.status !== 0) {
      throw new Error(`tailwindcss failed for preset "${name}" (exit ${result.status ?? "unknown"})`);
    }

    const size = (await stat(outputFile)).size;
    before += entry.length;
    after += size;
    console.log(`${`presets/${name}.css`.padEnd(24)} ${(size / 1024).toFixed(1).padStart(7)} KB`);
  }
} finally {
  for (const name of presets) {
    await rm(path.join(root, "styles", `.preset-${name}.entry.css`), { force: true });
  }
}

// Every preset file already includes the overlay (it is inert unless data-contrast is set), so the
// WCAG-named entry is a thin, discoverable alias rather than a second 1.7 MB copy.
await writeFile(
  path.join(outputDir, "nova-wcag.css"),
  [
    "/* Nova with the WCAG contrast overlay. The overlay ships inside every preset file and is",
    "   inert until <html> has data-contrast=\"more\" or \"wcag\"; this file is the named entry",
    "   point documented for consumers that want the WCAG-ready nova bundle in one request. */",
    '@import url("./nova.css");',
    "",
  ].join("\n"),
  "utf8",
);

console.log(
  `\n${String(presets.length).padStart(3)} presets + nova-wcag.css  ${(before / 1024).toFixed(1).padStart(8)} KB entry -> ${(after / 1024).toFixed(1).padStart(8)} KB output`,
);
