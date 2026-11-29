namespace DB.Blazor.ShadcnUI.Demo.Client.Typeset;

/// <summary>One value/label pair rendered by a typeset picker.</summary>
/// <param name="Value">The value carried in the URL.</param>
/// <param name="Label">The label shown in the picker and on its trigger.</param>
/// <param name="Group">Optional group label (the font pickers group by family class).</param>
/// <param name="Width">The preview <c>max-width</c> for measure options; <c>null</c> otherwise.</param>
public sealed record TypesetOption(string Value, string Label, string? Group = null, string? Width = null);

/// <summary>
/// The typeset page state, mirroring the upstream <c>lib/search-params.ts</c> param model: every
/// param is a string with a default, invalid values fall back to it, and the whole state
/// serializes to a query string.
/// </summary>
public sealed record TypesetSearchParams
{
    /// <summary>The sentinel a heading font uses to inherit the body font.</summary>
    public const string Inherit = "inherit";

    /// <summary>The default item (fixture).</summary>
    public const string DefaultItem = "docs";

    /// <summary>The default body font.</summary>
    public const string DefaultBody = "geist";

    /// <summary>The default heading font.</summary>
    public const string DefaultHeading = Inherit;

    /// <summary>The default mono font.</summary>
    public const string DefaultMono = "geist-mono";

    /// <summary>The default size, in CSS pixels.</summary>
    public const string DefaultScale = "15";

    /// <summary>The default measure, in <c>ch</c>.</summary>
    public const string DefaultMeasure = "80";

    /// <summary>The default flow.</summary>
    public const string DefaultFlow = "1.25em";

    /// <summary>The default leading.</summary>
    public const string DefaultLeading = "1.75";

    /// <summary>The body font id.</summary>
    public string Body { get; init; } = DefaultBody;

    /// <summary>The heading font id, or <see cref="Inherit"/>.</summary>
    public string Heading { get; init; } = DefaultHeading;

    /// <summary>The mono font id.</summary>
    public string Mono { get; init; } = DefaultMono;

    /// <summary>The base size, in CSS pixels.</summary>
    public string Scale { get; init; } = DefaultScale;

    /// <summary>The measure, in <c>ch</c>.</summary>
    public string Measure { get; init; } = DefaultMeasure;

    /// <summary>The vertical flow between blocks.</summary>
    public string Flow { get; init; } = DefaultFlow;

    /// <summary>The line height multiplier.</summary>
    public string Leading { get; init; } = DefaultLeading;

    /// <summary>The rendered fixture.</summary>
    public string Item { get; init; } = DefaultItem;

    /// <summary>Whether the preview renders in dark mode.</summary>
    public bool Dark { get; init; }

    /// <summary>All defaults, the reset target.</summary>
    public static TypesetSearchParams Default { get; } = new();

    /// <summary>The sizes offered by the customizer.</summary>
    public static readonly IReadOnlyList<TypesetOption> Sizes =
    [
        new("14", "14px"),
        new("15", "15px"),
        new("16", "16px"),
        new("18", "18px"),
    ];

    /// <summary>The leadings offered by the customizer.</summary>
    public static readonly IReadOnlyList<TypesetOption> Leadings =
    [
        new("1.6", "Tight (1.6)"),
        new("1.75", "Regular (1.75)"),
        new("1.9", "Loose (1.9)"),
    ];

    /// <summary>The flows offered by the customizer.</summary>
    public static readonly IReadOnlyList<TypesetOption> Flows =
    [
        new("1em", "Compact (1em)"),
        new("1.25em", "Regular (1.25em)"),
        new("2em", "Airy (2em)"),
    ];

    /// <summary>The measures offered by the customizer; each carries its preview width.</summary>
    public static readonly IReadOnlyList<TypesetOption> Measures =
    [
        new("60", "60ch", Width: "28em"),
        new("70", "70ch", Width: "33em"),
        new("80", "80ch", Width: "37em"),
        new("90", "90ch", Width: "42em"),
    ];

    /// <summary>The fixtures offered by the content switcher.</summary>
    public static readonly IReadOnlyList<TypesetOption> Contents =
        TypesetFixtures.Contents.Select(content => new TypesetOption(content.Value, content.Label)).ToArray();

    /// <summary>
    /// The pickable fonts. Upstream keeps display faces that read poorly as body text out of
    /// typeset; the same three are excluded here.
    /// </summary>
    public static readonly IReadOnlyList<TypesetFontDefinition> Fonts =
        TypesetFontDefinitions.All
            .Where(font => font.Name is not ("instrument-serif" or "eb-garamond" or "playfair-display"))
            .ToArray();

    /// <summary>Every font, grouped by family class for the pickers.</summary>
    public static readonly IReadOnlyList<TypesetOption> FontOptions =
        Fonts.Select(font => new TypesetOption(font.Name, font.Title, GroupLabel(font.Type))).ToArray();

    /// <summary>The heading picker: inherit first, then every font.</summary>
    public static readonly IReadOnlyList<TypesetOption> HeadingOptions =
    [
        new(Inherit, "Inherit body"),
        .. FontOptions,
    ];

    /// <summary>The preview name of the state, <c>typeset-&lt;item&gt;</c>.</summary>
    public string PresetName => $"typeset-{Item}";

    /// <summary>The font the headings actually use (the body font when inheriting).</summary>
    public string HeadingFontId => Heading == Inherit ? Body : Heading;

    /// <summary>The preview <c>max-width</c> for the current measure.</summary>
    public string MeasureWidth =>
        Measures.FirstOrDefault(option => option.Value == Measure)?.Width ?? "37em";

    /// <summary>Parses the query string of a URL (or a bare query such as <c>scale=18</c>).</summary>
    /// <param name="query">The URL, the query with or without <c>?</c>, or <c>null</c>.</param>
    /// <returns>A state where every absent or invalid value is its default.</returns>
    public static TypesetSearchParams Parse(string? query)
    {
        var values = ReadQuery(query);

        return new TypesetSearchParams
        {
            Body = CoerceFont(values.GetValueOrDefault("body"), DefaultBody),
            Heading = CoerceHeading(values.GetValueOrDefault("heading")),
            Mono = CoerceFont(values.GetValueOrDefault("mono"), DefaultMono),
            Scale = Coerce(Sizes.Select(option => option.Value), values.GetValueOrDefault("scale"), DefaultScale),
            Measure = Coerce(Measures.Select(option => option.Value), values.GetValueOrDefault("measure"), DefaultMeasure),
            Flow = Coerce(Flows.Select(option => option.Value), values.GetValueOrDefault("flow"), DefaultFlow),
            Leading = Coerce(Leadings.Select(option => option.Value), values.GetValueOrDefault("leading"), DefaultLeading),
            Item = CoerceItem(values.GetValueOrDefault("item")),
            Dark = string.Equals(values.GetValueOrDefault("dark"), "true", StringComparison.Ordinal),
        };
    }

    /// <summary>Serializes the state to a query string, without the leading <c>?</c>.</summary>
    /// <param name="includeItem">Whether to emit <c>item</c> (the preview route carries it in its path).</param>
    public string ToQueryString(bool includeItem = true)
    {
        var parts = new List<string>(9)
        {
            $"body={Escape(Body)}",
            $"heading={Escape(Heading)}",
            $"mono={Escape(Mono)}",
            $"scale={Escape(Scale)}",
            $"measure={Escape(Measure)}",
            $"flow={Escape(Flow)}",
            $"leading={Escape(Leading)}",
        };

        if (includeItem)
        {
            parts.Add($"item={Escape(Item)}");
        }

        if (Dark)
        {
            parts.Add("dark=true");
        }

        return string.Join("&", parts);
    }

    /// <summary>The preview iframe URL for the state.</summary>
    public string ToPreviewUrl() => $"/preview/typeset/{Escape(Item)}?{ToQueryString(includeItem: false)}";

    /// <summary>Appends the serialized state to a base path.</summary>
    public string ToUrl(string path) => $"{path}?{ToQueryString()}";

    /// <summary>The definition of the font with <paramref name="id"/>, or <c>null</c>.</summary>
    public static TypesetFontDefinition? FindFont(string? id) => TypesetFontDefinitions.Find(id);

    /// <summary>
    /// The CSS font stack for a font id. Google Fonts exposes the static family name (no
    /// "Variable" suffix), so the stack starts with that name and keeps the upstream fallback.
    /// </summary>
    public static string FontStack(string? id)
    {
        var font = FindFont(id);
        if (font is null)
        {
            return "ui-sans-serif, system-ui, sans-serif";
        }

        var comma = font.Family.IndexOf(',', StringComparison.Ordinal);
        var fallback = comma < 0 ? "sans-serif" : font.Family[(comma + 1)..].Trim();
        return $"'{font.GoogleFamily()}', {fallback}";
    }

    /// <summary>True when <paramref name="value"/> is a pickable font id.</summary>
    public static bool IsFont(string? value) => Fonts.Any(font => font.Name == value);

    /// <summary>Coerces a font id to a pickable one, or <paramref name="fallback"/>.</summary>
    public static string CoerceFont(string? value, string fallback) => IsFont(value) ? value! : fallback;

    /// <summary>Coerces a heading font id (including <c>inherit</c>) to an accepted one.</summary>
    public static string CoerceHeading(string? value) =>
        value == Inherit || IsFont(value) ? value! : DefaultHeading;

    /// <summary>Coerces a content id to one of the fixtures.</summary>
    public static string CoerceItem(string? value) =>
        Contents.Any(content => content.Value == value) ? value! : DefaultItem;

    private static string Coerce(IEnumerable<string> allowed, string? value, string fallback) =>
        value is not null && allowed.Contains(value, StringComparer.Ordinal) ? value : fallback;

    private static string GroupLabel(string type) => type switch
    {
        "serif" => "Serif",
        "mono" => "Mono",
        _ => "Sans",
    };

    private static string Escape(string value) => Uri.EscapeDataString(value);

    private static Dictionary<string, string> ReadQuery(string? query)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(query))
        {
            return values;
        }

        var text = query;
        var question = text.IndexOf('?', StringComparison.Ordinal);
        if (question >= 0)
        {
            text = text[(question + 1)..];
        }

        var hash = text.IndexOf('#', StringComparison.Ordinal);
        if (hash >= 0)
        {
            text = text[..hash];
        }

        foreach (var pair in text.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);
            var key = separator < 0 ? pair : pair[..separator];
            var value = separator < 0 ? string.Empty : pair[(separator + 1)..];
            values[Uri.UnescapeDataString(key)] = Uri.UnescapeDataString(value.Replace("+", " ", StringComparison.Ordinal));
        }

        return values;
    }
}
