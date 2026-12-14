using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;

// Builds the JSON catalogue the MCP server and the agent skill read. The docs catalogue is the
// source of truth for slugs, names, descriptions and groups; ComponentApi reflects the shipped
// assembly (parameters, defaults and XML summaries) so the catalogue cannot drift from the library.
//
//   dotnet run --project tools/DB.Blazor.ShadcnUI.Catalog -- mcp/catalog.json

var output = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.GetFullPath(Path.Combine("mcp", "catalog.json"));

const string docsBase = "https://denispolagaev.github.io/DB.Blazor.ShadcnUI";
var version = typeof(Button).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

var jsonOptions = new JsonSerializerOptions
{
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
};

var groupBySlug = DocCatalog.ComponentGroups
    .SelectMany(group => group.Entries.Select(entry => (entry.Slug, group.Name)))
    .DistinctBy(pair => pair.Slug, StringComparer.OrdinalIgnoreCase)
    .ToDictionary(pair => pair.Slug, pair => pair.Name, StringComparer.OrdinalIgnoreCase);

var components = DocCatalog.Components
    .Select(entry =>
    {
        var lifecycle = LifecycleOf(entry.Slug, version);
        return new ComponentDoc(
            entry.Slug,
            entry.Name,
            entry.Description,
            groupBySlug.GetValueOrDefault(entry.Slug, "More"),
            lifecycle.Status,
            lifecycle.Since,
            lifecycle.Deprecated,
            lifecycle.Replacement,
            ComponentFamilies.Resolve(entry.Slug).Select(ToTypeDoc).ToList(),
            $"{docsBase}/docs/components/{entry.Slug}",
            ComponentA11y.Accessibility(entry.Slug),
            ComponentA11y.Keyboard(entry.Slug)
                .Select(binding => new KeyboardDoc(binding.Keys, binding.Action))
                .ToList());
    })
    .OrderBy(entry => entry.Slug, StringComparer.Ordinal)
    .ToList();

var aiElements = DocCatalog.AiElements
    .Select(entry => new PageDoc(
        entry.Slug,
        entry.Name,
        entry.Description,
        $"{docsBase}/docs/ai-elements/{entry.Slug}"))
    .OrderBy(entry => entry.Slug, StringComparer.Ordinal)
    .ToList();

var guides = DocCatalog.Guides
    .Select(entry => new PageDoc(
        entry.Slug,
        entry.Name,
        entry.Description,
        $"{docsBase}/docs/{entry.Slug}"))
    .OrderBy(entry => entry.Slug, StringComparer.Ordinal)
    .ToList();

var blocks = DocCatalog.Blocks
    .Select(entry => new BlockDoc(
        entry.Slug,
        entry.Name,
        entry.Description,
        entry.Category,
        $"{docsBase}/blocks/{entry.Slug}"))
    .OrderBy(entry => entry.Slug, StringComparer.Ordinal)
    .ToList();

var charts = DocCatalog.Charts
    .Select(entry => new ChartDoc(
        entry.Slug,
        entry.Name,
        entry.Type,
        entry.FullWidth,
        entry.Component,
        $"{docsBase}/docs/charts/{entry.Type}"))
    .OrderBy(entry => entry.Slug, StringComparer.Ordinal)
    .ToList();

var graphs = DocCatalog.Graphs
    .Select(entry => new PageDoc(
        entry.Slug,
        entry.Name,
        entry.Description,
        $"{docsBase}/docs/graph/{entry.Slug}"))
    .OrderBy(entry => entry.Slug, StringComparer.Ordinal)
    .ToList();

var examples = ReadExamples()
    .OrderBy(example => example.Page, StringComparer.Ordinal)
    .ThenBy(example => example.Title, StringComparer.Ordinal)
    .ToList();

var presets = Enum.GetValues<ShadcnThemePreset>()
    .Select(preset =>
    {
        var name = preset.ToString().ToLowerInvariant();
        return new PresetDoc(preset.ToString(), name, $"style-{name}", $"presets/theme-{name}.css");
    })
    .ToList();

var catalog = new CatalogDoc(
    SchemaVersion: 1,
    Library: new LibraryDoc(
        Name: "DB.Blazor.ShadcnUI",
        Version: version,
        Repository: "https://github.com/DenisPolagaev/DB.Blazor.ShadcnUI",
        Documentation: docsBase,
        Description: "shadcn/ui components, styles and blocks for Blazor Server, WebAssembly and MAUI Blazor."),
    Packages:
    [
        new("DB.Blazor.ShadcnUI", "Components, stylesheets and browser modules."),
        new("DB.Blazor.ShadcnUI.Blocks", "Ready-made page blocks (sidebars, logins, dashboards, marketing)."),
        new("DB.Blazor.ShadcnUI.Builder", "JSON page model and the three-pane page builder."),
        new("DB.Blazor.ShadcnUI.Icons.Lucide", "Lucide icon set provider."),
        new("DB.Blazor.ShadcnUI.Icons.Tabler", "Tabler icon set provider."),
        new("DB.Blazor.ShadcnUI.Icons.Hugeicons", "Hugeicons icon set provider."),
        new("DB.Blazor.ShadcnUI.Icons.Phosphor", "Phosphor icon set provider."),
        new("DB.Blazor.ShadcnUI.Icons.Remixicon", "Remixicon icon set provider."),
    ],
    Install: new InstallDoc(
        Package: "DB.Blazor.ShadcnUI",
        Version: version,
        Imports: "@using DB.Blazor.ShadcnUI.Components",
        Stylesheet: "<link rel=\"stylesheet\" href=\"_content/DB.Blazor.ShadcnUI/dp-shadcn.css\" />",
        PresetStylesheet: "<link rel=\"stylesheet\" href=\"_content/DB.Blazor.ShadcnUI/presets/theme-nova.css\" />",
        RootClass: "<html class=\"style-nova\">",
        ThemeProvider: "<ShadcnThemeProvider>",
        Toaster: "<Toaster />",
        DialogHost: "<DialogHost />",
        Command: "dotnet add package DB.Blazor.ShadcnUI"),
    Components: components,
    AiElements: aiElements,
    Guides: guides,
    Blocks: blocks,
    Charts: charts,
    Graphs: graphs,
    Examples: examples,
    Presets: presets);

var directory = Path.GetDirectoryName(output);
if (!string.IsNullOrEmpty(directory))
{
    Directory.CreateDirectory(directory);
}

var json = JsonSerializer.Serialize(catalog, jsonOptions);
await File.WriteAllTextAsync(output, json.ReplaceLineEndings("\n") + "\n");

Console.WriteLine($"Wrote {output} ({json.Length:N0} chars, {components.Count} components, {examples.Count} examples).");

// The lifecycle a component advertises in the catalogue and the registry. Everything shipped today
// is stable from the current package version; a release that previews or retires a slug overrides
// just that entry here, so the JSON gains `beta`/`deprecated` without touching the docs catalogue.
//
//   "old-table" => new ComponentLifecycle("deprecated", "0.6.0", "0.8.0", "data-table"),
static ComponentLifecycle LifecycleOf(string slug, string version) => slug switch
{
    _ => new ComponentLifecycle("stable", version),
};

static TypeDoc ToTypeDoc(Type type)
{
    var api = ComponentApi.For(type);
    return new TypeDoc(
        api.Name,
        api.DisplayName,
        type.FullName,
        api.Summary,
        api.Remarks,
        api.IsComponent,
        api.Parameters.Select(ToMember).ToList(),
        api.Events.Select(ToMember).ToList(),
        api.Properties.Select(ToMember).ToList(),
        api.Methods.Select(method => new MethodDoc(method.Name, method.Signature, method.Summary)).ToList());
}

static MemberDoc ToMember(ApiMember member) =>
    new(member.Name, member.Type, member.Default, member.Summary, member.Required, member.Inherited);

static IReadOnlyList<ExampleDoc> ReadExamples()
{
    // The generated ExampleCode type keeps its map private; the catalogue has no other way to
    // enumerate "Page|Title", and this is a build-time tool, not production code.
    var field = typeof(ExampleCode).GetField("Codes", BindingFlags.NonPublic | BindingFlags.Static);
    if (field?.GetValue(null) is not Dictionary<string, string> codes)
    {
        return [];
    }

    var examples = new List<ExampleDoc>(codes.Count);
    foreach (var (key, code) in codes)
    {
        var separator = key.IndexOf('|');
        if (separator <= 0 || separator == key.Length - 1)
        {
            continue;
        }

        examples.Add(new ExampleDoc(key[..separator], key[(separator + 1)..], code));
    }

    return examples;
}

internal sealed record CatalogDoc(
    int SchemaVersion,
    LibraryDoc Library,
    IReadOnlyList<PackageDoc> Packages,
    InstallDoc Install,
    IReadOnlyList<ComponentDoc> Components,
    IReadOnlyList<PageDoc> AiElements,
    IReadOnlyList<PageDoc> Guides,
    IReadOnlyList<BlockDoc> Blocks,
    IReadOnlyList<ChartDoc> Charts,
    IReadOnlyList<PageDoc> Graphs,
    IReadOnlyList<ExampleDoc> Examples,
    IReadOnlyList<PresetDoc> Presets);

internal sealed record LibraryDoc(string Name, string Version, string Repository, string Documentation, string Description);

internal sealed record PackageDoc(string Id, string Description);

internal sealed record InstallDoc(
    string Package,
    string Version,
    string Imports,
    string Stylesheet,
    string PresetStylesheet,
    string RootClass,
    string ThemeProvider,
    string Toaster,
    string DialogHost,
    string Command);

internal sealed record ComponentDoc(
    string Slug,
    string Name,
    string Description,
    string Group,
    string Status,
    string Since,
    string Deprecated,
    string Replacement,
    IReadOnlyList<TypeDoc> Types,
    string DocsUrl,
    string Accessibility,
    IReadOnlyList<KeyboardDoc> Keyboard);

/// <summary>
/// The migration stamps of one component: <c>Status</c> is <c>stable</c> or <c>beta</c>,
/// <c>Since</c> the package version the component first shipped in, <c>Deprecated</c> the version
/// that retired it (empty while supported) and <c>Replacement</c> the slug to use instead.
/// </summary>
internal sealed record ComponentLifecycle(
    string Status,
    string Since,
    string Deprecated = "",
    string Replacement = "");

internal sealed record KeyboardDoc(string Keys, string Action);

internal sealed record TypeDoc(
    string Name,
    string DisplayName,
    string? FullName,
    string? Summary,
    string? Remarks,
    bool IsComponent,
    IReadOnlyList<MemberDoc> Parameters,
    IReadOnlyList<MemberDoc> Events,
    IReadOnlyList<MemberDoc> Properties,
    IReadOnlyList<MethodDoc> Methods);

internal sealed record MemberDoc(
    string Name,
    string Type,
    string? Default,
    string? Summary,
    bool Required,
    bool Inherited);

internal sealed record MethodDoc(string Name, string Signature, string? Summary);

internal sealed record PageDoc(string Slug, string Name, string Description, string DocsUrl);

internal sealed record BlockDoc(string Slug, string Name, string Description, string Category, string DocsUrl);

internal sealed record ChartDoc(string Slug, string Name, string Type, bool FullWidth, string Component, string DocsUrl);

internal sealed record ExampleDoc(string Page, string Title, string Code);

internal sealed record PresetDoc(string Name, string Slug, string StyleClass, string Stylesheet);
