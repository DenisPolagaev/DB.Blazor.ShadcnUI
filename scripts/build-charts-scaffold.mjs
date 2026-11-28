import fs from "node:fs";
import path from "node:path";

const rows = fs.readFileSync(process.env.TEMP + "/charts-list.txt", "utf8").trim().split(/\r?\n/).map((line) => {
  const [slug, comp, type, fullWidth] = line.split("|");
  return { slug, comp, type, fullWidth: fullWidth === "true" };
});

const dir = "samples/DB.Blazor.ShadcnUI.Demo.Client/Charts";
fs.mkdirSync(dir, { recursive: true });
const enc = "utf8";

for (const row of rows) {
  const file = path.join(dir, `${row.comp}.razor`);
  if (fs.existsSync(file)) continue;
  const source = `@namespace DB.Blazor.ShadcnUI.Demo.Client.Charts

<Card>
    <CardHeader>
        <CardTitle>${row.slug}</CardTitle>
        <CardDescription>Porting in progress.</CardDescription>
    </CardHeader>
    <CardContent>
        <ChartContainer Config="_config" Class="min-h-[200px]">
            <Chart Data="_data" Series="_series" AriaLabel="${row.slug}" />
        </ChartContainer>
    </CardContent>
</Card>

@code {
    private readonly ChartConfig _config = new()
    {
        ["desktop"] = new ChartConfigItem { Label = "Desktop", Color = "var(--chart-1)" },
    };

    private readonly IReadOnlyList<ChartDatum> _data =
    [
        new("January", ("desktop", 186)),
        new("February", ("desktop", 305)),
    ];

    private readonly IReadOnlyList<ChartSeries> _series =
    [
        new() { DataKey = "desktop", Type = ChartSeriesType.Area },
    ];
}
`;
  fs.writeFileSync(file, source, enc);
}

const cases = rows
  .map((row) => `    case "${row.slug}":\n        <${row.comp} />\n        break;`)
  .join("\n");
const renderer = `@namespace DB.Blazor.ShadcnUI.Demo.Client.Charts

@* Routes a chart example id to its ported component (registry/new-york-v4/charts). *@

@switch (Slug)
{
${cases}
}

@code {
    [Parameter, EditorRequired] public string Slug { get; set; } = string.Empty;
}
`;
fs.writeFileSync(path.join(dir, "ChartRenderer.razor"), renderer, enc);

const catalog = rows
  .map((row) => {
    const name = row.slug.replace(/^chart-/, "").split("-").map((part) => part[0].toUpperCase() + part.slice(1)).join(" ");
    return `        new("${row.slug}", "${name}", "${row.type}", ${row.fullWidth ? "true" : "false"}),`;
  })
  .join("\n");
fs.writeFileSync(process.env.TEMP + "/charts-catalog.txt", catalog, enc);
console.log(`stubs: ${rows.length}`);
