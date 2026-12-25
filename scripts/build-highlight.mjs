// Builds the optional Shiki highlighter for the docs demo as a split ES module: the entry stays
// tiny and the core, themes and each language grammar become separate chunks loaded only when a
// code block actually uses that language. The old single-file bundle pulled every grammar and
// theme (1.3 MB) into every docs page.
import { build } from "esbuild";
import { rmSync, mkdirSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const entry = path.join(root, "scripts", "shiki-highlighter-entry.js");
const outDir = path.join(root, "samples", "DB.Blazor.ShadcnUI.Demo", "wwwroot", "shiki");

rmSync(outDir, { recursive: true, force: true });
mkdirSync(outDir, { recursive: true });

await build({
  entryPoints: { "dp-shiki-highlighter": entry },
  outdir: outDir,
  entryNames: "[name]",
  chunkNames: "chunk-[hash]",
  bundle: true,
  format: "esm",
  minify: true,
  splitting: true,
  legalComments: "none",
  logLevel: "warning",
});

console.log("Built the split Shiki highlighter into samples/DB.Blazor.ShadcnUI.Demo/wwwroot/shiki");
