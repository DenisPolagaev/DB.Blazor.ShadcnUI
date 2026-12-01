// Builds the split preset stylesheets:
//
//   presets/base.css          -> tokens, utilities, preflight, WCAG overlay (shared, cacheable)
//   presets/theme-<name>.css  -> one style-<name>.css compiled on its own (~20 KB gzip)
//   presets/<name>.css        -> a tiny `@import` entry (base + theme) kept for compatibility
//
// A consumer can load `base.css` once and then switch `theme-<name>.css` without re-downloading
// the ~194 KB common layer. Loading `presets/nova.css` still works and resolves the same two files.
//
// The source of truth stays `styles/dp-shadcn.css` (tokens, variants, utilities, `@source` list);
// this script removes the preset imports for the common layer and uses `@reference` to compile
// each theme's `@apply` rules without emitting the base twice.
//
// Run with `npm run build:presets` after `npm install`. The generated files are committed, exactly
// like `wwwroot/dp-shadcn.css`, so `dotnet build`/`dotnet pack` need no Node.

import { existsSync } from "node:fs";
import { mkdir, readFile, rm, writeFile } from "node:fs/promises";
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

const runTailwind = (entryFile, outputFile) => {
  const result = spawnSync(
    tailwind,
    ["-i", entryFile, "-o", outputFile, "--minify"],
    { cwd: root, stdio: "inherit", shell: process.platform === "win32" },
  );

  if (result.status !== 0) {
    throw new Error(`tailwindcss failed for ${path.basename(entryFile)} (exit ${result.status ?? "unknown"})`);
  }
};

const writeEntry = async (name, body) => {
  const entryFile = path.join(root, "styles", `.${name}.entry.css`);
  await writeFile(entryFile, body, "utf8");
  return entryFile;
};

const entries = [];
let before = 0;
let after = 0;

try {
  // Shared layer: one file, one cache entry across all presets.
  const baseEntry = path.join(root, "styles", ".preset-base.entry.css");
  await writeFile(baseEntry, common, "utf8");
  entries.push(baseEntry);
  const baseOutput = path.join(outputDir, "base.css");
  runTailwind(baseEntry, baseOutput);

  const baseSize = (await readFile(baseOutput)).length;
  before += common.length;
  after += baseSize;
  console.log(`${"presets/base.css".padEnd(28)} ${(baseSize / 1024).toFixed(1).padStart(7)} KB`);

  for (const name of presets) {
    // `@reference` resolves the @apply utilities without emitting the common layer again.
    const themeEntry = await writeEntry(
      `preset-${name}-theme`,
      `@reference "./dp-shadcn.css";\n@import "./style-${name}.css" layer(base);\n`,
    );
    entries.push(themeEntry);

    const themeOutput = path.join(outputDir, `theme-${name}.css`);
    runTailwind(themeEntry, themeOutput);
    const themeSize = (await readFile(themeOutput)).length;
    before += themeEntry.length;
    after += themeSize;
    console.log(`${`presets/theme-${name}.css`.padEnd(28)} ${(themeSize / 1024).toFixed(1).padStart(7)} KB`);

    // Compatibility entry: old paths keep working, but now load the two cacheable files.
    await writeFile(
      path.join(outputDir, `${name}.css`),
      [
        `/* ${name}: shared base + the ${name} theme. Prefer loading base.css + theme-${name}.css`,
        "   directly when switching themes at runtime; this entry is kept for compatibility. */",
        '@import url("./base.css");',
        `@import url("./theme-${name}.css");`,
        "",
      ].join("\n"),
      "utf8",
    );
  }
} finally {
  for (const entry of entries) {
    await rm(entry, { force: true });
  }
}

// Every theme file inherits the WCAG overlay from base.css; keep the named entry discoverable.
await writeFile(
  path.join(outputDir, "nova-wcag.css"),
  [
    "/* Nova with the WCAG contrast overlay. The overlay ships in base.css and is inert until",
    '   <html> has data-contrast="more" or "wcag"; this is the named full-document entry. */',
    '@import url("./nova.css");',
    "",
  ].join("\n"),
  "utf8",
);

console.log(
  `\n${String(presets.length).padStart(3)} themes + base + aliases  ${(before / 1024).toFixed(1).padStart(8)} KB entry -> ${(after / 1024).toFixed(1).padStart(8)} KB output`,
);
