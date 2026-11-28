import fs from "node:fs";
const rows = fs.readFileSync(process.env.TEMP + "/charts-list.txt", "utf8").trim().split(/\r?\n/).map((line) => {
  const [slug, comp, type, fullWidth] = line.split("|");
  const name = slug.replace(/^chart-/, "").split("-").map((p) => p[0].toUpperCase() + p.slice(1)).join(" ");
  return `        new("${slug}", "${name}", "${type}", ${fullWidth === "true" ? "true" : "false"}, "${comp}"),`;
}).join("\n");
const file = "samples/DB.Blazor.ShadcnUI.Demo.Client/Docs/DocCatalog.cs";
let text = fs.readFileSync(file, "utf8");
text = text.replace("public sealed record ChartEntry(string Slug, string Name, string Type, bool FullWidth);", "public sealed record ChartEntry(string Slug, string Name, string Type, bool FullWidth, string Component);");
text = text.replace(/public static readonly IReadOnlyList<ChartEntry> Charts =\r?\n    \[\r?\n[\s\S]*?\r?\n    \];/, `public static readonly IReadOnlyList<ChartEntry> Charts =\n    [\n${rows}\n    ];`);
fs.writeFileSync(file, text, "utf8");
console.log("ok");
