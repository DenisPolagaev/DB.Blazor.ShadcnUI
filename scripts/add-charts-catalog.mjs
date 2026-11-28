import fs from "node:fs";
const file = "samples/DB.Blazor.ShadcnUI.Demo.Client/Docs/DocCatalog.cs";
let text = fs.readFileSync(file, "utf8");
const catalog = fs.readFileSync(process.env.TEMP + "/charts-catalog.txt", "utf8").trimEnd();

text = text.replace(
  "public sealed record BlockEntry(string Slug, string Name, string Description, string Category);",
  "public sealed record BlockEntry(string Slug, string Name, string Description, string Category);\n\n/// <summary>A chart-gallery example (`registry/new-york-v4/charts`).</summary>\npublic sealed record ChartEntry(string Slug, string Name, string Type, bool FullWidth);",
);

const anchor = "    public static DocEntry? Find(string? slug) =>";
const block = `    /// <summary>The chart gallery examples, in the upstream \`charts.tsx\` order per type.</summary>
    public static readonly IReadOnlyList<ChartEntry> Charts =
    [
${catalog}
    ];

    public static IEnumerable<ChartEntry> ChartsOf(string? type) =>
        Charts.Where(entry => string.Equals(entry.Type, type, StringComparison.OrdinalIgnoreCase));

    public static ChartEntry? FindChart(string? slug) =>
        Charts.FirstOrDefault(entry => string.Equals(entry.Slug, slug, StringComparison.OrdinalIgnoreCase));

`;
text = text.replace(anchor, block + anchor);
fs.writeFileSync(file, text, "utf8");
console.log("catalog updated");
