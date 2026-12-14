// Builds a shadcn-registry-shaped manifest from the shipped component folders and the MCP
// catalogue:
//
//   registry.json <- src/DB.Blazor.ShadcnUI/Components/* + mcp/catalog.json
//
// The item list is intentionally descriptive rather than an installer: DB.Blazor.ShadcnUI is a NuGet
// package, so `dependencies` names the package and `files` lists the source parts a registry client
// or an LLM can inspect. Run after `npm run build:mcp-catalog`.

import fs from "node:fs";
import path from "node:path";

const root = process.cwd();
const componentsDir = path.join(root, "src", "DB.Blazor.ShadcnUI", "Components");
const catalogFile = path.join(root, "mcp", "catalog.json");
const output = path.join(root, "registry.json");

const slugByFolder = {
  Pdf: "pdf-document",
  CreditCard: "credit-card-input",
  Theme: "theme-service",
  Sonner: "toast",
};

const kebab = (value) =>
  value
    .replace(/([a-z0-9])([A-Z])/g, "$1-$2")
    .replace(/([A-Z]+)([A-Z][a-z])/g, "$1-$2")
    .toLowerCase();

const catalog = JSON.parse(fs.readFileSync(catalogFile, "utf8"));
const bySlug = new Map(catalog.components.map((entry) => [entry.slug, entry]));

const items = [];
for (const entry of fs.readdirSync(componentsDir, { withFileTypes: true })) {
  if (!entry.isDirectory()) {
    continue;
  }

  const folder = entry.name;
  const slug = slugByFolder[folder] ?? kebab(folder);
  const docs = bySlug.get(slug);
  const files = fs
    .readdirSync(path.join(componentsDir, folder))
    .filter((name) => name.endsWith(".razor") || name.endsWith(".cs"))
    .sort()
    .map((name) => `src/DB.Blazor.ShadcnUI/Components/${folder}/${name}`);

  items.push({
    name: slug,
    type: "registry:ui",
    title: docs?.name ?? folder,
    description: docs?.description ?? `The ${folder} component family.`,
    docs: docs?.docsUrl ?? "https://denispolagaev.github.io/DB.Blazor.ShadcnUI",
    dependencies: ["DB.Blazor.ShadcnUI"],
    requires: [
      "_content/DB.Blazor.ShadcnUI/presets/base.css",
      "_content/DB.Blazor.ShadcnUI/presets/theme-nova.css",
    ],
    files,
  });
}

items.sort((left, right) => left.name.localeCompare(right.name));

const registry = {
  $schema: "https://ui.shadcn.com/schema/registry.json",
  name: "db-shadcn-blazor",
  homepage: "https://denispolagaev.github.io/DB.Blazor.ShadcnUI",
  items,
};

fs.writeFileSync(output, `${JSON.stringify(registry, null, 2)}\n`, "utf8");
console.log(`Wrote ${path.relative(root, output)} (${items.length} items).`);
