namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The eight style presets shipped by shadcn/ui v4.</summary>
/// <remarks>
/// The name is the suffix of the preset's stylesheet (<c>style-nova.css</c>) and the class the CSS
/// scopes itself with (<c>.style-nova</c>). The C# component markup never changes between presets:
/// every component carries the shared <c>cn-*</c> classes and the preset file supplies the look.
/// </remarks>
public enum ShadcnThemePreset
{
    /// <summary>The default preset (<c>style-nova</c>).</summary>
    Nova,

    /// <summary><c>style-luma</c>.</summary>
    Luma,

    /// <summary><c>style-lyra</c>.</summary>
    Lyra,

    /// <summary><c>style-maia</c>.</summary>
    Maia,

    /// <summary><c>style-mira</c>.</summary>
    Mira,

    /// <summary><c>style-rhea</c>.</summary>
    Rhea,

    /// <summary><c>style-sera</c>.</summary>
    Sera,

    /// <summary><c>style-vega</c>.</summary>
    Vega,
}

/// <summary>How the resolved colour mode is chosen.</summary>
public enum ShadcnThemeMode
{
    /// <summary>Always light; the <c>dark</c> class is absent.</summary>
    Light,

    /// <summary>Always dark; the <c>dark</c> class is present.</summary>
    Dark,

    /// <summary>Follow <c>prefers-color-scheme</c> (the default).</summary>
    System,
}

/// <summary>The contrast level applied on top of a preset.</summary>
public enum ShadcnThemeContrast
{
    /// <summary>The preset's own contrast (no <c>data-contrast</c> attribute).</summary>
    Normal,

    /// <summary>Raised contrast for low-vision users (<c>data-contrast="more"</c>).</summary>
    More,

    /// <summary>WCAG-oriented contrast and focus rings (<c>data-contrast="wcag"</c>).</summary>
    Wcag,
}

/// <summary>
/// One resolved theme choice: a preset, a mode and a contrast level. This is the shape a consumer
/// can accept in a cascading parameter or a persisted host setting.
/// </summary>
/// <param name="Preset">The style preset.</param>
/// <param name="Mode">The colour mode (light, dark or system).</param>
/// <param name="Contrast">The contrast overlay.</param>
public record ThemeState(
    ShadcnThemePreset Preset,
    ShadcnThemeMode Mode,
    ShadcnThemeContrast Contrast);

/// <summary>
/// The concrete theme value produced by <see cref="ShadcnThemeService"/> and cascaded by
/// <see cref="ShadcnThemeProvider"/>. It is a <see cref="ThemeState"/> with the library default.
/// </summary>
/// <param name="Preset">The style preset.</param>
/// <param name="Mode">The colour mode (light, dark or system).</param>
/// <param name="Contrast">The contrast overlay.</param>
public sealed record ShadcnTheme(
    ShadcnThemePreset Preset,
    ShadcnThemeMode Mode,
    ShadcnThemeContrast Contrast) : ThemeState(Preset, Mode, Contrast)
{
    /// <summary>The default theme: <c>nova</c>, <see cref="ShadcnThemeMode.System"/>, normal contrast.</summary>
    public static ShadcnTheme Default { get; } = new(
        ShadcnThemePreset.Nova,
        ShadcnThemeMode.System,
        ShadcnThemeContrast.Normal);
}

/// <summary>
/// The wire format of a theme between .NET and <c>dp-theme.js</c>. Each property is nullable so the
/// resolver can tell "not stored / not in the query" apart from an explicit value.
/// </summary>
/// <param name="Preset">The preset name, or <c>null</c> when absent.</param>
/// <param name="Mode">The mode name, or <c>null</c> when absent.</param>
/// <param name="Contrast">The contrast name, or <c>null</c> when absent.</param>
public sealed record ShadcnThemeStorage(
    [property: System.Text.Json.Serialization.JsonPropertyName("preset")] string? Preset,
    [property: System.Text.Json.Serialization.JsonPropertyName("mode")] string? Mode,
    [property: System.Text.Json.Serialization.JsonPropertyName("contrast")] string? Contrast);

/// <summary>
/// Maps the theme enums onto the exact strings used by the CSS and the browser storage, and parses
/// them back. Parsing is case-insensitive and never throws; an unknown value is simply not applied.
/// </summary>
public static class ShadcnThemeNames
{
    /// <summary>The presets in the order the documentation lists them.</summary>
    public static readonly IReadOnlyList<ShadcnThemePreset> Presets =
    [
        ShadcnThemePreset.Nova,
        ShadcnThemePreset.Luma,
        ShadcnThemePreset.Lyra,
        ShadcnThemePreset.Maia,
        ShadcnThemePreset.Mira,
        ShadcnThemePreset.Rhea,
        ShadcnThemePreset.Sera,
        ShadcnThemePreset.Vega,
    ];

    /// <summary>The modes in documentation order.</summary>
    public static readonly IReadOnlyList<ShadcnThemeMode> Modes =
        [ShadcnThemeMode.Light, ShadcnThemeMode.Dark, ShadcnThemeMode.System];

    /// <summary>The contrast levels in documentation order.</summary>
    public static readonly IReadOnlyList<ShadcnThemeContrast> Contrasts =
        [ShadcnThemeContrast.Normal, ShadcnThemeContrast.More, ShadcnThemeContrast.Wcag];

    /// <summary><see cref="ShadcnThemePreset"/> → the <c>style-*</c> suffix.</summary>
    /// <param name="value">The preset.</param>
    public static string ToDataValue(this ShadcnThemePreset value) => value switch
    {
        ShadcnThemePreset.Luma => "luma",
        ShadcnThemePreset.Lyra => "lyra",
        ShadcnThemePreset.Maia => "maia",
        ShadcnThemePreset.Mira => "mira",
        ShadcnThemePreset.Rhea => "rhea",
        ShadcnThemePreset.Sera => "sera",
        ShadcnThemePreset.Vega => "vega",
        _ => "nova",
    };

    /// <summary><see cref="ShadcnThemeMode"/> → <c>light</c>, <c>dark</c> or <c>system</c>.</summary>
    /// <param name="value">The mode.</param>
    public static string ToDataValue(this ShadcnThemeMode value) => value switch
    {
        ShadcnThemeMode.Light => "light",
        ShadcnThemeMode.Dark => "dark",
        _ => "system",
    };

    /// <summary><see cref="ShadcnThemeContrast"/> → <c>normal</c>, <c>more</c> or <c>wcag</c>.</summary>
    /// <param name="value">The contrast level.</param>
    public static string ToDataValue(this ShadcnThemeContrast value) => value switch
    {
        ShadcnThemeContrast.More => "more",
        ShadcnThemeContrast.Wcag => "wcag",
        _ => "normal",
    };

    /// <summary>Parses a preset name.</summary>
    /// <param name="value">The stored/query value.</param>
    /// <param name="preset">The parsed preset, or <see cref="ShadcnThemePreset.Nova"/>.</param>
    /// <returns><c>true</c> when the value is one of <see cref="Presets"/>.</returns>
    public static bool TryParsePreset(string? value, out ShadcnThemePreset preset)
    {
        foreach (var candidate in Presets)
        {
            if (string.Equals(candidate.ToDataValue(), value, StringComparison.OrdinalIgnoreCase))
            {
                preset = candidate;
                return true;
            }
        }

        preset = ShadcnThemePreset.Nova;
        return false;
    }

    /// <summary>Parses a mode name.</summary>
    /// <param name="value">The stored/query value.</param>
    /// <param name="mode">The parsed mode, or <see cref="ShadcnThemeMode.System"/>.</param>
    /// <returns><c>true</c> when the value is one of <see cref="Modes"/>.</returns>
    public static bool TryParseMode(string? value, out ShadcnThemeMode mode)
    {
        foreach (var candidate in Modes)
        {
            if (string.Equals(candidate.ToDataValue(), value, StringComparison.OrdinalIgnoreCase))
            {
                mode = candidate;
                return true;
            }
        }

        mode = ShadcnThemeMode.System;
        return false;
    }

    /// <summary>Parses a contrast name.</summary>
    /// <param name="value">The stored/query value.</param>
    /// <param name="contrast">The parsed contrast, or <see cref="ShadcnThemeContrast.Normal"/>.</param>
    /// <returns><c>true</c> when the value is one of <see cref="Contrasts"/>.</returns>
    public static bool TryParseContrast(string? value, out ShadcnThemeContrast contrast)
    {
        foreach (var candidate in Contrasts)
        {
            if (string.Equals(candidate.ToDataValue(), value, StringComparison.OrdinalIgnoreCase))
            {
                contrast = candidate;
                return true;
            }
        }

        contrast = ShadcnThemeContrast.Normal;
        return false;
    }

    /// <summary>Normalizes an enum value that may have been produced by an unchecked cast.</summary>
    /// <param name="theme">The theme to normalize.</param>
    public static ShadcnTheme Normalize(ShadcnTheme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);

        return theme with
        {
            Preset = Presets.Contains(theme.Preset) ? theme.Preset : ShadcnThemePreset.Nova,
            Mode = Modes.Contains(theme.Mode) ? theme.Mode : ShadcnThemeMode.System,
            Contrast = Contrasts.Contains(theme.Contrast) ? theme.Contrast : ShadcnThemeContrast.Normal,
        };
    }
}
