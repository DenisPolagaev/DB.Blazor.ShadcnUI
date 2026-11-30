using System.Globalization;
using System.Text;
using DB.Blazor.ShadcnUI;

namespace DB.Blazor.ShadcnUI.Demo.Client.Create;

/// <summary>
/// The complete state of the Create (design-system builder) page. It is the C# counterpart of the
/// upstream <c>DesignSystemSearchParams</c>: the ten visual choices packed into a preset code plus
/// the non-visual query parameters (<c>base</c>, <c>item</c>, <c>template</c>, <c>rtl</c>,
/// <c>pointer</c>, <c>size</c>, <c>custom</c>).
/// </summary>
/// <remarks>
/// The record is immutable: every change produces a new value, which keeps undo/redo snapshots and
/// Blazor's parameter diffing trivial. <see cref="Normalized"/> applies exactly the upstream rules.
/// </remarks>
public sealed record CreateState
{
    /// <summary>The base color names: the seven themes that can be a base color.</summary>
    public static readonly IReadOnlyList<string> BaseColors =
        CreateOptions.BaseColors.Select(option => option.Value).ToArray();

    /// <summary>The visual presets that lock the radius to <c>none</c>.</summary>
    private static readonly string[] RadiusLockedStyles = ["lyra", "sera"];

    /// <summary>The default state: <c>nova</c>, neutral, Inter, Lucide, <c>b0</c>.</summary>
    public static CreateState Default { get; } = FromPreset(PresetCodec.Default);

    /// <summary>The design-system preset code (always re-encoded, never a stale URL value).</summary>
    public string Preset => PresetCodec.Encode(ToPreset());

    /// <summary>The architectural base; the Blazor port only ships <c>radix</c>.</summary>
    public string Base { get; init; } = "radix";

    /// <summary>The preview composition: <c>preview</c>, <c>preview-02</c> or <c>preview-03</c>.</summary>
    public string Item { get; init; } = "preview-02";

    /// <summary>The icon library: <c>lucide</c>, <c>hugeicons</c>, <c>tabler</c>, <c>phosphor</c> or <c>remixicon</c>.</summary>
    public string IconLibrary { get; init; } = PresetCodec.Default.IconLibrary;

    /// <summary>The component style: <c>nova</c>, <c>vega</c>, <c>maia</c>, <c>lyra</c>, <c>mira</c>, <c>luma</c>, <c>sera</c> or <c>rhea</c>.</summary>
    public string Style { get; init; } = PresetCodec.Default.Style;

    /// <summary>The color theme.</summary>
    public string Theme { get; init; } = PresetCodec.Default.Theme;

    /// <summary>The chart color theme.</summary>
    public string ChartColor { get; init; } = PresetCodec.Default.ChartColor;

    /// <summary>The body font id.</summary>
    public string Font { get; init; } = PresetCodec.Default.Font;

    /// <summary>The heading font id, or <c>inherit</c> to follow the body font.</summary>
    public string FontHeading { get; init; } = PresetCodec.Default.FontHeading;

    /// <summary>The base color.</summary>
    public string BaseColor { get; init; } = PresetCodec.Default.BaseColor;

    /// <summary><c>subtle</c> or <c>bold</c> menu accent.</summary>
    public string MenuAccent { get; init; } = PresetCodec.Default.MenuAccent;

    /// <summary>The menu color / surface combination.</summary>
    public string MenuColor { get; init; } = PresetCodec.Default.MenuColor;

    /// <summary>The radius choice.</summary>
    public string Radius { get; init; } = PresetCodec.Default.Radius;

    /// <summary>The project template used by "Get Code".</summary>
    public string Template { get; init; } = CreateTemplates.BlazorServer;

    /// <summary>Renders the preview right-to-left.</summary>
    public bool Rtl { get; init; }

    /// <summary>Uses a pointer cursor on buttons in the preview.</summary>
    public bool Pointer { get; init; }

    /// <summary>Renders the preview in dark mode (the mode switch in the preview corner).</summary>
    public bool Dark { get; init; }

    /// <summary>The iframe zoom percentage (upstream <c>size</c>).</summary>
    public int Size { get; init; } = 100;

    /// <summary>Upstream's custom-edit flag, kept so URLs round-trip.</summary>
    public bool Custom { get; init; }

    /// <summary>The current <c>style-*</c> root class.</summary>
    public string StyleClass => $"style-{Style}";

    /// <summary>The current <c>base-color-*</c> root class.</summary>
    public string BaseColorClass => $"base-color-{BaseColor}";

    /// <summary>The themes selectable for <paramref name="baseColor"/> (the base color itself plus every non-base-color theme).</summary>
    public static IReadOnlyList<string> ThemesFor(string baseColor) =>
        PresetCodec.Themes
            .Where(theme => string.Equals(theme, baseColor, StringComparison.Ordinal) || !BaseColors.Contains(theme))
            .ToArray();

    /// <summary>True when <paramref name="theme"/> can be used with <paramref name="baseColor"/>.</summary>
    public static bool IsValidThemeFor(string? baseColor, string? theme)
    {
        if (string.IsNullOrEmpty(theme) || !PresetCodec.Themes.Contains(theme))
        {
            return false;
        }

        return string.Equals(theme, baseColor, StringComparison.Ordinal) || !BaseColors.Contains(theme);
    }

    /// <summary>The fallback theme for a base color: the first available theme in wire order.</summary>
    public static string FallbackTheme(string baseColor) => ThemesFor(baseColor).FirstOrDefault() ?? baseColor;

    /// <summary>The ten visual choices as a preset code payload.</summary>
    public PresetConfig ToPreset() => new(
        Style,
        BaseColor,
        Theme,
        ChartColor,
        IconLibrary,
        Font,
        FontHeading == Font ? "inherit" : FontHeading,
        Radius,
        MenuAccent,
        MenuColor);

    /// <summary>A state carrying the decoded values of <paramref name="config"/> (and the defaults for everything else).</summary>
    public static CreateState FromPreset(PresetConfig config) => new()
    {
        Style = config.Style,
        BaseColor = config.BaseColor,
        Theme = config.Theme,
        ChartColor = config.ChartColor,
        IconLibrary = config.IconLibrary,
        Font = config.Font,
        FontHeading = config.FontHeading,
        Radius = config.Radius,
        MenuAccent = config.MenuAccent,
        MenuColor = config.MenuColor,
    };

    /// <summary>Loads a preset code over the visual choices, keeping the non-visual parameters.</summary>
    /// <returns>The normalized state, or the unchanged state when the code is invalid.</returns>
    public CreateState LoadPreset(string? code)
    {
        var config = PresetCodec.Decode(code);
        return config is null ? this : (this with
        {
            Style = config.Style,
            BaseColor = config.BaseColor,
            Theme = config.Theme,
            ChartColor = config.ChartColor,
            IconLibrary = config.IconLibrary,
            Font = config.Font,
            FontHeading = config.FontHeading,
            Radius = config.Radius,
            MenuAccent = config.MenuAccent,
            MenuColor = config.MenuColor,
        }).Normalized();
    }

    /// <summary>Normalizes a pasted preset input: a bare code or a <c>--preset CODE</c> snippet.</summary>
    public static string? ParsePresetInput(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var input = value.Trim();
        const string flag = "--preset";
        if (input.StartsWith(flag, StringComparison.OrdinalIgnoreCase))
        {
            input = input[flag.Length..].Trim();
        }

        return PresetCodec.IsPresetCode(input) ? input : null;
    }

    /// <summary>Applies the upstream normalization rules and returns the corrected state.</summary>
    public CreateState Normalized()
    {
        var state = this;

        state = state with
        {
            Style = Known(PresetCodec.Styles, state.Style, PresetCodec.Default.Style),
            // The Blazor port ships the Radix base only; other upstream bases collapse to it.
            Base = "radix",
            Item = string.IsNullOrWhiteSpace(state.Item) ? "preview-02" : state.Item.Trim(),
            BaseColor = Known(PresetCodec.BaseColors, state.BaseColor, PresetCodec.Default.BaseColor),
            Theme = Known(PresetCodec.Themes, state.Theme, PresetCodec.Default.Theme),
            ChartColor = Known(PresetCodec.Themes, state.ChartColor, PresetCodec.Default.ChartColor),
            IconLibrary = Known(PresetCodec.IconLibraries, state.IconLibrary, PresetCodec.Default.IconLibrary),
            Font = Known(PresetCodec.Fonts, state.Font, PresetCodec.Default.Font),
            Radius = Known(PresetCodec.Radii, state.Radius, PresetCodec.Default.Radius),
            MenuAccent = Known(PresetCodec.MenuAccents, state.MenuAccent, PresetCodec.Default.MenuAccent),
            MenuColor = Known(PresetCodec.MenuColors, state.MenuColor, PresetCodec.Default.MenuColor),
            Template = CreateTemplates.IsKnown(state.Template) ? state.Template : CreateTemplates.BlazorServer,
            Size = state.Size <= 0 ? 100 : state.Size,
        };

        // Persist "same as body" as an explicit inherit sentinel so a later body-font change is not
        // frozen into a concrete heading font.
        state = state with
        {
            FontHeading = ResolveFontHeading(state.Font, state.FontHeading),
        };

        // Validate the theme and the chart color against the base color.
        if (!IsValidThemeFor(state.BaseColor, state.Theme) || !IsValidThemeFor(state.BaseColor, state.ChartColor))
        {
            var fallback = FallbackTheme(state.BaseColor);
            state = state with
            {
                Theme = IsValidThemeFor(state.BaseColor, state.Theme) ? state.Theme : fallback,
                ChartColor = IsValidThemeFor(state.BaseColor, state.ChartColor) ? state.ChartColor : fallback,
            };
        }

        // A bold accent needs an opaque surface.
        if (state.MenuAccent == "bold" && IsTranslucentMenu(state.MenuColor))
        {
            state = state with { MenuAccent = "subtle" };
        }

        // The lyra and sera styles own their radius; rhea has no large radius.
        state = state with
        {
            Radius = NormalizeRadius(state.Style, state.Radius),
        };

        return EqualityComparer<CreateState>.Default.Equals(state, this) ? this : state;
    }

    /// <summary>True for the two translucent menu surfaces.</summary>
    public static bool IsTranslucentMenu(string? menuColor) =>
        menuColor is "default-translucent" or "inverted-translucent";

    /// <summary>The effective radius value after the style rules (<c>lyra</c>/<c>sera</c> force <c>none</c>).</summary>
    public static string EffectiveRadius(CreateState state) =>
        RadiusLockedStyles.Contains(state.Style) ? "none" : state.Radius;

    /// <summary>A random state that is normalized like any other change.</summary>
    public CreateState Randomize(Random? random = null)
    {
        random ??= Random.Shared;

        for (var attempt = 0; attempt < 12; attempt++)
        {
            var baseColor = Pick(random, BaseColors);
            var theme = Pick(random, ThemesFor(baseColor));
            var chartColor = Pick(random, ThemesFor(baseColor));
            var font = Pick(random, PresetCodec.Fonts);
            var menuColor = Pick(random, PresetCodec.MenuColors);
            var menuAccent = IsTranslucentMenu(menuColor) ? "subtle" : Pick(random, PresetCodec.MenuAccents);
            var fontHeading = random.Next(10) < 7 ? "inherit" : Pick(random, PresetCodec.Fonts);

            var candidate = (this with
            {
                Style = Pick(random, PresetCodec.Styles),
                BaseColor = baseColor,
                Theme = theme,
                ChartColor = chartColor,
                Font = font,
                FontHeading = fontHeading,
                Radius = Pick(random, PresetCodec.Radii),
                IconLibrary = Pick(random, PresetCodec.IconLibraries),
                MenuAccent = menuAccent,
                MenuColor = menuColor,
            }).Normalized();

            if (!string.Equals(candidate.Preset, Preset, StringComparison.Ordinal))
            {
                return candidate;
            }
        }

        return Default;
    }

    /// <summary>The default state (the <c>b0</c> preset).</summary>
    public CreateState Reset() => Default;

    /// <summary>Serializes the state exactly like the upstream serializer: a preset code plus non-default extras.</summary>
    /// <param name="includeTemplate">
    /// When false the <c>template</c> key is omitted; the preview iframe uses this so switching the
    /// "Get Code" template does not reload the preview document.
    /// </param>
    public string ToQueryString(bool includeTemplate = true)
    {
        var builder = new StringBuilder();
        builder.Append("?preset=").Append(Uri.EscapeDataString(Preset));

        AppendIf(builder, "base", Base, "radix");
        AppendIf(builder, "item", Item, "preview-02");
        if (includeTemplate)
        {
            AppendIf(builder, "template", Template, CreateTemplates.BlazorServer);
        }

        if (Rtl)
        {
            builder.Append("&rtl=true");
        }

        if (Pointer)
        {
            builder.Append("&pointer=true");
        }

        if (Dark)
        {
            builder.Append("&dark=true");
        }

        if (Size != 100)
        {
            builder.Append("&size=").Append(Size.ToString(CultureInfo.InvariantCulture));
        }

        if (Custom)
        {
            builder.Append("&custom=true");
        }

        return builder.ToString();
    }

    /// <summary>
    /// Parses the create-page query string. A valid <c>preset</c> code supplies the visual choices
    /// (with explicit <c>chartColor</c>/<c>fontHeading</c> overrides, like upstream), the other
    /// keys carry the non-visual parameters.
    /// </summary>
    public static CreateState Parse(string? queryString)
    {
        var query = ParseQuery(queryString);
        var state = Default;

        var decoded = PresetCodec.Decode(Get(query, "preset"));
        if (decoded is not null)
        {
            state = FromPreset(decoded);
            if (query.ContainsKey("chartColor"))
            {
                state = state with { ChartColor = query["chartColor"] ?? state.ChartColor };
            }

            if (query.ContainsKey("fontHeading"))
            {
                state = state with { FontHeading = query["fontHeading"] ?? state.FontHeading };
            }
        }
        else
        {
            state = state with
            {
                Style = Get(query, "style") ?? state.Style,
                BaseColor = Get(query, "baseColor") ?? state.BaseColor,
                Theme = Get(query, "theme") ?? state.Theme,
                ChartColor = Get(query, "chartColor") ?? state.ChartColor,
                IconLibrary = Get(query, "iconLibrary") ?? state.IconLibrary,
                Font = Get(query, "font") ?? state.Font,
                FontHeading = Get(query, "fontHeading") ?? state.FontHeading,
                Radius = Get(query, "radius") ?? state.Radius,
                MenuAccent = Get(query, "menuAccent") ?? state.MenuAccent,
                MenuColor = Get(query, "menuColor") ?? state.MenuColor,
            };
        }

        return (state with
        {
            Base = Get(query, "base") ?? state.Base,
            Item = Get(query, "item") ?? state.Item,
            Template = Get(query, "template") ?? state.Template,
            Rtl = ParseBoolean(Get(query, "rtl")),
            Pointer = ParseBoolean(Get(query, "pointer")),
            Dark = ParseBoolean(Get(query, "dark")),
            Size = ParseInteger(Get(query, "size")) ?? state.Size,
            Custom = ParseBoolean(Get(query, "custom")),
        }).Normalized();
    }

    private static string ResolveFontHeading(string font, string fontHeading)
    {
        if (string.Equals(fontHeading, font, StringComparison.Ordinal))
        {
            return "inherit";
        }

        if (string.Equals(fontHeading, "inherit", StringComparison.Ordinal))
        {
            return "inherit";
        }

        return PresetCodec.Fonts.Contains(fontHeading) ? fontHeading : "inherit";
    }

    private static string NormalizeRadius(string style, string radius)
    {
        if (RadiusLockedStyles.Contains(style) && radius != "none")
        {
            return "none";
        }

        if (style == "rhea" && radius == "large")
        {
            return "default";
        }

        return radius;
    }

    private static string Known(IReadOnlyList<string> values, string? value, string fallback) =>
        value is not null && values.Contains(value) ? value : fallback;

    private static T Pick<T>(Random random, IReadOnlyList<T> values) => values[random.Next(values.Count)];

    private static void AppendIf(StringBuilder builder, string key, string value, string fallback)
    {
        if (!string.Equals(value, fallback, StringComparison.Ordinal))
        {
            builder.Append('&').Append(key).Append('=').Append(Uri.EscapeDataString(value));
        }
    }

    private static Dictionary<string, string?> ParseQuery(string? queryString)
    {
        var query = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(queryString))
        {
            return query;
        }

        var text = queryString.Trim();
        if (text.StartsWith('?'))
        {
            text = text[1..];
        }

        foreach (var pair in text.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            if (separator < 0)
            {
                query[Decode(pair)] = string.Empty;
                continue;
            }

            var key = Decode(pair[..separator]);
            var value = Decode(pair[(separator + 1)..]);
            if (key.Length > 0)
            {
                query[key] = value;
            }
        }

        return query;

        static string Decode(string value) =>
            Uri.UnescapeDataString(value.Replace('+', ' '));
    }

    private static string? Get(Dictionary<string, string?> query, string key) =>
        query.TryGetValue(key, out var value) && value is not null && value.Length > 0 ? value : null;

    private static bool ParseBoolean(string? value) =>
        value is not null && (value.Equals("true", StringComparison.OrdinalIgnoreCase) || value == "1");

    private static int? ParseInteger(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
}

/// <summary>
/// The undo/redo stack of the Create page: snapshots of committed states, at most
/// <see cref="Capacity"/> entries. It is the C# counterpart of upstream's <c>HistoryProvider</c>,
/// which diffs the settled preset code instead of raw intermediate params.
/// </summary>
public sealed class CreateHistory
{
    /// <summary>How many undo steps are kept.</summary>
    public const int Capacity = 50;

    private readonly List<CreateState> _undo = [];
    private readonly List<CreateState> _redo = [];

    /// <summary>True when there is a previous state to restore.</summary>
    public bool CanUndo => _undo.Count > 0;

    /// <summary>True when an undone state can be re-applied.</summary>
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Records <paramref name="previous"/> as an undo step and clears the redo stack.</summary>
    public void Record(CreateState previous)
    {
        if (_undo.Count > 0 && Equals(_undo[^1], previous))
        {
            return;
        }

        _undo.Add(previous);
        if (_undo.Count > Capacity)
        {
            _undo.RemoveAt(0);
        }

        _redo.Clear();
    }

    /// <summary>Moves <paramref name="current"/> to the redo stack and returns the previous state.</summary>
    public CreateState? Undo(CreateState current)
    {
        if (_undo.Count == 0)
        {
            return null;
        }

        var previous = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(current);
        return previous;
    }

    /// <summary>Moves <paramref name="current"/> to the undo stack and returns the next state.</summary>
    public CreateState? Redo(CreateState current)
    {
        if (_redo.Count == 0)
        {
            return null;
        }

        var next = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add(current);
        return next;
    }

    /// <summary>Drops both stacks.</summary>
    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }
}
