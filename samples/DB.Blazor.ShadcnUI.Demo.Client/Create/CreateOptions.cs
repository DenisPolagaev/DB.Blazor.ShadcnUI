using DB.Blazor.ShadcnUI;

namespace DB.Blazor.ShadcnUI.Demo.Client.Create;

/// <summary>The light and dark CSS variables of one registry theme.</summary>
/// <param name="Light">The <c>:root</c> variables.</param>
/// <param name="Dark">The <c>.dark</c> variables.</param>
public sealed record CreateThemeVars(
    IReadOnlyDictionary<string, string> Light,
    IReadOnlyDictionary<string, string> Dark)
{
    /// <summary>An empty theme (used when a name has no CSS data, such as the legacy <c>gray</c>).</summary>
    public static CreateThemeVars Empty { get; } = new(
        new Dictionary<string, string>(StringComparer.Ordinal),
        new Dictionary<string, string>(StringComparer.Ordinal));
}

/// <summary>One selectable theme with its display title and its CSS variables.</summary>
/// <param name="Name">The registry name used in preset codes and query strings.</param>
/// <param name="Title">The human-readable title.</param>
/// <param name="Vars">The theme's CSS variables.</param>
public sealed record CreateThemeOption(string Name, string Title, CreateThemeVars Vars);

/// <summary>One selectable font.</summary>
/// <param name="Value">The registry id, for example <c>dm-sans</c>.</param>
/// <param name="Title">The display name, for example <c>DM Sans</c>.</param>
/// <param name="Type">The family class: <c>sans</c>, <c>serif</c> or <c>mono</c>.</param>
/// <param name="Family">The CSS family stack, for example <c>'DM Sans Variable', sans-serif</c>.</param>
public sealed record CreateFontOption(string Value, string Title, string Type, string Family)
{
    /// <summary>The Google Fonts family name (defaults to <see cref="Title"/>).</summary>
    public string? GoogleFamily { get; init; }

    /// <summary>The weights the family ships, when it is not a variable font.</summary>
    public IReadOnlyList<string>? Weight { get; init; }
}

/// <summary>A value/label pair for the customizer pickers.</summary>
/// <param name="Value">The value written to the URL and the preset code.</param>
/// <param name="Label">The label shown in the picker.</param>
public sealed record CreateOption(string Value, string Label);

/// <summary>The project templates the "Get Code" dialog can generate.</summary>
public static class CreateTemplates
{
    /// <summary>Blazor Server / interactive server (the default).</summary>
    public const string BlazorServer = "blazor-server";

    /// <summary>Blazor WebAssembly standalone.</summary>
    public const string BlazorWebAssembly = "blazor-wasm";

    /// <summary>.NET MAUI Blazor Hybrid.</summary>
    public const string MauiBlazor = "maui-blazor";

    /// <summary>Every template, in menu order.</summary>
    public static readonly IReadOnlyList<CreateOption> All =
    [
        new(BlazorServer, "Blazor Server"),
        new(BlazorWebAssembly, "Blazor WebAssembly"),
        new(MauiBlazor, "MAUI Blazor"),
    ];

    /// <summary>The display label of <paramref name="value"/>.</summary>
    public static string Label(string? value) =>
        All.FirstOrDefault(option => string.Equals(option.Value, value, StringComparison.Ordinal))?.Label
        ?? All[0].Label;

    /// <summary>True when <paramref name="value"/> is a known template.</summary>
    public static bool IsKnown(string? value) =>
        All.Any(option => string.Equals(option.Value, value, StringComparison.Ordinal));
}

/// <summary>
/// The display catalogs shared by the Create page, its customizer and its tests. The CSS data stays
/// in the host (the demo's <c>DesignSystemThemes</c>); this type only carries names and labels.
/// </summary>
public static class CreateOptions
{
    /// <summary>The eight style presets.</summary>
    public static readonly IReadOnlyList<CreateOption> Styles =
    [
        new("nova", "Nova"),
        new("vega", "Vega"),
        new("maia", "Maia"),
        new("lyra", "Lyra"),
        new("mira", "Mira"),
        new("luma", "Luma"),
        new("sera", "Sera"),
        new("rhea", "Rhea"),
    ];

    /// <summary>The seven base colors.</summary>
    public static readonly IReadOnlyList<CreateOption> BaseColors =
    [
        new("neutral", "Neutral"),
        new("stone", "Stone"),
        new("zinc", "Zinc"),
        new("mauve", "Mauve"),
        new("olive", "Olive"),
        new("mist", "Mist"),
        new("taupe", "Taupe"),
    ];

    /// <summary>The five icon libraries.</summary>
    public static readonly IReadOnlyList<CreateOption> IconLibraries =
    [
        new("lucide", "Lucide"),
        new("hugeicons", "Hugeicons"),
        new("tabler", "Tabler"),
        new("phosphor", "Phosphor"),
        new("remixicon", "Remix Icon"),
    ];

    /// <summary>The radius choices.</summary>
    public static readonly IReadOnlyList<CreateOption> Radii =
    [
        new("default", "Default"),
        new("none", "None"),
        new("small", "Small"),
        new("medium", "Medium"),
        new("large", "Large"),
    ];

    /// <summary>The menu accent choices.</summary>
    public static readonly IReadOnlyList<CreateOption> MenuAccents =
    [
        new("subtle", "Subtle"),
        new("bold", "Bold"),
    ];

    /// <summary>The menu color choices.</summary>
    public static readonly IReadOnlyList<CreateOption> MenuColors =
    [
        new("default", "Default / Solid"),
        new("default-translucent", "Default / Translucent"),
        new("inverted", "Inverted / Solid"),
        new("inverted-translucent", "Inverted / Translucent"),
    ];

    /// <summary>The default font catalog, used when the host passes none.</summary>
    public static readonly IReadOnlyList<CreateFontOption> Fonts = BuildFonts();

    /// <summary>The menu item labels for the three preview compositions.</summary>
    public static readonly IReadOnlyList<CreateOption> PreviewItems =
    [
        new("preview", "01"),
        new("preview-02", "02"),
        new("preview-03", "03"),
    ];

    /// <summary>The label of <paramref name="value"/> in <paramref name="options"/>.</summary>
    public static string LabelOf(IReadOnlyList<CreateOption> options, string? value) =>
        options.FirstOrDefault(option => string.Equals(option.Value, value, StringComparison.Ordinal))?.Label
        ?? value
        ?? string.Empty;

    /// <summary>The title of a style preset.</summary>
    public static string StyleTitle(string? value) => LabelOf(Styles, value);

    /// <summary>The title of a base color.</summary>
    public static string BaseColorTitle(string? value) => LabelOf(BaseColors, value);

    /// <summary>The title of an icon library.</summary>
    public static string IconLibraryTitle(string? value) => LabelOf(IconLibraries, value);

    /// <summary>The label of a radius.</summary>
    public static string RadiusLabel(string? value) => LabelOf(Radii, value);

    /// <summary>The label of a menu accent.</summary>
    public static string MenuAccentLabel(string? value) => LabelOf(MenuAccents, value);

    /// <summary>The label of a menu color.</summary>
    public static string MenuColorLabel(string? value) => LabelOf(MenuColors, value);

    /// <summary>The font with <paramref name="value"/> in <paramref name="fonts"/>.</summary>
    public static CreateFontOption? FindFont(IReadOnlyList<CreateFontOption> fonts, string? value) =>
        fonts.FirstOrDefault(font => string.Equals(font.Value, value, StringComparison.Ordinal));

    /// <summary>The resolved icon set for <paramref name="value"/>.</summary>
    public static ShadcnIconLibrary ToIconLibrary(string? value) => value switch
    {
        "tabler" => ShadcnIconLibrary.Tabler,
        "hugeicons" => ShadcnIconLibrary.Hugeicons,
        "phosphor" => ShadcnIconLibrary.Phosphor,
        "remixicon" => ShadcnIconLibrary.Remixicon,
        _ => ShadcnIconLibrary.Lucide,
    };

    private static IReadOnlyList<CreateFontOption> BuildFonts()
    {
        var titles = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["inter"] = "Inter",
            ["noto-sans"] = "Noto Sans",
            ["nunito-sans"] = "Nunito Sans",
            ["figtree"] = "Figtree",
            ["roboto"] = "Roboto",
            ["raleway"] = "Raleway",
            ["dm-sans"] = "DM Sans",
            ["public-sans"] = "Public Sans",
            ["outfit"] = "Outfit",
            ["jetbrains-mono"] = "JetBrains Mono",
            ["geist"] = "Geist",
            ["geist-mono"] = "Geist Mono",
            ["lora"] = "Lora",
            ["merriweather"] = "Merriweather",
            ["playfair-display"] = "Playfair Display",
            ["noto-serif"] = "Noto Serif",
            ["roboto-slab"] = "Roboto Slab",
            ["oxanium"] = "Oxanium",
            ["manrope"] = "Manrope",
            ["space-grotesk"] = "Space Grotesk",
            ["montserrat"] = "Montserrat",
            ["ibm-plex-sans"] = "IBM Plex Sans",
            ["source-sans-3"] = "Source Sans 3",
            ["instrument-sans"] = "Instrument Sans",
            ["eb-garamond"] = "EB Garamond",
            ["instrument-serif"] = "Instrument Serif",
        };

        string[] serif = ["noto-serif", "roboto-slab", "merriweather", "lora", "playfair-display", "eb-garamond", "instrument-serif"];
        string[] mono = ["jetbrains-mono", "geist-mono"];

        return PresetCodec.Fonts
            .Select(value =>
            {
                var type = mono.Contains(value) ? "mono" : serif.Contains(value) ? "serif" : "sans";
                var title = titles.TryGetValue(value, out var known) ? known : TitleCase(value);
                var suffix = type == "mono" ? "monospace" : type;
                return new CreateFontOption(value, title, type, $"'{title} Variable', {suffix}");
            })
            .ToList();
    }

    private static string TitleCase(string value) =>
        string.Join(' ', value.Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
}
