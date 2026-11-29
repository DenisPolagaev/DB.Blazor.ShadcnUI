using System.Globalization;
using System.Text;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// The ten visual design-system choices shadcn/ui packs into a preset code. The order of the
/// option arrays is part of the wire format; append to them, never reorder.
/// </summary>
/// <param name="Style">One of <see cref="PresetCodec.Styles"/>.</param>
/// <param name="BaseColor">One of <see cref="PresetCodec.BaseColors"/>.</param>
/// <param name="Theme">One of <see cref="PresetCodec.Themes"/>.</param>
/// <param name="ChartColor">One of <see cref="PresetCodec.ChartColors"/>.</param>
/// <param name="IconLibrary">One of <see cref="PresetCodec.IconLibraries"/>.</param>
/// <param name="Font">One of <see cref="PresetCodec.Fonts"/>.</param>
/// <param name="FontHeading"><c>inherit</c> or one of <see cref="PresetCodec.Fonts"/>.</param>
/// <param name="Radius">One of <see cref="PresetCodec.Radii"/>.</param>
/// <param name="MenuAccent">One of <see cref="PresetCodec.MenuAccents"/>.</param>
/// <param name="MenuColor">One of <see cref="PresetCodec.MenuColors"/>.</param>
public sealed record PresetConfig(
    string Style,
    string BaseColor,
    string Theme,
    string ChartColor,
    string IconLibrary,
    string Font,
    string FontHeading,
    string Radius,
    string MenuAccent,
    string MenuColor);

/// <summary>
/// The C# port of <c>@shadcn/registry</c>'s preset codec: bit-packs the design-system choices into
/// one integer and writes it as a version character plus base62. Version <c>a</c> is the v1 layout
/// (no chart color); <c>b</c> is the current layout.
/// </summary>
public static class PresetCodec
{
    /// <summary>The supported style presets, in wire order.</summary>
    public static readonly IReadOnlyList<string> Styles =
        ["nova", "vega", "maia", "lyra", "mira", "luma", "sera", "rhea"];

    /// <summary>The base-color names, in wire order.</summary>
    public static readonly IReadOnlyList<string> BaseColors =
        ["neutral", "stone", "zinc", "gray", "mauve", "olive", "mist", "taupe"];

    /// <summary>The theme names, in wire order.</summary>
    public static readonly IReadOnlyList<string> Themes =
    [
        "neutral", "stone", "zinc", "gray", "amber", "blue", "cyan", "emerald", "fuchsia",
        "green", "indigo", "lime", "orange", "pink", "purple", "red", "rose", "sky", "teal",
        "violet", "yellow", "mauve", "olive", "mist", "taupe",
    ];

    /// <summary>The chart colors (the same palette as the themes), in wire order.</summary>
    public static readonly IReadOnlyList<string> ChartColors = Themes;

    /// <summary>The icon libraries, in wire order.</summary>
    public static readonly IReadOnlyList<string> IconLibraries =
        ["lucide", "hugeicons", "tabler", "phosphor", "remixicon"];

    /// <summary>The body fonts, in wire order.</summary>
    public static readonly IReadOnlyList<string> Fonts =
    [
        "inter", "noto-sans", "nunito-sans", "figtree", "roboto", "raleway", "dm-sans",
        "public-sans", "outfit", "jetbrains-mono", "geist", "geist-mono", "lora", "merriweather",
        "playfair-display", "noto-serif", "roboto-slab", "oxanium", "manrope", "space-grotesk",
        "montserrat", "ibm-plex-sans", "source-sans-3", "instrument-sans", "eb-garamond",
        "instrument-serif",
    ];

    /// <summary>The heading fonts: <c>inherit</c> followed by the body fonts.</summary>
    public static readonly IReadOnlyList<string> FontHeadings = ["inherit", .. Fonts];

    /// <summary>The radius choices, in wire order.</summary>
    public static readonly IReadOnlyList<string> Radii = ["default", "none", "small", "medium", "large"];

    /// <summary>The menu accent choices, in wire order.</summary>
    public static readonly IReadOnlyList<string> MenuAccents = ["subtle", "bold"];

    /// <summary>The menu color choices, in wire order.</summary>
    public static readonly IReadOnlyList<string> MenuColors =
        ["default", "inverted", "default-translucent", "inverted-translucent"];

    private const string Base62 = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    private const string CurrentVersion = "b";

    private sealed record Field(string Key, IReadOnlyList<string> Values, int Bits);

    private static readonly Field[] V1Fields =
    [
        new(nameof(PresetConfig.MenuColor), MenuColors, 3),
        new(nameof(PresetConfig.MenuAccent), MenuAccents, 3),
        new(nameof(PresetConfig.Radius), Radii, 4),
        new(nameof(PresetConfig.Font), Fonts, 6),
        new(nameof(PresetConfig.IconLibrary), IconLibraries, 6),
        new(nameof(PresetConfig.Theme), Themes, 6),
        new(nameof(PresetConfig.BaseColor), BaseColors, 6),
        new(nameof(PresetConfig.Style), Styles, 6),
    ];

    private static readonly Field[] V2Fields =
    [
        .. V1Fields,
        new(nameof(PresetConfig.ChartColor), ChartColors, 6),
        new(nameof(PresetConfig.FontHeading), FontHeadings, 5),
    ];

    /// <summary>The default preset (<c>nova</c>, neutral, Inter, …).</summary>
    public static PresetConfig Default { get; } = new(
        Styles[0], BaseColors[0], Themes[0], ChartColors[0], IconLibraries[0], Fonts[0],
        FontHeadings[0], Radii[0], MenuAccents[0], MenuColors[0]);

    /// <summary>Encodes the choices into a <c>b…</c> preset code.</summary>
    public static string Encode(PresetConfig config)
    {
        long bits = 0;
        var offset = 0;
        foreach (var field in V2Fields)
        {
            var value = Get(config, field.Key);
            var index = IndexOf(field.Values, value);
            if (index > 0)
            {
                bits += (long)index << offset;
            }

            offset += field.Bits;
        }

        return CurrentVersion + ToBase62(bits);
    }

    /// <summary>Decodes a preset code; <c>null</c> when the version or characters are invalid.</summary>
    public static PresetConfig? Decode(string? code)
    {
        if (string.IsNullOrEmpty(code) || code.Length < 2)
        {
            return null;
        }

        var version = code[0];
        if (version is not ('a' or 'b'))
        {
            return null;
        }

        var bits = FromBase62(code.AsSpan(1));
        if (bits < 0)
        {
            return null;
        }

        var fields = version == 'a' ? V1Fields : V2Fields;
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var offset = 0;
        foreach (var field in fields)
        {
            var index = (int)((bits >> offset) & ((1L << field.Bits) - 1));
            values[field.Key] = index < field.Values.Count ? field.Values[index] : field.Values[0];
            offset += field.Bits;
        }

        if (version == 'a')
        {
            values[nameof(PresetConfig.ChartColor)] = values[nameof(PresetConfig.Theme)];
            values[nameof(PresetConfig.FontHeading)] = "inherit";
        }

        return new PresetConfig(
            values[nameof(PresetConfig.Style)],
            values[nameof(PresetConfig.BaseColor)],
            values[nameof(PresetConfig.Theme)],
            values[nameof(PresetConfig.ChartColor)],
            values[nameof(PresetConfig.IconLibrary)],
            values[nameof(PresetConfig.Font)],
            values[nameof(PresetConfig.FontHeading)],
            values[nameof(PresetConfig.Radius)],
            values[nameof(PresetConfig.MenuAccent)],
            values[nameof(PresetConfig.MenuColor)]);
    }

    /// <summary>True when <paramref name="value"/> looks like a preset code.</summary>
    public static bool IsPresetCode(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length is < 2 or > 10 || value[0] is not ('a' or 'b'))
        {
            return false;
        }

        for (var i = 1; i < value.Length; i++)
        {
            if (Base62.IndexOf(value[i]) < 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>A random valid preset.</summary>
    public static PresetConfig Random(Random? random = null)
    {
        random ??= System.Random.Shared;
        string Pick(IReadOnlyList<string> values) => values[random.Next(values.Count)];

        return new PresetConfig(
            Pick(Styles), Pick(BaseColors), Pick(Themes), Pick(ChartColors), Pick(IconLibraries),
            Pick(Fonts), Pick(FontHeadings), Pick(Radii), Pick(MenuAccents), Pick(MenuColors));
    }

    /// <summary>The numeric value of a preset code, for debugging and tests.</summary>
    public static long ToNumber(string code) => FromBase62(code.AsSpan(1));

    private static string Get(PresetConfig config, string key) => key switch
    {
        nameof(PresetConfig.Style) => config.Style,
        nameof(PresetConfig.BaseColor) => config.BaseColor,
        nameof(PresetConfig.Theme) => config.Theme,
        nameof(PresetConfig.ChartColor) => config.ChartColor,
        nameof(PresetConfig.IconLibrary) => config.IconLibrary,
        nameof(PresetConfig.Font) => config.Font,
        nameof(PresetConfig.FontHeading) => config.FontHeading,
        nameof(PresetConfig.Radius) => config.Radius,
        nameof(PresetConfig.MenuAccent) => config.MenuAccent,
        nameof(PresetConfig.MenuColor) => config.MenuColor,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, null),
    };

    private static int IndexOf(IReadOnlyList<string> values, string value)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (string.Equals(values[i], value, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static string ToBase62(long value)
    {
        if (value == 0)
        {
            return "0";
        }

        var result = new StringBuilder();
        while (value > 0)
        {
            result.Insert(0, Base62[(int)(value % 62)]);
            value /= 62;
        }

        return result.ToString();
    }

    private static long FromBase62(ReadOnlySpan<char> value)
    {
        long result = 0;
        foreach (var character in value)
        {
            var index = Base62.IndexOf(character);
            if (index < 0)
            {
                return -1;
            }

            result = result * 62 + index;
        }

        return result;
    }
}
