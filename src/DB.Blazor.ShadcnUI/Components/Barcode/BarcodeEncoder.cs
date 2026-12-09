/*
 * MIT License
 *
 * Ported from Radzen.Blazor (https://github.com/radzenhq/radzen-blazor),
 * Radzen.Blazor/RadzenBarcodeEncoder.cs.
 * Copyright (c) Radzen. Licensed under the MIT License.
 *
 * The encoding algorithms, pattern tables and symbology-specific quirks are kept faithful to the
 * original so the generated bars are identical; only the namespace, type names and collection
 * helpers differ.
 */

using System.Globalization;
using System.Text;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>A rectangle of a rendered 1D barcode, in SVG view-box units.</summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The rectangle width.</param>
/// <param name="Height">The rectangle height.</param>
public readonly record struct BarcodeRect(double X, double Y, double Width, double Height);

/// <summary>The bars and view-box metrics of an encoded barcode.</summary>
/// <param name="Bars">The rectangles to paint with the foreground colour (1D only).</param>
/// <param name="Width">The view-box width, including quiet zones.</param>
/// <param name="Height">The view-box height occupied by the bars or the matrix.</param>
/// <param name="Checksum">The checksum text when the symbology exposes one.</param>
/// <param name="Matrix">The module matrix when the symbology is 2D; otherwise <c>null</c>.</param>
internal readonly record struct BarcodeGeometry(
    IReadOnlyList<BarcodeRect> Bars,
    double Width,
    double Height,
    string? Checksum,
    BarcodeMatrix? Matrix = null)
{
    /// <summary>Whether this geometry describes a 2D module matrix instead of 1D bars.</summary>
    public bool IsMatrix => Matrix is not null;
}

/// <summary>
/// A dependency-free 1D barcode encoder. This is a faithful port of Radzen's MIT-licensed
/// <c>RadzenBarcodeEncoder</c>; every symbology it implements is available here.
/// </summary>
public static class BarcodeEncoder
{
    /// <summary>Returns whether a symbology exposes a checksum value.</summary>
    /// <param name="type">The barcode type.</param>
    /// <returns><c>true</c> for the symbologies whose encoder reports a check digit/character.</returns>
    public static bool HasChecksum(BarcodeType type) => type is
        BarcodeType.Code128 or
        BarcodeType.Ean13 or
        BarcodeType.Ean8 or
        BarcodeType.UpcA or
        BarcodeType.Postnet or
        BarcodeType.Rm4scc or
        BarcodeType.Isbn or
        BarcodeType.Issn or
        BarcodeType.Msi or
        BarcodeType.Telepen;

    // Code 128 patterns (0..106). Each entry is 6 digits (bar/space/bar/space/bar/space) module widths.
    // Stop code (106) is 7 digits in the spec (includes a final bar). We keep it as 7 digits and handle it.
    private static readonly string[] Code128Patterns =
    [
        "212222", "222122", "222221", "121223", "121322", "131222", "122213", "122312", "132212", "221213",
        "221312", "231212", "112232", "122132", "122231", "113222", "123122", "123221", "223211", "221132",
        "221231", "213212", "223112", "312131", "311222", "321122", "321221", "312212", "322112", "322211",
        "212123", "212321", "232121", "111323", "131123", "131321", "112313", "132113", "132311", "211313",
        "231113", "231311", "112133", "112331", "132131", "113123", "113321", "133121", "313121", "211331",
        "231131", "213113", "213311", "213131", "311123", "311321", "331121", "312113", "312311", "332111",
        "314111", "221411", "431111", "111224", "111422", "121124", "121421", "141122", "141221", "112214",
        "112412", "122114", "122411", "142112", "142211", "241211", "221114", "413111", "241112", "134111",
        "111242", "121142", "121241", "114212", "124112", "124211", "411212", "421112", "421211", "212141",
        "214121", "412121", "111143", "111341", "131141", "114113", "114311", "411113", "411311", "113141",
        "114131", "311141", "411131", "211412", "211214", "211232", "2331112",
    ];

    /// <summary>Encodes a string into Code 128 subset B module widths.</summary>
    /// <param name="value">The value to encode.</param>
    /// <returns>The module widths (bar/space alternating, starting with a bar).</returns>
    public static IReadOnlyList<int> EncodeCode128B(string value) => EncodeCode128B(value, out _);

    /// <summary>Encodes a string into Code 128 subset B module widths and returns the checksum.</summary>
    /// <param name="value">The value to encode.</param>
    /// <param name="checksum">The calculated checksum value (0..102).</param>
    /// <returns>The module widths (bar/space alternating, starting with a bar).</returns>
    public static IReadOnlyList<int> EncodeCode128B(string value, out int checksum)
    {
        ArgumentNullException.ThrowIfNull(value);

        // Code 128 subset B supports ASCII 32..127 (inclusive). We treat 127 as DEL.
        var codes = new List<int>(value.Length + 3);
        const int startB = 104;
        const int stop = 106;

        codes.Add(startB);

        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            int ascii = ch;
            if (ascii < 32 || ascii > 127)
            {
                throw new ArgumentException($"Code128B supports ASCII 32..127. Invalid character: U+{ascii:X4}.");
            }

            // In Code128B, code value is ascii - 32.
            codes.Add(ascii - 32);
        }

        var checksumValue = codes[0];
        for (var i = 1; i < codes.Count; i++)
        {
            checksumValue += codes[i] * i;
        }

        checksumValue %= 103;

        // Expose the checksum (0..102).
        checksum = checksumValue;

        codes.Add(checksumValue);
        codes.Add(stop);

        // Convert codes to module pattern widths, alternating bar/space.
        // Most codes are 6 digits; stop is 7 digits.
        var modules = new List<int>(codes.Count * 6);
        foreach (var code in codes)
        {
            var pattern = Code128Patterns[code];
            for (var i = 0; i < pattern.Length; i++)
            {
                modules.Add(pattern[i] - '0');
            }
        }

        // Code 128 requires a 2-module termination bar after the stop pattern.
        // Many pattern tables omit it because it can be represented by extending the
        // final bar of the stop pattern by 2 modules.
        if (modules.Count > 0)
        {
            modules[^1] += 2;
        }

        return modules;
    }

    private static readonly Dictionary<char, string> Code39Map = new()
    {
        // Each pattern is 9 elements (bar/space alternating, starting with a bar).
        // 'n' = narrow (1), 'w' = wide (2). We expand to digits.
        ['0'] = "nnnwwnwnn",
        ['1'] = "wnnwnnnnw",
        ['2'] = "nnwwnnnnw",
        ['3'] = "wnwwnnnnn",
        ['4'] = "nnnwwnnnw",
        ['5'] = "wnnwwnnnn",
        ['6'] = "nnwwwnnnn",
        ['7'] = "nnnwnnwnw",
        ['8'] = "wnnwnnwnn",
        ['9'] = "nnwwnnwnn",
        ['A'] = "wnnnnwnnw",
        ['B'] = "nnwnnwnnw",
        ['C'] = "wnwnnwnnn",
        ['D'] = "nnnnwwnnw",
        ['E'] = "wnnnwwnnn",
        ['F'] = "nnwnwwnnn",
        ['G'] = "nnnnnwwnw",
        ['H'] = "wnnnnwwnn",
        ['I'] = "nnwnnwwnn",
        ['J'] = "nnnnwwwnn",
        ['K'] = "wnnnnnnww",
        ['L'] = "nnwnnnnww",
        ['M'] = "wnwnnnnwn",
        ['N'] = "nnnnwnnww",
        ['O'] = "wnnnwnnwn",
        ['P'] = "nnwnwnnwn",
        ['Q'] = "nnnnnnwww",
        ['R'] = "wnnnnnwwn",
        ['S'] = "nnwnnnwwn",
        ['T'] = "nnnnwnwwn",
        ['U'] = "wwnnnnnnw",
        ['V'] = "nwwnnnnnw",
        ['W'] = "wwwnnnnnn",
        ['X'] = "nwnnwnnnw",
        ['Y'] = "wwnnwnnnn",
        ['Z'] = "nwwnwnnnn",
        ['-'] = "nwnnnnwnw",
        ['.'] = "wwnnnnwnn",
        [' '] = "nwwnnnwnn",
        ['$'] = "nwnwnwnnn",
        ['/'] = "nwnwnnnwn",
        ['+'] = "nwnnnwnwn",
        ['%'] = "nnnwnwnwn",
        ['*'] = "nwnnwnwnn", // start/stop
    };

    /// <summary>Encodes a string into Code 39 module widths.</summary>
    /// <param name="value">The value to encode.</param>
    /// <returns>The module widths (bar/space alternating, starting with a bar).</returns>
    public static IReadOnlyList<int> EncodeCode39(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        // Code 39 traditionally uses uppercase.
        var text = value.ToUpperInvariant();

        foreach (var ch in text)
        {
            if (!Code39Map.ContainsKey(ch))
            {
                throw new ArgumentException($"Code39 does not support character '{ch}'.");
            }
        }

        // Start + data + stop, inter-character gap (narrow space) between characters.
        var full = "*" + text + "*";
        var modules = new List<int>(full.Length * 10);

        for (var idx = 0; idx < full.Length; idx++)
        {
            var pattern = Code39Map[full[idx]];
            for (var i = 0; i < pattern.Length; i++)
            {
                modules.Add(pattern[i] == 'w' ? 2 : 1);
            }

            // Inter-character gap (narrow space) except after the last char.
            if (idx != full.Length - 1)
            {
                modules.Add(1);
            }
        }

        return modules;
    }

    /// <summary>Encodes a string into ITF (Interleaved 2 of 5) module widths.</summary>
    /// <param name="value">The value to encode.</param>
    /// <returns>The module widths (bar/space alternating, starting with a bar).</returns>
    public static IReadOnlyList<int> EncodeItf(string value)
    {
        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.Length == 0)
        {
            throw new ArgumentException("ITF requires numeric input.");
        }

        if (digits.Length % 2 != 0)
        {
            // Pad with a leading zero (common behaviour).
            digits = "0" + digits;
        }

        const int narrow = 1;
        const int wide = 3;

        static string Pat(char d) => d switch
        {
            '0' => "nnwwn",
            '1' => "wnnnw",
            '2' => "nwnnw",
            '3' => "wwnnn",
            '4' => "nnwnw",
            '5' => "wnwnn",
            '6' => "nwwnn",
            '7' => "nnnww",
            '8' => "wnnwn",
            '9' => "nwnwn",
            _ => throw new ArgumentException("ITF requires numeric input."),
        };

        var widths = new List<int>((digits.Length * 10) + 16);

        // Start: narrow bar, narrow space, narrow bar, narrow space (1010).
        widths.Add(narrow);
        widths.Add(narrow);
        widths.Add(narrow);
        widths.Add(narrow);

        for (var i = 0; i < digits.Length; i += 2)
        {
            var a = Pat(digits[i]);
            var b = Pat(digits[i + 1]);

            for (var j = 0; j < 5; j++)
            {
                widths.Add(a[j] == 'w' ? wide : narrow); // bar
                widths.Add(b[j] == 'w' ? wide : narrow); // space
            }
        }

        // Stop: wide bar, narrow space, narrow bar (1101).
        widths.Add(wide);
        widths.Add(narrow);
        widths.Add(narrow);

        return widths;
    }

    /// <summary>Encodes a string into Codabar module widths.</summary>
    /// <param name="value">The value to encode.</param>
    /// <returns>The module widths (bar/space alternating, starting with a bar).</returns>
    public static IReadOnlyList<int> EncodeCodabar(string value)
    {
        // Wikipedia table mapping (bars: 1=wide, spaces: 0=wide) for the standard symbol set.
        // Ensure start/stop are present; default to A ... B if missing.
        var raw = (value ?? string.Empty).Trim().ToUpperInvariant();
        if (raw.Length == 0)
        {
            throw new ArgumentException("Codabar requires a non-empty value.");
        }

        static bool HasStartStop(string s)
        {
            if (s.Length < 2)
            {
                return false;
            }

            var isStart = s[0] is 'A' or 'B' or 'C' or 'D';
            var isStop = s[^1] is 'A' or 'B' or 'C' or 'D';
            return isStart && isStop;
        }

        var text = HasStartStop(raw) ? raw : $"A{raw}B";

        static (string spaceBits, string barBits) Map(char ch) => ch switch
        {
            '0' => ("001", "0001"),
            '1' => ("001", "0010"),
            '2' => ("010", "0001"),
            '3' => ("100", "1000"),
            '4' => ("001", "0100"),
            '5' => ("001", "1000"),
            '6' => ("100", "0001"),
            '7' => ("100", "0010"),
            '8' => ("100", "0100"),
            '9' => ("010", "1000"),
            '-' => ("010", "0010"),
            '$' => ("010", "0100"),
            '.' => ("000", "0001"),
            '/' => ("000", "0010"),
            ':' => ("000", "0100"),
            '+' => ("000", "1000"),
            'A' => ("011", "0100"),
            'B' => ("110", "0001"),
            'C' => ("011", "0001"),
            'D' => ("011", "0010"),
            _ => throw new ArgumentException($"Codabar does not support character '{ch}'."),
        };

        const int narrow = 1;
        const int wide = 3;

        var widths = new List<int>(text.Length * 8);

        for (var idx = 0; idx < text.Length; idx++)
        {
            var ch = text[idx];
            var (spaceBits, barBits) = Map(ch);

            // Bars: 4 bits, 1=wide.
            int BarWidth(int pos) => barBits[pos] == '1' ? wide : narrow;
            // Spaces: 3 bits, 0=wide (per the Wikipedia mapping table).
            int SpaceWidth(int pos) => spaceBits[pos] == '0' ? wide : narrow;

            widths.Add(BarWidth(0));
            widths.Add(SpaceWidth(0));
            widths.Add(BarWidth(1));
            widths.Add(SpaceWidth(1));
            widths.Add(BarWidth(2));
            widths.Add(SpaceWidth(2));
            widths.Add(BarWidth(3));

            // Inter-character narrow space (except after the last char).
            if (idx != text.Length - 1)
            {
                widths.Add(narrow);
            }
        }

        return widths;
    }

    private static readonly string[] EanL =
    [
        "0001101", "0011001", "0010011", "0111101", "0100011", "0110001", "0101111", "0111011", "0110111", "0001011",
    ];

    private static readonly string[] EanG =
    [
        "0100111", "0110011", "0011011", "0100001", "0011101", "0111001", "0000101", "0010001", "0001001", "0010111",
    ];

    private static readonly string[] EanR =
    [
        "1110010", "1100110", "1101100", "1000010", "1011100", "1001110", "1010000", "1000100", "1001000", "1110100",
    ];

    private static readonly string[] Ean13Parity =
    [
        "LLLLLL", "LLGLGG", "LLGGLG", "LLGGGL", "LGLLGG", "LGGLLG", "LGGGLL", "LGLGLG", "LGLGGL", "LGGLGL",
    ];

    private static int ComputeEanCheckDigit(string digitsWithoutCheck)
    {
        // digitsWithoutCheck is 7/11/12 digits depending on the symbology.
        var sum = 0;
        var weight3 = true;
        for (var i = digitsWithoutCheck.Length - 1; i >= 0; i--)
        {
            var d = digitsWithoutCheck[i] - '0';
            sum += weight3 ? d * 3 : d;
            weight3 = !weight3;
        }

        var mod = sum % 10;
        return (10 - mod) % 10;
    }

    /// <summary>Encodes a string into an EAN-13 bit pattern.</summary>
    /// <param name="value">The value to encode (12 or 13 digits).</param>
    /// <param name="checksumText">The calculated checksum digit.</param>
    /// <returns>The bit pattern (1=bar, 0=space).</returns>
    public static string EncodeEan13(string value, out string checksumText)
    {
        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.Length != 12 && digits.Length != 13)
        {
            throw new ArgumentException("EAN-13 requires 12 or 13 digits.");
        }

        if (digits.Length == 12)
        {
            var check = ComputeEanCheckDigit(digits);
            digits += check.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            var expected = ComputeEanCheckDigit(digits[..12]);
            if (digits[12] - '0' != expected)
            {
                throw new ArgumentException("Invalid EAN-13 check digit.");
            }
        }

        checksumText = digits[^1].ToString();

        var first = digits[0] - '0';
        var parity = Ean13Parity[first];

        var sb = new StringBuilder(95);
        sb.Append("101");
        // Digits 2..7 (index 1..6).
        for (var i = 1; i <= 6; i++)
        {
            var d = digits[i] - '0';
            sb.Append(parity[i - 1] == 'G' ? EanG[d] : EanL[d]);
        }

        sb.Append("01010");
        for (var i = 7; i <= 12; i++)
        {
            var d = digits[i] - '0';
            sb.Append(EanR[d]);
        }

        sb.Append("101");
        return sb.ToString();
    }

    /// <summary>Encodes a string into a UPC-A bit pattern.</summary>
    /// <param name="value">The value to encode (11 or 12 digits).</param>
    /// <param name="checksumText">The calculated checksum digit.</param>
    /// <returns>The bit pattern (1=bar, 0=space).</returns>
    public static string EncodeUpcA(string value, out string checksumText)
    {
        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.Length != 11 && digits.Length != 12)
        {
            throw new ArgumentException("UPC-A requires 11 or 12 digits.");
        }

        if (digits.Length == 11)
        {
            var check = ComputeEanCheckDigit(digits);
            digits += check.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            var expected = ComputeEanCheckDigit(digits[..11]);
            if (digits[11] - '0' != expected)
            {
                throw new ArgumentException("Invalid UPC-A check digit.");
            }
        }

        checksumText = digits[^1].ToString();

        var sb = new StringBuilder(95);
        sb.Append("101");
        for (var i = 0; i < 6; i++)
        {
            var d = digits[i] - '0';
            sb.Append(EanL[d]);
        }

        sb.Append("01010");
        for (var i = 6; i < 12; i++)
        {
            var d = digits[i] - '0';
            sb.Append(EanR[d]);
        }

        sb.Append("101");
        return sb.ToString();
    }

    /// <summary>Encodes a string into an EAN-8 bit pattern.</summary>
    /// <param name="value">The value to encode (7 or 8 digits).</param>
    /// <param name="checksumText">The calculated checksum digit.</param>
    /// <returns>The bit pattern (1=bar, 0=space).</returns>
    public static string EncodeEan8(string value, out string checksumText)
    {
        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.Length != 7 && digits.Length != 8)
        {
            throw new ArgumentException("EAN-8 requires 7 or 8 digits.");
        }

        if (digits.Length == 7)
        {
            var check = ComputeEanCheckDigit(digits);
            digits += check.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            var expected = ComputeEanCheckDigit(digits[..7]);
            if (digits[7] - '0' != expected)
            {
                throw new ArgumentException("Invalid EAN-8 check digit.");
            }
        }

        checksumText = digits[^1].ToString();

        var sb = new StringBuilder(67);
        sb.Append("101");
        for (var i = 0; i < 4; i++)
        {
            var d = digits[i] - '0';
            sb.Append(EanL[d]);
        }

        sb.Append("01010");
        for (var i = 4; i < 8; i++)
        {
            var d = digits[i] - '0';
            sb.Append(EanR[d]);
        }

        sb.Append("101");
        return sb.ToString();
    }

    /// <summary>Encodes an ISBN as an EAN-13 bit pattern.</summary>
    /// <param name="value">The ISBN-10 or ISBN-13 value to encode.</param>
    /// <param name="checksumText">The calculated checksum digit.</param>
    /// <returns>The bit pattern (1=bar, 0=space).</returns>
    public static string EncodeIsbnAsEan13(string value, out string checksumText)
    {
        var raw = new string(value.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (raw.Length == 10)
        {
            // ISBN-10 -> EAN-13: 978 + first 9 digits + EAN check.
            var core = raw[..9];
            if (!core.All(char.IsDigit))
            {
                throw new ArgumentException("Invalid ISBN-10.");
            }

            return EncodeEan13("978" + core, out checksumText);
        }

        if (raw.Length == 13)
        {
            if (!raw.All(char.IsDigit))
            {
                throw new ArgumentException("Invalid ISBN-13.");
            }

            return EncodeEan13(raw, out checksumText);
        }

        throw new ArgumentException("ISBN requires 10 or 13 characters.");
    }

    /// <summary>Encodes an ISSN as an EAN-13 bit pattern.</summary>
    /// <param name="value">The 8-character ISSN value.</param>
    /// <param name="checksumText">The calculated checksum digit.</param>
    /// <returns>The bit pattern (1=bar, 0=space).</returns>
    public static string EncodeIssnAsEan13(string value, out string checksumText)
    {
        // ISSN EAN-13: 977 + first 7 digits + 00 + EAN check.
        var raw = new string(value.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (raw.Length != 8)
        {
            throw new ArgumentException("ISSN requires 8 characters.");
        }

        var core = raw[..7];
        if (!core.All(char.IsDigit))
        {
            throw new ArgumentException("Invalid ISSN.");
        }

        return EncodeEan13("977" + core + "00", out checksumText);
    }

    /// <summary>Encodes a Pharmacode value and returns the bar geometry.</summary>
    /// <param name="value">The Pharmacode numeric value.</param>
    /// <param name="barHeight">The bar height in SVG units.</param>
    /// <param name="quietZone">The quiet zone in modules.</param>
    /// <returns>The bar rectangles and view-box width.</returns>
    public static (IReadOnlyList<BarcodeRect> Bars, double VbWidth) EncodePharmacode(
        string value,
        double barHeight,
        int quietZone)
    {
        ArgumentNullException.ThrowIfNull(value);

        // Pharmacode one-track: numbers 3..131070.
        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
        {
            throw new ArgumentException("Pharmacode requires a numeric value.");
        }

        if (n is < 3 or > 131070)
        {
            throw new ArgumentException("Pharmacode value must be in range 3..131070.");
        }

        var bars = new List<(int width, bool isWide)>();
        while (n > 0)
        {
            if (n % 2 == 0)
            {
                bars.Add((2, true));
                n = (n - 2) / 2;
            }
            else
            {
                bars.Add((1, false));
                n = (n - 1) / 2;
            }
        }

        bars.Reverse();

        double x = Math.Max(0, quietZone);
        var rects = new List<BarcodeRect>(bars.Count);
        foreach (var b in bars)
        {
            rects.Add(new BarcodeRect(x, 0, b.width, barHeight));
            x += b.width + 1; // 1 module gap.
        }

        var vbWidth = x + Math.Max(0, quietZone);
        if (vbWidth <= 0)
        {
            vbWidth = 1;
        }

        return (rects, vbWidth);
    }

    // POSTNET digit encoding from Wikipedia (weights 7,4,2,1,0). 1=full bar, 0=half bar.
    private static readonly Dictionary<char, string> PostnetDigitBits = new()
    {
        ['0'] = "11000",
        ['1'] = "00011",
        ['2'] = "00101",
        ['3'] = "00110",
        ['4'] = "01001",
        ['5'] = "01010",
        ['6'] = "01100",
        ['7'] = "10001",
        ['8'] = "10010",
        ['9'] = "10100",
    };

    /// <summary>Encodes a POSTNET value and returns the bar geometry.</summary>
    /// <param name="value">The 5, 9 or 11 digit ZIP value.</param>
    /// <param name="barHeight">The full-bar height in SVG units.</param>
    /// <param name="quietZone">The quiet zone in modules.</param>
    /// <param name="checksumText">The calculated checksum digit.</param>
    /// <returns>The bar rectangles and view-box width.</returns>
    public static (IReadOnlyList<BarcodeRect> Bars, double VbWidth) EncodePostnet(
        string value,
        double barHeight,
        int quietZone,
        out string checksumText)
    {
        ArgumentNullException.ThrowIfNull(value);

        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.Length is not (5 or 9 or 11))
        {
            throw new ArgumentException("POSTNET requires 5, 9, or 11 digits (ZIP / ZIP+4 / Delivery Point).");
        }

        var sum = digits.Sum(ch => ch - '0');
        var check = (10 - (sum % 10)) % 10;
        checksumText = check.ToString(CultureInfo.InvariantCulture);

        var payload = digits + checksumText;

        var fullH = barHeight;
        var halfH = barHeight / 2.0;
        var halfY = fullH - halfH;

        double x = Math.Max(0, quietZone);
        var rects = new List<BarcodeRect>();

        // Start frame bar (full).
        rects.Add(new BarcodeRect(x, 0, 1, fullH));
        x += 2; // bar(1) + space(1)

        foreach (var ch in payload)
        {
            var bits = PostnetDigitBits[ch];
            for (var i = 0; i < 5; i++)
            {
                var full = bits[i] == '1';
                rects.Add(full
                    ? new BarcodeRect(x, 0, 1, fullH)
                    : new BarcodeRect(x, halfY, 1, halfH));
                x += 2;
            }
        }

        // Stop frame bar (full).
        rects.Add(new BarcodeRect(x, 0, 1, fullH));
        x += 1;

        var vbWidth = x + Math.Max(0, quietZone);
        if (vbWidth <= 0)
        {
            vbWidth = 1;
        }

        return (rects, vbWidth);
    }

    // RM4SCC patterns and symbol matrix from Wikipedia.
    // Top patterns (values 1..6) and bottom patterns (values 1..6).
    private static readonly string[] Rm4Patterns = ["0011", "0101", "0110", "1001", "1010", "1100"];

    // Matrix indexed by [topValue-1, bottomValue-1].
    private static readonly char[,] Rm4Matrix = new char[6, 6]
    {
        { '0', '1', '2', '3', '4', '5' },
        { '6', '7', '8', '9', 'A', 'B' },
        { 'C', 'D', 'E', 'F', 'G', 'H' },
        { 'I', 'J', 'K', 'L', 'M', 'N' },
        { 'O', 'P', 'Q', 'R', 'S', 'T' },
        { 'U', 'V', 'W', 'X', 'Y', 'Z' },
    };

    private static readonly Dictionary<char, (string Top, string Bottom)> Rm4CharToBits = BuildRm4CharToBits();

    private static Dictionary<char, (string Top, string Bottom)> BuildRm4CharToBits()
    {
        var dict = new Dictionary<char, (string Top, string Bottom)>();
        for (var r = 0; r < 6; r++)
        {
            for (var c = 0; c < 6; c++)
            {
                dict[Rm4Matrix[r, c]] = (Rm4Patterns[r], Rm4Patterns[c]);
            }
        }

        return dict;
    }

    /// <summary>Encodes an RM4SCC value and returns the bar geometry.</summary>
    /// <param name="value">The alphanumeric value to encode.</param>
    /// <param name="barHeight">The full-bar height in SVG units.</param>
    /// <param name="quietZone">The quiet zone in modules.</param>
    /// <param name="checksumText">The calculated checksum character.</param>
    /// <returns>The bar rectangles and view-box width.</returns>
    public static (IReadOnlyList<BarcodeRect> Bars, double VbWidth) EncodeRm4scc(
        string value,
        double barHeight,
        int quietZone,
        out string checksumText)
    {
        ArgumentNullException.ThrowIfNull(value);

        var text = new string(value.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (string.IsNullOrEmpty(text))
        {
            throw new ArgumentException("RM4SCC requires alphanumeric input.");
        }

        // Only symbols present in the Wikipedia table (0-9, A-Z).
        foreach (var ch in text)
        {
            if (!(ch is >= '0' and <= '9') && !(ch is >= 'A' and <= 'Z'))
            {
                throw new ArgumentException($"RM4SCC does not support character '{ch}'.");
            }
        }

        // Compute checksum per Wikipedia: sum top values and bottom values separately, mod 6, 0 => 6.
        var sumTop = 0;
        var sumBottom = 0;
        foreach (var ch in text)
        {
            if (!Rm4CharToBits.TryGetValue(ch, out var bits))
            {
                throw new ArgumentException($"RM4SCC does not support character '{ch}'.");
            }

            var t = Array.IndexOf(Rm4Patterns, bits.Top) + 1;
            var b = Array.IndexOf(Rm4Patterns, bits.Bottom) + 1;
            sumTop += t;
            sumBottom += b;
        }

        var topVal = sumTop % 6;
        topVal = topVal == 0 ? 6 : topVal;
        var bottomVal = sumBottom % 6;
        bottomVal = bottomVal == 0 ? 6 : bottomVal;

        var checkChar = Rm4Matrix[topVal - 1, bottomVal - 1];

        checksumText = checkChar.ToString();

        // Encode start + data + checksum + stop.
        // Start/stop are single bars; we use an ascender for start and a descender for stop.
        var h = barHeight;
        var third = h / 3.0;
        var trackerY = third;
        var trackerH = third;

        static BarcodeRect BarRect(double x, bool top, bool bottom, double h, double trackerY, double trackerH)
        {
            return (top, bottom) switch
            {
                (false, false) => new BarcodeRect(x, trackerY, 1, trackerH), // tracker
                (true, false) => new BarcodeRect(x, 0, 1, trackerY + trackerH), // ascender
                (false, true) => new BarcodeRect(x, trackerY, 1, h - trackerY), // descender
                _ => new BarcodeRect(x, 0, 1, h), // full
            };
        }

        double xPos = Math.Max(0, quietZone);
        var rects = new List<BarcodeRect>();

        // Start bar (ascender).
        rects.Add(BarRect(xPos, top: true, bottom: false, h, trackerY, trackerH));
        xPos += 2;

        void AddSymbol(char ch)
        {
            var (topBits, bottomBits) = Rm4CharToBits[ch];
            for (var i = 0; i < 4; i++)
            {
                var top = topBits[i] == '1';
                var bottom = bottomBits[i] == '1';
                rects.Add(BarRect(xPos, top, bottom, h, trackerY, trackerH));
                xPos += 2;
            }
        }

        foreach (var ch in text)
        {
            AddSymbol(ch);
        }

        AddSymbol(checkChar);

        // Stop bar (descender).
        rects.Add(BarRect(xPos, top: false, bottom: true, h, trackerY, trackerH));
        xPos += 1;

        var vbWidth = xPos + Math.Max(0, quietZone);
        if (vbWidth <= 0)
        {
            vbWidth = 1;
        }

        return (rects, vbWidth);
    }

    /// <summary>Encodes a value into an MSI (Modified Plessey) bit pattern.</summary>
    /// <param name="value">The numeric value to encode.</param>
    /// <param name="checksumText">The calculated Mod-10 checksum digit.</param>
    /// <returns>The bit pattern (1=bar, 0=space).</returns>
    public static string EncodeMsiPlessey(string value, out string checksumText)
    {
        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.Length == 0)
        {
            throw new ArgumentException("Plessey (MSI) requires numeric input.");
        }

        // Mod 10 (Luhn) check digit (common).
        var check = ComputeLuhnCheckDigit(digits);
        checksumText = check.ToString(CultureInfo.InvariantCulture);
        digits += checksumText;

        // MSI map from Wikipedia.
        static string DigitMap(char d) => d switch
        {
            '0' => "100100100100",
            '1' => "100100100110",
            '2' => "100100110100",
            '3' => "100100110110",
            '4' => "100110100100",
            '5' => "100110100110",
            '6' => "100110110100",
            '7' => "100110110110",
            '8' => "110100100100",
            '9' => "110100100110",
            _ => throw new ArgumentException("MSI requires numeric input."),
        };

        var sb = new StringBuilder();
        sb.Append("110"); // start
        foreach (var ch in digits)
        {
            sb.Append(DigitMap(ch));
        }

        sb.Append("1001"); // stop
        return sb.ToString();
    }

    private static int ComputeLuhnCheckDigit(string digits)
    {
        var sum = 0;
        var dbl = true;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i] - '0';
            if (dbl)
            {
                d *= 2;
                if (d > 9)
                {
                    d -= 9;
                }
            }

            sum += d;
            dbl = !dbl;
        }

        return (10 - (sum % 10)) % 10;
    }

    /// <summary>Encodes a string into Telepen module widths.</summary>
    /// <param name="value">The ASCII value to encode.</param>
    /// <param name="checksumText">The calculated checksum value.</param>
    /// <returns>The module widths (bar/space alternating, starting with a bar).</returns>
    public static IReadOnlyList<int> EncodeTelepen(string value, out string checksumText)
    {
        // Telepen algorithm per Wikipedia: even parity bytes, little-endian bit order, modulo-127 checksum.
        var bytes = Encoding.ASCII.GetBytes(value ?? string.Empty);

        var sum = 0;
        for (var i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] > 0x7F)
            {
                throw new ArgumentException("Telepen supports ASCII only.");
            }

            sum = (sum + bytes[i]) % 127;
        }

        var check = (127 - sum) % 127;
        checksumText = check.ToString(CultureInfo.InvariantCulture);

        // Build payload: start '_' + data + checksum byte + stop 'z'.
        var payload = new List<byte>(bytes.Length + 3) { (byte)'_' };
        payload.AddRange(bytes);
        payload.Add((byte)check);
        payload.Add((byte)'z');

        // Build bit stream LSB-first with even parity bit as MSB.
        var bitStream = new List<int>(payload.Count * 8);
        foreach (var b0 in payload)
        {
            var b = b0 & 0x7F;
            var ones = CountBits(b);
            var parityBit = ones % 2 == 0 ? 0 : 1; // make total even
            var byteWithParity = b | (parityBit << 7);

            for (var i = 0; i < 8; i++)
            {
                bitStream.Add((byteWithParity >> i) & 1);
            }
        }

        // Encode bit stream into bar/space widths (narrow=1, wide=3).
        // We produce an alternating bar/space width list, starting with a bar.
        const int narrow = 1;
        const int wide = 3;
        var widths = new List<int>();

        var idx = 0;
        while (idx < bitStream.Count)
        {
            if (bitStream[idx] == 1)
            {
                // "1" => narrow bar, narrow space.
                widths.Add(narrow);
                widths.Add(narrow);
                idx += 1;
                continue;
            }

            // Starts with 0.
            if (idx + 1 < bitStream.Count && bitStream[idx + 1] == 0)
            {
                // "00" => wide bar, narrow space.
                widths.Add(wide);
                widths.Add(narrow);
                idx += 2;
                continue;
            }

            if (idx + 2 < bitStream.Count && bitStream[idx] == 0 && bitStream[idx + 1] == 1 && bitStream[idx + 2] == 0)
            {
                // "010" => wide bar, wide space.
                widths.Add(wide);
                widths.Add(wide);
                idx += 3;
                continue;
            }

            // General block 0 1^k 0 with k>=2.
            if (idx + 3 >= bitStream.Count || bitStream[idx] != 0 || bitStream[idx + 1] != 1)
            {
                throw new ArgumentException("Invalid Telepen bit stream.");
            }

            var j = idx + 1;
            while (j < bitStream.Count && bitStream[j] == 1)
            {
                j++;
            }

            if (j >= bitStream.Count || bitStream[j] != 0)
            {
                throw new ArgumentException("Invalid Telepen bit stream.");
            }

            var k = j - (idx + 1); // number of 1s
            if (k < 2)
            {
                throw new ArgumentException("Invalid Telepen bit stream.");
            }

            // Leading "01" => narrow bar, wide space.
            widths.Add(narrow);
            widths.Add(wide);

            // Middle extra 1s (k-2) => narrow bar, narrow space.
            for (var m = 0; m < k - 2; m++)
            {
                widths.Add(narrow);
                widths.Add(narrow);
            }

            // Trailing "10" => narrow bar, wide space.
            widths.Add(narrow);
            widths.Add(wide);

            idx = j + 1;
        }

        return widths;
    }

    /// <summary>Encodes a barcode value into the bar geometry and checksum used by the component.</summary>
    /// <param name="type">The symbology.</param>
    /// <param name="value">The value to encode.</param>
    /// <param name="barHeight">The bar height in SVG units (ignored for 2D symbologies).</param>
    /// <param name="quietZoneModules">The quiet zone in modules.</param>
    /// <param name="errorCorrection">The QR error correction level; ignored by 1D symbologies.</param>
    /// <param name="qrVersion">The QR version (1–40) or 0 for automatic selection; ignored by 1D symbologies.</param>
    /// <returns>The bars or matrix, view-box width/height and checksum text.</returns>
    internal static BarcodeGeometry Encode(
        BarcodeType type,
        string value,
        double barHeight,
        int quietZoneModules,
        QrErrorCorrection errorCorrection = QrErrorCorrection.Q,
        int qrVersion = 0)
    {
        if (type == BarcodeType.QrCode)
        {
            var matrix = QrEncoder.Encode(value, errorCorrection, qrVersion, quietZoneModules);
            return new BarcodeGeometry(Array.Empty<BarcodeRect>(), matrix.Size, matrix.Size, null, matrix);
        }

        switch (type)
        {
            case BarcodeType.Code128:
            {
                var widths = EncodeCode128B(value, out var checksum);
                var (bars, width) = CreateFromWidths(widths, barHeight, quietZoneModules);
                return new BarcodeGeometry(bars, width, BarsHeight(bars, barHeight), checksum.ToString(CultureInfo.InvariantCulture));
            }

            case BarcodeType.Code39:
            {
                var widths = EncodeCode39(value);
                var (bars, width) = CreateFromWidths(widths, barHeight, quietZoneModules);
                return new BarcodeGeometry(bars, width, BarsHeight(bars, barHeight), null);
            }

            case BarcodeType.Codabar:
            {
                var widths = EncodeCodabar(value);
                var (bars, width) = CreateFromWidths(widths, barHeight, quietZoneModules);
                return new BarcodeGeometry(bars, width, BarsHeight(bars, barHeight), null);
            }

            case BarcodeType.Itf:
            {
                var widths = EncodeItf(value);
                var (bars, width) = CreateFromWidths(widths, barHeight, quietZoneModules);
                return new BarcodeGeometry(bars, width, BarsHeight(bars, barHeight), null);
            }

            case BarcodeType.Ean13:
            {
                var bits = EncodeEan13(value, out var check);
                var (bars, width) = CreateFromBits(bits, barHeight, quietZoneModules);
                return new BarcodeGeometry(bars, width, BarsHeight(bars, barHeight), check);
            }

            case BarcodeType.Ean8:
            {
                var bits = EncodeEan8(value, out var check);
                var (bars, width) = CreateFromBits(bits, barHeight, quietZoneModules);
                return new BarcodeGeometry(bars, width, BarsHeight(bars, barHeight), check);
            }

            case BarcodeType.UpcA:
            {
                var bits = EncodeUpcA(value, out var check);
                var (bars, width) = CreateFromBits(bits, barHeight, quietZoneModules);
                return new BarcodeGeometry(bars, width, BarsHeight(bars, barHeight), check);
            }

            case BarcodeType.Isbn:
            {
                var bits = EncodeIsbnAsEan13(value, out var check);
                var (bars, width) = CreateFromBits(bits, barHeight, quietZoneModules);
                return new BarcodeGeometry(bars, width, BarsHeight(bars, barHeight), check);
            }

            case BarcodeType.Issn:
            {
                var bits = EncodeIssnAsEan13(value, out var check);
                var (bars, width) = CreateFromBits(bits, barHeight, quietZoneModules);
                return new BarcodeGeometry(bars, width, BarsHeight(bars, barHeight), check);
            }

            case BarcodeType.Pharmacode:
            {
                var geometry = EncodePharmacode(value, barHeight, quietZoneModules);
                var bars = geometry.Bars;
                return new BarcodeGeometry(bars, ClampWidth(geometry.VbWidth), BarsHeight(bars, barHeight), null);
            }

            case BarcodeType.Postnet:
            {
                var geometry = EncodePostnet(value, barHeight, quietZoneModules, out var check);
                var bars = geometry.Bars;
                return new BarcodeGeometry(bars, ClampWidth(geometry.VbWidth), BarsHeight(bars, barHeight), check);
            }

            case BarcodeType.Rm4scc:
            {
                var geometry = EncodeRm4scc(value, barHeight, quietZoneModules, out var check);
                var bars = geometry.Bars;
                return new BarcodeGeometry(bars, ClampWidth(geometry.VbWidth), BarsHeight(bars, barHeight), check);
            }

            case BarcodeType.Msi:
            {
                var bits = EncodeMsiPlessey(value, out var check);
                var (bars, width) = CreateFromBits(bits, barHeight, quietZoneModules);
                return new BarcodeGeometry(bars, width, BarsHeight(bars, barHeight), check);
            }

            case BarcodeType.Telepen:
            {
                var widths = EncodeTelepen(value, out var check);
                var (bars, width) = CreateFromWidths(widths, barHeight, quietZoneModules);
                return new BarcodeGeometry(bars, width, BarsHeight(bars, barHeight), check);
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, "Unsupported barcode type.");
        }
    }

    private static (IReadOnlyList<BarcodeRect> Bars, double VbWidth) CreateFromWidths(
        IReadOnlyList<int> widths,
        double barHeight,
        int quietZoneModules)
    {
        ArgumentNullException.ThrowIfNull(widths);

        var rects = new List<BarcodeRect>();
        double x = Math.Max(0, quietZoneModules);
        var isBar = true;
        for (var i = 0; i < widths.Count; i++)
        {
            var w = widths[i];
            if (isBar && w > 0)
            {
                rects.Add(new BarcodeRect(x, 0, w, barHeight));
            }

            x += w;
            isBar = !isBar;
        }

        return (rects, ClampWidth(x + Math.Max(0, quietZoneModules)));
    }

    private static (IReadOnlyList<BarcodeRect> Bars, double VbWidth) CreateFromBits(
        string bits,
        double barHeight,
        int quietZoneModules)
    {
        ArgumentNullException.ThrowIfNull(bits);

        if (bits.Length == 0)
        {
            return (Array.Empty<BarcodeRect>(), 1);
        }

        var rects = new List<BarcodeRect>();
        var quiet = Math.Max(0, quietZoneModules);
        for (var i = 0; i < bits.Length;)
        {
            if (bits[i] != '1')
            {
                i++;
                continue;
            }

            var j = i + 1;
            while (j < bits.Length && bits[j] == '1')
            {
                j++;
            }

            rects.Add(new BarcodeRect(quiet + i, 0, j - i, barHeight));
            i = j;
        }

        return (rects, ClampWidth(quiet + bits.Length + quiet));
    }

    private static double ClampWidth(double width) => width <= 0 ? 1 : width;

    private static double BarsHeight(IReadOnlyList<BarcodeRect> bars, double fallbackHeight)
    {
        if (bars.Count == 0)
        {
            return Math.Max(0, fallbackHeight);
        }

        double max = 0;
        for (var i = 0; i < bars.Count; i++)
        {
            var bar = bars[i];
            max = Math.Max(max, bar.Y + bar.Height);
        }

        return Math.Max(0, max);
    }

    private static int CountBits(int v)
    {
        var c = 0;
        while (v != 0)
        {
            c += v & 1;
            v >>= 1;
        }

        return c;
    }
}
