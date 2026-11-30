using System.Globalization;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One sRGB color. Channels are 0–255 and may carry the fractional part a conversion produced;
/// <see cref="ColorValue.Format"/> rounds when it writes them. <see cref="A"/> is 0–1.
/// </summary>
/// <param name="R">Red, 0–255.</param>
/// <param name="G">Green, 0–255.</param>
/// <param name="B">Blue, 0–255.</param>
/// <param name="A">Alpha, 0–1.</param>
public readonly record struct ColorRgb(double R, double G, double B, double A = 1);

/// <summary>An HSL color: hue 0–360, saturation and lightness 0–100, alpha 0–1.</summary>
/// <param name="H">Hue in degrees.</param>
/// <param name="S">Saturation percentage.</param>
/// <param name="L">Lightness percentage.</param>
/// <param name="A">Alpha, 0–1.</param>
public readonly record struct ColorHsl(double H, double S, double L, double A = 1);

/// <summary>An OKLCH color: lightness 0–100, chroma 0–0.4+, hue 0–360, alpha 0–1.</summary>
/// <param name="L">OKLab lightness as a percentage.</param>
/// <param name="C">Chroma.</param>
/// <param name="H">Hue in degrees.</param>
/// <param name="A">Alpha, 0–1.</param>
public readonly record struct ColorOklch(double L, double C, double H, double A = 1);

/// <summary>
/// The color math behind <see cref="ColorPicker"/>: parsing and formatting of CSS color strings and
/// the sRGB ↔ HSL ↔ OKLCH conversions.
/// </summary>
/// <remarks>
/// <para>
/// The formulas are the standard CSS Color 4 ones: HSL is the cylindrical form of sRGB; OKLCH is
/// OKLab in polar form, and OKLab is Björn Ottosson's perceptual space built from linear-light sRGB
/// with the matrices CSS Color 4 publishes. The round trip through linear light is why a hex value
/// can move by one byte after OKLCH and back; <see cref="Format"/> rounds, so the rendered string is
/// deterministic.
/// </para>
/// <para>
/// The parser accepts the forms a color picker needs to read: <c>#RGB</c>, <c>#RGBA</c>,
/// <c>#RRGGBB</c>, <c>#RRGGBBAA</c> (the <c>#</c> is optional), <c>transparent</c>, and
/// <c>rgb()</c>/<c>rgba()</c>, <c>hsl()</c>/<c>hsla()</c> and <c>oklch()</c> in either the comma or
/// the modern space-and-slash syntax. Channels are clamped, a hue outside 0–360 wraps. Anything
/// else (named colors, <c>color()</c>, <c>var()</c>) is rejected rather than guessed.
/// </para>
/// </remarks>
public static class ColorValue
{
    private static readonly char[] Separators = [' ', '\t', '\r', '\n'];

    /// <summary>Parses a hex color: <c>#RGB</c>, <c>#RGBA</c>, <c>#RRGGBB</c> or <c>#RRGGBBAA</c>.</summary>
    /// <param name="hex">The hex string, with or without the leading <c>#</c>.</param>
    /// <param name="alpha">Alpha used by the three- and six-digit forms; <c>1</c> by default.</param>
    /// <returns>The color; black when the text is not a hex color.</returns>
    public static ColorRgb HexToRgb(string? hex, double alpha = 1)
    {
        if (!TryParseHex(hex, out var color))
        {
            return new ColorRgb(0, 0, 0, Clamp(alpha, 0, 1));
        }

        return color with { A = color.A < 1 ? color.A : Clamp(alpha, 0, 1) };
    }

    /// <summary>Writes a color as <c>#rrggbb</c>, or <c>#rrggbbaa</c> when it is translucent.</summary>
    /// <param name="color">The color.</param>
    /// <param name="forceAlpha">Always writes the fourth byte, even when the color is opaque.</param>
    public static string RgbToHex(ColorRgb color, bool forceAlpha = false)
    {
        var alpha = Math.Round(Clamp(color.A, 0, 1) * 255);
        var bytes = new List<int>
        {
            ToByte(color.R),
            ToByte(color.G),
            ToByte(color.B),
        };

        if (forceAlpha || alpha < 255)
        {
            bytes.Add((int)alpha);
        }

        return "#" + string.Concat(bytes.Select(value => value.ToString("x2", CultureInfo.InvariantCulture)));
    }

    /// <summary>Converts sRGB to HSL. A gray keeps hue 0 and saturation 0, like CSS.</summary>
    public static ColorHsl RgbToHsl(ColorRgb color)
    {
        var r = Clamp(color.R, 0, 255) / 255d;
        var g = Clamp(color.G, 0, 255) / 255d;
        var b = Clamp(color.B, 0, 255) / 255d;

        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;
        var lightness = (max + min) / 2d;

        double hue = 0;
        double saturation = 0;

        if (delta > 1e-12)
        {
            saturation = lightness is > 0 and < 1
                ? delta / (1 - Math.Abs((2 * lightness) - 1))
                : delta / (2 - max - min);

            if (Math.Abs(max - r) < 1e-12)
            {
                hue = 60 * (((g - b) / delta) % 6);
            }
            else if (Math.Abs(max - g) < 1e-12)
            {
                hue = 60 * (((b - r) / delta) + 2);
            }
            else
            {
                hue = 60 * (((r - g) / delta) + 4);
            }
        }

        return new ColorHsl(WrapHue(hue), Math.Clamp(saturation * 100, 0, 100), Math.Clamp(lightness * 100, 0, 100), Clamp(color.A, 0, 1));
    }

    /// <summary>Converts HSL to sRGB.</summary>
    public static ColorRgb HslToRgb(ColorHsl color)
    {
        var h = WrapHue(color.H) / 360d;
        var s = Clamp(color.S, 0, 100) / 100d;
        var l = Clamp(color.L, 0, 100) / 100d;

        var c = (1 - Math.Abs((2 * l) - 1)) * s;
        var x = c * (1 - Math.Abs(((h * 6) % 2) - 1));
        var m = l - (c / 2);

        var (r, g, b) = h switch
        {
            < 1d / 6 => (c, x, 0d),
            < 2d / 6 => (x, c, 0d),
            < 3d / 6 => (0d, c, x),
            < 4d / 6 => (0d, x, c),
            < 5d / 6 => (x, 0d, c),
            _ => (c, 0d, x),
        };

        return new ColorRgb(
            Clamp((r + m) * 255, 0, 255),
            Clamp((g + m) * 255, 0, 255),
            Clamp((b + m) * 255, 0, 255),
            Clamp(color.A, 0, 1));
    }

    /// <summary>Converts sRGB to OKLCH (lightness as a percentage, per CSS).</summary>
    public static ColorOklch RgbToOklch(ColorRgb color)
    {
        var r = ToLinear((float)Clamp(color.R, 0, 255));
        var g = ToLinear((float)Clamp(color.G, 0, 255));
        var b = ToLinear((float)Clamp(color.B, 0, 255));

        var l = Math.Cbrt((0.4122214708 * r) + (0.5363325363 * g) + (0.0514459929 * b));
        var m = Math.Cbrt((0.2119034982 * r) + (0.6806995451 * g) + (0.1073969566 * b));
        var s = Math.Cbrt((0.0883024619 * r) + (0.2817188376 * g) + (0.6299787005 * b));

        var lightness = (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s);
        var a = (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s);
        var bb = (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s);

        var chroma = Math.Sqrt((a * a) + (bb * bb));
        var hue = chroma < 1e-6 ? 0 : WrapHue(Math.Atan2(bb, a) * 180 / Math.PI);

        return new ColorOklch(
            Clamp(lightness * 100, 0, 100),
            Math.Max(0, chroma),
            hue,
            Clamp(color.A, 0, 1));
    }

    /// <summary>Converts OKLCH to sRGB, clamping a color outside the sRGB gamut into it.</summary>
    public static ColorRgb OklchToRgb(ColorOklch color)
    {
        var lightness = Clamp(color.L, 0, 100) / 100d;
        var chroma = Math.Max(0, color.C);
        var angle = WrapHue(color.H) * Math.PI / 180;

        var a = chroma * Math.Cos(angle);
        var b = chroma * Math.Sin(angle);

        var l = Math.Pow(lightness + (0.3963377774 * a) + (0.2158037573 * b), 3);
        var m = Math.Pow(lightness - (0.1055613458 * a) - (0.0638541728 * b), 3);
        var s = Math.Pow(lightness - (0.0894841775 * a) - (1.2914855480 * b), 3);

        var r = (4.0767416621 * l) - (3.3077115913 * m) + (0.2309699292 * s);
        var g = (-1.2684380046 * l) + (2.6097574011 * m) - (0.3413193965 * s);
        var blue = (-0.0041960863 * l) - (0.7034186147 * m) + (1.7076147010 * s);

        return new ColorRgb(
            Clamp(FromLinear(r) * 255, 0, 255),
            Clamp(FromLinear(g) * 255, 0, 255),
            Clamp(FromLinear(blue) * 255, 0, 255),
            Clamp(color.A, 0, 1));
    }

    /// <summary>Converts sRGB to HSV; saturation and value are percentages.</summary>
    public static (double H, double S, double V) RgbToHsv(ColorRgb color)
    {
        var r = Clamp(color.R, 0, 255) / 255d;
        var g = Clamp(color.G, 0, 255) / 255d;
        var b = Clamp(color.B, 0, 255) / 255d;

        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;

        double hue = 0;
        if (delta > 1e-12)
        {
            hue = Math.Abs(max - r) < 1e-12
                ? 60 * (((g - b) / delta) % 6)
                : Math.Abs(max - g) < 1e-12
                    ? 60 * (((b - r) / delta) + 2)
                    : 60 * (((r - g) / delta) + 4);
        }

        return (
            WrapHue(hue),
            max <= 1e-12 ? 0 : Math.Clamp(delta / max * 100, 0, 100),
            Math.Clamp(max * 100, 0, 100));
    }

    /// <summary>Converts HSV (percentages) to sRGB.</summary>
    public static ColorRgb HsvToRgb(double hue, double saturation, double value, double alpha = 1)
    {
        var h = WrapHue(hue) / 60d;
        var s = Clamp(saturation, 0, 100) / 100d;
        var v = Clamp(value, 0, 100) / 100d;

        var i = (int)Math.Floor(h) % 6;
        var f = h - Math.Floor(h);
        var p = v * (1 - s);
        var q = v * (1 - (f * s));
        var t = v * (1 - ((1 - f) * s));

        var (r, g, b) = i switch
        {
            0 => (v, t, p),
            1 => (q, v, p),
            2 => (p, v, t),
            3 => (p, q, v),
            4 => (t, p, v),
            _ => (v, p, q),
        };

        return new ColorRgb(
            Clamp(r * 255, 0, 255),
            Clamp(g * 255, 0, 255),
            Clamp(b * 255, 0, 255),
            Clamp(alpha, 0, 1));
    }

    /// <summary>Parses any color string the picker accepts.</summary>
    /// <param name="value">Hex, <c>rgb()</c>, <c>hsl()</c> or <c>oklch()</c>.</param>
    /// <param name="color">The parsed color, or black when parsing fails.</param>
    /// <returns><c>true</c> when the text is a supported color.</returns>
    public static bool TryParse(string? value, out ColorRgb color)
    {
        color = new ColorRgb(0, 0, 0, 1);
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var text = value.Trim();

        if (TryParseHex(text, out color))
        {
            return true;
        }

        if (string.Equals(text, "transparent", StringComparison.OrdinalIgnoreCase))
        {
            color = new ColorRgb(0, 0, 0, 0);
            return true;
        }

        if (TryReadFunction(text, "rgb", out var body) || TryReadFunction(text, "rgba", out body))
        {
            return TryParseRgb(body, out color);
        }

        if (TryReadFunction(text, "hsl", out body) || TryReadFunction(text, "hsla", out body))
        {
            return TryParseHsl(body, out color);
        }

        if (TryReadFunction(text, "oklch", out body))
        {
            return TryParseOklch(body, out color);
        }

        return false;
    }

    /// <summary>Parses any color string the picker accepts; throws when it is not a color.</summary>
    /// <exception cref="FormatException">The text is not a supported color.</exception>
    public static ColorRgb Parse(string value) =>
        TryParse(value, out var color) ? color : throw new FormatException($"'{value}' is not a supported color.");

    /// <summary>
    /// Writes a color in <c>hex</c>, <c>rgb</c>, <c>hsl</c> or <c>oklch</c>. An unknown format falls
    /// back to hex. Alpha is written only when it is below 1.
    /// </summary>
    public static string Format(ColorRgb color, string? format)
    {
        var alpha = Clamp(color.A, 0, 1);
        var alphaText = alpha.ToString("0.##", CultureInfo.InvariantCulture);
        var translucent = alpha < 0.999;

        switch (format?.Trim().ToLowerInvariant())
        {
            case "rgb":
            {
                var r = ToByte(color.R);
                var g = ToByte(color.G);
                var b = ToByte(color.B);
                return translucent
                    ? $"rgba({r}, {g}, {b}, {alphaText})"
                    : $"rgb({r}, {g}, {b})";
            }

            case "hsl":
            {
                var hsl = RgbToHsl(color);
                var h = Math.Round(hsl.H).ToString("0", CultureInfo.InvariantCulture);
                var s = Math.Round(hsl.S).ToString("0", CultureInfo.InvariantCulture);
                var l = Math.Round(hsl.L).ToString("0", CultureInfo.InvariantCulture);
                return translucent
                    ? $"hsla({h}, {s}%, {l}%, {alphaText})"
                    : $"hsl({h}, {s}%, {l}%)";
            }

            case "oklch":
            {
                var oklch = RgbToOklch(color);
                var l = oklch.L.ToString("0.##", CultureInfo.InvariantCulture);
                var c = oklch.C.ToString("0.#####", CultureInfo.InvariantCulture);
                var h = oklch.H.ToString("0.##", CultureInfo.InvariantCulture);
                var tail = translucent ? $" / {alphaText}" : string.Empty;
                return $"oklch({l}% {c} {h}{tail})";
            }

            default:
                return RgbToHex(color);
        }
    }

    /// <summary>Clamps every channel of <paramref name="color"/> into its range.</summary>
    public static ColorRgb Clamp(ColorRgb color) => new(
        Clamp(color.R, 0, 255),
        Clamp(color.G, 0, 255),
        Clamp(color.B, 0, 255),
        Clamp(color.A, 0, 1));

    private static bool TryParseHex(string? text, out ColorRgb color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var digits = text.Trim();
        if (digits.StartsWith('#'))
        {
            digits = digits[1..];
        }

        if (digits.Length is not (3 or 4 or 6 or 8) || !digits.All(Uri.IsHexDigit))
        {
            return false;
        }

        if (digits.Length <= 4)
        {
            digits = string.Concat(digits.Select(character => new string(character, 2)));
        }

        static int ByteAt(string value, int index) =>
            int.Parse(value.AsSpan(index, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        color = new ColorRgb(
            ByteAt(digits, 0),
            ByteAt(digits, 2),
            ByteAt(digits, 4),
            digits.Length == 8 ? ByteAt(digits, 6) / 255d : 1);
        return true;
    }

    private static bool TryParseRgb(string body, out ColorRgb color)
    {
        color = default;
        var tokens = ReadTokens(body, out var alphaToken);
        if (tokens.Length is not 3 and not 4)
        {
            return false;
        }

        if (tokens.Length == 4)
        {
            alphaToken ??= tokens[3];
        }

        if (!TryNumber(tokens[0], 255, out var r) ||
            !TryNumber(tokens[1], 255, out var g) ||
            !TryNumber(tokens[2], 255, out var b) ||
            !TryAlpha(alphaToken, out var alpha))
        {
            return false;
        }

        color = new ColorRgb(Clamp(r, 0, 255), Clamp(g, 0, 255), Clamp(b, 0, 255), alpha);
        return true;
    }

    private static bool TryParseHsl(string body, out ColorRgb color)
    {
        color = default;
        var tokens = ReadTokens(body, out var alphaToken);
        if (tokens.Length is not 3 and not 4)
        {
            return false;
        }

        if (tokens.Length == 4)
        {
            alphaToken ??= tokens[3];
        }

        if (!TryAngle(tokens[0], out var hue) ||
            !TryNumber(tokens[1], 100, out var saturation) ||
            !TryNumber(tokens[2], 100, out var lightness) ||
            !TryAlpha(alphaToken, out var alpha))
        {
            return false;
        }

        color = HslToRgb(new ColorHsl(hue, saturation, lightness, alpha));
        return true;
    }

    private static bool TryParseOklch(string body, out ColorRgb color)
    {
        color = default;
        var tokens = ReadTokens(body, out var alphaToken);
        if (tokens.Length is not 3 and not 4)
        {
            return false;
        }

        if (tokens.Length == 4)
        {
            alphaToken ??= tokens[3];
        }

        if (!TryNumber(tokens[0], 100, out var lightness) ||
            !TryNumber(tokens[1], 0.4, out var chroma) ||
            !TryAngle(tokens[2], out var hue) ||
            !TryAlpha(alphaToken, out var alpha))
        {
            return false;
        }

        // CSS allows both `oklch(0.628 …)` and `oklch(62.8% …)`.
        var percent = lightness <= 1 ? lightness * 100 : lightness;
        color = OklchToRgb(new ColorOklch(Clamp(percent, 0, 100), Math.Max(0, chroma), hue, alpha));
        return true;
    }

    private static string[] ReadTokens(string body, out string? alphaToken)
    {
        alphaToken = null;
        var slash = body.Split('/', 2);
        var main = slash[0];
        if (slash.Length == 2)
        {
            alphaToken = slash[1].Trim();
        }

        return main
            .Replace(',', ' ')
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries);
    }

    private static bool TryReadFunction(string text, string name, out string body)
    {
        body = string.Empty;
        var prefix = name + "(";
        if (!text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !text.EndsWith(')'))
        {
            return false;
        }

        body = text[prefix.Length..^1];
        return true;
    }

    /// <summary>Reads one number; <c>percentOf</c> is what 100% is worth.</summary>
    private static bool TryNumber(string token, double percentOf, out double value)
    {
        value = 0;
        var text = token.Trim();
        if (text.Length == 0)
        {
            return false;
        }

        if (text.EndsWith('%'))
        {
            if (!double.TryParse(text[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var percent))
            {
                return false;
            }

            value = percent * percentOf / 100;
            return true;
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryAngle(string token, out double value) =>
        TryNumber(token.EndsWith("deg", StringComparison.OrdinalIgnoreCase) ? token[..^3] : token, 360, out value);

    private static bool TryAlpha(string? token, out double alpha)
    {
        alpha = 1;
        if (string.IsNullOrWhiteSpace(token))
        {
            return true;
        }

        if (token.Trim().EndsWith('%'))
        {
            if (!double.TryParse(token.Trim()[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var percent))
            {
                return false;
            }

            alpha = Clamp(percent / 100, 0, 1);
            return true;
        }

        if (!double.TryParse(token.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out alpha))
        {
            return false;
        }

        alpha = Clamp(alpha, 0, 1);
        return true;
    }

    private static double ToLinear(float channel)
    {
        var c = channel / 255d;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static double FromLinear(double channel) =>
        channel <= 0.0031308 ? 12.92 * channel : (1.055 * Math.Pow(channel, 1 / 2.4)) - 0.055;

    private static int ToByte(double channel) =>
        (int)Math.Round(Clamp(channel, 0, 255), MidpointRounding.AwayFromZero);

    private static double Clamp(double value, double min, double max) =>
        double.IsNaN(value) ? min : Math.Clamp(value, min, max);

    private static double WrapHue(double hue)
    {
        var wrapped = hue % 360;
        return wrapped < 0 ? wrapped + 360 : wrapped;
    }
}
