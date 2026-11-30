using System.Globalization;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>How a text graph draws its frame, from mdxcn's <c>GraphFrame</c>.</summary>
public enum GraphFrameStyle
{
    /// <summary>Dashed border, corner marks and the title on the top edge. The default.</summary>
    Box,

    /// <summary>Corner marks only; no border.</summary>
    Corners,

    /// <summary>Dashed rules above and below the body.</summary>
    Rule,

    /// <summary>No frame and no padding; the title sits above the content.</summary>
    None,
}

/// <summary>The color roles a graph can use.</summary>
public enum GraphPalette
{
    /// <summary>One accent and muted secondary tones. The default.</summary>
    Mono,

    /// <summary>Two accents.</summary>
    Duo,

    /// <summary>Three accents.</summary>
    Multi,
}

/// <summary>A named glyph ramp, from mdxcn's <c>GLYPH_SETS</c>.</summary>
public enum GraphGlyphSet
{
    /// <summary><c>· ░ ▒ ▓ █</c>. The default ramp.</summary>
    Shade,

    /// <summary><c>. - = # @</c>.</summary>
    Ascii,

    /// <summary><c>. : + # █</c>.</summary>
    Hash,

    /// <summary><c>▁ ▂ ▃ ▅ █</c>.</summary>
    Bar,

    /// <summary><c>▁ ▂ ▃ ▄ ▅ ▆ ▇ █</c>. The default ramp of <see cref="GraphSpark"/>.</summary>
    Spark,
}

/// <summary>The semantic role of a glyph or value.</summary>
public enum GraphTone
{
    Primary,
    Secondary,
    Idle,
    Empty,
}

/// <summary>The glyph ramps and the glyph math shared by every text graph.</summary>
public static class GraphGlyphs
{
    /// <summary><c>· ░ ▒ ▓ █</c>.</summary>
    public static readonly IReadOnlyList<string> Shade = ["·", "░", "▒", "▓", "█"];

    /// <summary><c>. - = # @</c>.</summary>
    public static readonly IReadOnlyList<string> Ascii = [".", "-", "=", "#", "@"];

    /// <summary><c>. : + # █</c>.</summary>
    public static readonly IReadOnlyList<string> Hash = [".", ":", "+", "#", "█"];

    /// <summary><c>▁ ▂ ▃ ▅ █</c>.</summary>
    public static readonly IReadOnlyList<string> Bar = ["▁", "▂", "▃", "▅", "█"];

    /// <summary><c>▁ ▂ ▃ ▄ ▅ ▆ ▇ █</c>.</summary>
    public static readonly IReadOnlyList<string> Spark = ["▁", "▂", "▃", "▄", "▅", "▆", "▇", "█"];

    /// <summary><c>█ ▓ ▒ ░ # = + -</c>, the default ramp of <see cref="GraphStack"/>.</summary>
    public static readonly IReadOnlyList<string> StackDefault = ["█", "▓", "▒", "░", "#", "=", "+", "-"];

    /// <summary>The ramp of a named set.</summary>
    public static IReadOnlyList<string> Resolve(GraphGlyphSet set) => set switch
    {
        GraphGlyphSet.Ascii => Ascii,
        GraphGlyphSet.Hash => Hash,
        GraphGlyphSet.Bar => Bar,
        GraphGlyphSet.Spark => Spark,
        _ => Shade,
    };

    /// <summary>A custom ramp when one is supplied, otherwise the named set.</summary>
    public static IReadOnlyList<string> Resolve(GraphGlyphSet set, IReadOnlyList<string>? custom) =>
        custom is { Count: > 0 } ? custom : Resolve(set);

    /// <summary>
    /// The glyph for <paramref name="value"/> on a ramp scaled to <paramref name="max"/> — the
    /// core mdxcn mapping: <c>round(value / max * (n - 1))</c>.
    /// </summary>
    public static string At(double value, double max, IReadOnlyList<string> glyphs)
    {
        if (glyphs.Count == 0 || !double.IsFinite(value) || !double.IsFinite(max) || max <= 0)
        {
            return glyphs.Count == 0 ? "·" : glyphs[0];
        }

        var index = (int)Math.Round(Math.Clamp(value / max, 0d, 1d) * (glyphs.Count - 1));
        return glyphs[index];
    }

    /// <summary>A value's intensity in <c>0..4</c>, from mdxcn's <c>intensityLevel</c>.</summary>
    public static int IntensityLevel(double value, double max)
    {
        if (value <= 0 || max <= 0 || !double.IsFinite(value) || !double.IsFinite(max))
        {
            return 0;
        }

        return Math.Max(1, (int)Math.Round(Math.Clamp(value / max, 0d, 1d) * 4d));
    }

    /// <summary>The glyph for an intensity level.</summary>
    public static string IntensityGlyph(int level, IReadOnlyList<string> glyphs)
    {
        if (glyphs.Count == 0)
        {
            return "·";
        }

        var clamped = Math.Min(4, Math.Max(0, level));
        var index = (int)Math.Round(clamped / 4d * (glyphs.Count - 1));
        return glyphs[index];
    }

    /// <summary>
    /// The three marks of a track — empty, Mid and fill — from mdxcn's <c>trackMarks</c>.
    /// </summary>
    public static (string Empty, string Mid, string Fill) TrackMarks(
        IReadOnlyList<string>? glyphs,
        (string Empty, string Mid, string Fill) fallback)
    {
        if (glyphs is not { Count: > 0 })
        {
            return fallback;
        }

        var last = glyphs.Count - 1;
        return (glyphs[0], glyphs[Math.Min(1, last)], glyphs[last]);
    }
}

/// <summary>Tone and intensity class names. The literals live here so Tailwind scans them once.</summary>
public static class GraphClasses
{
    /// <summary>The class of a semantic tone.</summary>
    public static string Tone(GraphTone role, GraphPalette palette = GraphPalette.Mono) => role switch
    {
        GraphTone.Primary => "text-graph-accent",
        GraphTone.Secondary when palette == GraphPalette.Mono => "text-graph-muted",
        GraphTone.Secondary => "text-graph-accent-2",
        GraphTone.Idle => "text-graph-muted",
        _ => "text-graph-frame",
    };

    /// <summary>The class of an intensity level (<c>0..4</c>).</summary>
    public static string Intensity(int level, GraphPalette palette = GraphPalette.Mono)
    {
        var index = Math.Min(4, Math.Max(0, level));

        if (index <= 0)
        {
            return "text-graph-frame";
        }

        if (palette == GraphPalette.Mono)
        {
            return index switch
            {
                <= 2 => "text-graph-muted",
                3 => "text-foreground",
                _ => "text-graph-accent",
            };
        }

        if (palette == GraphPalette.Duo)
        {
            return index == 1 ? "text-graph-accent-2" : "text-graph-accent";
        }

        return index switch
        {
            <= 2 => "text-graph-accent-2",
            3 => "text-graph-accent-3",
            _ => "text-graph-accent",
        };
    }

    /// <summary>The class of the series at <paramref name="index"/>.</summary>
    public static string Series(GraphPalette palette, int index)
    {
        if (palette == GraphPalette.Mono)
        {
            return index == 0 ? "text-graph-accent" : "text-foreground";
        }

        var count = palette == GraphPalette.Duo ? 2 : 3;
        return (index % count) switch
        {
            0 => "text-graph-accent",
            1 => "text-graph-accent-2",
            _ => "text-graph-accent-3",
        };
    }
}

/// <summary>Number parsing and formatting for the text graphs — invariant, never <c>NaN</c>.</summary>
public static class GraphData
{
    private static readonly char[] Separators = [' ', ',', '\t', '\n', '\r', ';'];

    /// <summary>Parses whitespace- or comma-separated invariant numbers; unparsable tokens are skipped.</summary>
    public static IReadOnlyList<double> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var values = new List<double>();
        foreach (var token in text.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                && double.IsFinite(value))
            {
                values.Add(value);
            }
        }

        return values;
    }

    /// <summary>Parses <c>0.73</c> or <c>73%</c> into <c>0..1</c>.</summary>
    public static double Fraction(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0d;
        }

        var trimmed = text.Trim();
        var percent = trimmed.EndsWith('%');
        if (percent)
        {
            trimmed = trimmed[..^1].Trim();
        }

        if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || !double.IsFinite(value))
        {
            return 0d;
        }

        return percent || value > 1d ? value / 100d : value;
    }

    /// <summary>An invariant, grouped number with up to <paramref name="digits"/> fraction digits.</summary>
    public static string Number(double value, int digits = 2) =>
        value.ToString(
            digits <= 0 ? "#,##0" : $"#,##0.{new string('#', digits)}",
            ShadcnLocalizer.CurrentCulture);

    /// <summary>A number without thousands separators, like <c>String(n)</c>, in the UI culture.</summary>
    public static string Plain(double value, int digits = 1) =>
        value.ToString(
            digits <= 0 ? "0" : $"0.{new string('#', digits)}",
            ShadcnLocalizer.CurrentCulture);

    /// <summary>A signed delta, using the typographic minus mdxcn renders.</summary>
    public static string Signed(double value)
    {
        var absolute = Math.Abs(value);
        if (value > 0)
        {
            return $"+{Number(absolute)}";
        }

        if (value < 0)
        {
            return $"−{Number(absolute)}";
        }

        return "0";
    }

    /// <summary>The <c>ok*40 down*2</c> run grammar of <c>GraphUptime</c>.</summary>
    public static IReadOnlyList<string> Runs(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var tokens = new List<string>();
        foreach (var token in text.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var star = token.IndexOf('*');
            if (star < 0)
            {
                tokens.Add(token);
                continue;
            }

            var name = token[..star];
            if (!int.TryParse(token[(star + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var count))
            {
                continue;
            }

            for (var i = 0; i < Math.Clamp(count, 0, 5000); i++)
            {
                tokens.Add(name);
            }
        }

        return tokens;
    }
}
