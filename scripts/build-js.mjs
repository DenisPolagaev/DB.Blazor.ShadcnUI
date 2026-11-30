// Builds the library's browser modules: `js/*.js` -> `src/DB.Blazor.ShadcnUI/wwwroot/<name>`.
//
// Mirrors the CSS pipeline (`styles/dp-shadcn.css` -> `wwwroot/dp-shadcn.css`): the readable source
// lives outside `wwwroot` and the minified output is committed, so `dotnet build`, `dotnet pack` and
// the package served from nuget.org ship the small file while the source stays reviewable.
//
// `--keep-names` keeps function names in stack traces, and the modules are not bundled: each one is
// an independent ES module that a host (or a test) imports by URL.

import { build } from "esbuild";
import { readdir, stat } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const sourceDir = path.join(root, "js");
const outputDir = path.join(root, "src", "DB.Blazor.ShadcnUI", "wwwroot");

const names = (await readdir(sourceDir)).filter((name) => name.endsWith(".js")).sort();

let totalBefore = 0;
let totalAfter = 0;

for (const name of names) {
  const source = path.join(sourceDir, name);
  const output = path.join(outputDir, name);

  await build({
    entryPoints: [source],
    outfile: output,
    format: "esm",
    minify: true,
    keepNames: true,
    legalComments: "none",
    logLevel: "warning",
  });

  const before = (await stat(source)).size;
  const after = (await stat(output)).size;
  totalBefore += before;
  totalAfter += after;
  console.log(`${name.padEnd(28)} ${(before / 1024).toFixed(1).padStart(6)} KB -> ${(after / 1024).toFixed(1).padStart(5)} KB`);
}

const saving = totalBefore === 0 ? 0 : Math.round((1 - totalAfter / totalBefore) * 100);
console.log(
  `\n${String(names.length).padStart(3)} modules ${(totalBefore / 1024).toFixed(1).padStart(17)} KB -> ${(totalAfter / 1024).toFixed(1).padStart(5)} KB (-${saving}%)`,
);
