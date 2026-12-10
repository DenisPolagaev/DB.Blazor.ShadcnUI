// Generates the llms.txt / llms-full.txt pair for the documentation site from the MCP catalogue.
//
//   node scripts/build-llms-txt.mjs [output-dir]
//
// The default output is the website's wwwroot, so the files are published with the site.

import fs from "node:fs";
import path from "node:path";

const output = path.resolve(process.argv[2] ?? "website/DB.Blazor.ShadcnUI.Website/wwwroot");
const catalog = JSON.parse(fs.readFileSync("mcp/catalog.json", "utf8"));
const base = catalog.library.documentation.replace(/\/$/, "");

function clean(value) {
  return String(value ?? "")
    .replace(/<code>(.*?)<\/code>/g, "`$1`")
    .replace(/<[^>]+>/g, "")
    .replace(/&lt;/g, "<")
    .replace(/&gt;/g, ">")
    .replace(/&amp;/g, "&")
    .replace(/\s+/g, " ")
    .trim();
}

const lines = [
  `# ${catalog.library.name}`,
  "",
  `> ${catalog.library.description}`,
  "",
  `Version ${catalog.library.version}. Repository: ${catalog.library.repository}`,
  "",
  "## Start",
  "",
  `- [Getting Started](${base}/docs/installation): install the NuGet package, import the namespace and link the stylesheet.`,
  `- [Theming](${base}/docs/theming): CSS variables, the eight presets, dark mode and RTL.`,
  `- [MCP server](${base}/docs/mcp): read the catalogue and examples from an AI assistant.`,
  `- [Agent skill](${base}/docs/skills): the DB.Blazor.ShadcnUI skill for coding agents.`,
  `- [Components](${base}/docs/components): every component page.`,
  `- [Blocks](${base}/blocks): ready-made pages and sections.`,
  "",
  "## Components",
  ""
];

for (const component of catalog.components) {
  lines.push(`- [${component.name}](${component.docsUrl}): ${clean(component.description)} (${component.group})`);
}

lines.push("", "## AI Elements", "");
for (const entry of catalog.aiElements) {
  lines.push(`- [${entry.name}](${entry.docsUrl}): ${clean(entry.description)}`);
}

lines.push("", "## Guides", "");
for (const entry of catalog.guides) {
  lines.push(`- [${entry.name}](${entry.docsUrl}): ${clean(entry.description)}`);
}

lines.push("", "## Blocks", "");
for (const entry of catalog.blocks) {
  lines.push(`- [${entry.name}](${entry.docsUrl}): ${clean(entry.description)} (${entry.category})`);
}

lines.push("", "## Presets", "");
for (const preset of catalog.presets) {
  lines.push(`- ${preset.name}: \`<html class="${preset.styleClass}">\`, \`${preset.stylesheet}\``);
}

const full = [
  `# ${catalog.library.name} — full reference`,
  "",
  `> ${catalog.library.description}`,
  "",
  "## Installation",
  "",
  "```bash",
  `${catalog.install.command} --version ${catalog.install.version}`,
  "```",
  "",
  "```razor",
  catalog.install.Imports,
  "```",
  "",
  "```html",
  catalog.install.Stylesheet,
  catalog.install.PresetStylesheet,
  catalog.install.RootClass,
  "```",
  "",
  "```razor",
  catalog.install.ThemeProvider,
  catalog.install.Toaster,
  catalog.install.DialogHost,
  "```",
  ""
];

for (const component of catalog.components) {
  full.push(`## ${component.name}`, "", clean(component.description), "", `Docs: ${component.docsUrl}`, "");
  for (const type of component.types) {
    full.push(`### ${type.displayName}`, "", clean(type.summary), "");
    for (const member of type.parameters) {
      full.push(`- \`${member.name}\` (${member.type}${member.required ? ", required" : ""}${member.default ? `, default ${member.default}` : ""}): ${clean(member.summary)}`);
    }
    for (const member of type.events) {
      full.push(`- event \`${member.name}\` (${member.type}): ${clean(member.summary)}`);
    }
    full.push("");
  }
}

fs.mkdirSync(output, { recursive: true });
fs.writeFileSync(path.join(output, "llms.txt"), `${lines.join("\n")}\n`);
fs.writeFileSync(path.join(output, "llms-full.txt"), `${full.join("\n")}\n`);
console.log(`Wrote ${path.join(output, "llms.txt")} and llms-full.txt`);
