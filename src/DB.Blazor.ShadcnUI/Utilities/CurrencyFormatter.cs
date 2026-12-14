using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// The currency display and parse engine shared by <c>Input</c>, <c>InputGroupInput</c> and
/// <c>NumberField</c>.
/// </summary>
/// <remarks>
/// <para>
/// The components keep their own value contracts (a raw invariant string in the inputs, a
/// <c>decimal?</c> in <c>NumberField</c>); this class owns only the parts that must not drift
/// between them: the ISO 4217 code → symbol table, the culture clone that renders a foreign
/// currency with its own symbol, the <c>C{decimals}</c> format, and the tolerant parser.
/// </para>
/// <para>
/// .NET has no API that names the symbol of a currency a culture does not use, so the symbol table
/// is one scan of the framework's region data, cached for the process. The display culture is a
/// clone of the caller's culture whose <see cref="NumberFormatInfo.CurrencySymbol"/> is the
/// requested code's symbol: symbol placement, grouping, separators and currency digits stay the
/// caller's, which is why <c>EUR</c> in <c>en-US</c> renders <c>€1,234.50</c> and <c>USD</c> in
/// <c>ru-RU</c> renders <c>1 234,50 $</c>.
/// </para>
/// <para>
/// The parse is deliberately tolerant: the currency symbols and the ISO code are removed, a
/// parenthesized amount takes the minus sign the culture's negative pattern implies
/// (<c>($1,299.99)</c>), and <see cref="TryParseNumber"/> accepts <c>1 234,56</c>,
/// <c>1.234,56</c>, <c>1,234.56</c> and <c>1234.56</c> alike, so a pasted formatted amount always
/// commits the same number.
/// </para>
/// </remarks>
internal static class CurrencyFormatter
{
    /// <summary>
    /// ISO 4217 code → symbol, read once from the framework's region data. .NET has no API that
    /// names the symbol of a currency a culture does not use, so the scan is the only way to render
    /// <c>EUR</c> as <c>€</c> in <c>en-US</c>; the table is process-wide because a field re-renders
    /// far more often than a currency changes.
    /// </summary>
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Symbols = new(
        static () =>
        {
            var symbols = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures).OrderBy(
                         static culture => culture.Name,
                         StringComparer.Ordinal))
            {
                try
                {
                    var region = new RegionInfo(culture.Name);
                    symbols.TryAdd(region.ISOCurrencySymbol, region.CurrencySymbol);
                }
                catch (Exception exception) when (exception is ArgumentException or PlatformNotSupportedException)
                {
                    // A culture without a region (or an app in invariant globalization mode) cannot
                    // name a currency; it contributes nothing to the table.
                }
            }

            return symbols;
        });

    /// <summary>
    /// The cloned display cultures, keyed by the source culture's identity and the fields that
    /// affect the rendering. The key carries the source format so a consumer that mutates a
    /// culture's number format gets a fresh clone instead of a stale one.
    /// </summary>
    private static readonly ConcurrentDictionary<string, CultureInfo> DisplayCultures =
        new(StringComparer.Ordinal);

    /// <summary>True when <paramref name="currency"/> names a currency.</summary>
    public static bool HasCurrency(string? currency) => !string.IsNullOrWhiteSpace(currency);

    /// <summary>
    /// The culture an amount is rendered with: <paramref name="culture"/> itself when no currency is
    /// requested or it already prices in that currency, otherwise a clone whose currency symbol is
    /// the requested code's own (<c>€</c> for <c>EUR</c>). An unknown code renders as the code
    /// itself.
    /// </summary>
    /// <param name="culture">The culture that supplies placement, grouping and digits.</param>
    /// <param name="currency">The ISO 4217 code, or <c>null</c> to keep the culture unchanged.</param>
    /// <returns>The culture to format and parse with.</returns>
    public static CultureInfo DisplayCulture(CultureInfo culture, string? currency)
    {
        ArgumentNullException.ThrowIfNull(culture);

        if (!HasCurrency(currency))
        {
            return culture;
        }

        var number = culture.NumberFormat;
        var key = string.Concat(
            culture.Name,
            "\u001F",
            currency!.Trim().ToUpperInvariant(),
            "\u001F",
            number.CurrencySymbol,
            "\u001F",
            number.CurrencyDecimalDigits.ToString(CultureInfo.InvariantCulture),
            "\u001F",
            number.CurrencyPositivePattern.ToString(CultureInfo.InvariantCulture),
            "\u001F",
            number.CurrencyNegativePattern.ToString(CultureInfo.InvariantCulture));

        return DisplayCultures.GetOrAdd(
            key,
            static (_, state) => BuildCulture(state.Culture, state.Currency),
            new CultureKey(culture, currency!));
    }

    /// <summary>
    /// Formats an amount with the culture's currency format.
    /// </summary>
    /// <param name="value">The amount.</param>
    /// <param name="currency">The ISO 4217 code, or <c>null</c> to keep the culture's own currency.</param>
    /// <param name="decimals">
    /// The requested fraction digits, or <c>null</c> to use the culture's currency digits raised to
    /// the amount's own scale.
    /// </param>
    /// <param name="culture">The culture that supplies placement, grouping and digits.</param>
    /// <param name="minimumDecimals">
    /// A floor for the derived digits (a component's step precision). It never overrides an explicit
    /// <paramref name="decimals"/>.
    /// </param>
    /// <returns>The formatted amount, for example <c>$1,234.50</c>.</returns>
    public static string Format(
        decimal value,
        string? currency,
        int? decimals,
        CultureInfo culture,
        int minimumDecimals = 0)
    {
        ArgumentNullException.ThrowIfNull(culture);

        var displayCulture = DisplayCulture(culture, currency);
        var digits = DecimalsFor(value, decimals, culture, minimumDecimals);
        return value.ToString(string.Concat("C", digits.ToString(CultureInfo.InvariantCulture)), displayCulture);
    }

    /// <summary>
    /// Parses a draft or a consumer's already formatted value.
    /// </summary>
    /// <param name="text">
    /// The text to parse, for example <c>$1,234.50</c>, <c>1 234,50 €</c>, <c>($1,299.99)</c> or
    /// <c>1234.5</c>.
    /// </param>
    /// <param name="currency">
    /// The ISO 4217 code whose symbol may prefix or suffix the text; <c>null</c> still removes the
    /// culture's own symbol.
    /// </param>
    /// <param name="culture">The culture whose separators and sign placement are used.</param>
    /// <param name="value">The parsed amount, or <c>0</c> when the text is not a number.</param>
    /// <returns><c>true</c> when the text is a number.</returns>
    public static bool TryParse(string? text, string? currency, CultureInfo culture, out decimal value)
    {
        ArgumentNullException.ThrowIfNull(culture);

        value = 0m;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var stripped = StripCurrency(text, currency, culture).Trim();

        // The culture's currency format wraps a negative amount in parentheses (en-US renders
        // -1234.5 as "($1,234.50)"); the tolerant parser takes the sign as a prefix instead.
        if (stripped.Length > 1 && stripped[0] == '(' && stripped[^1] == ')')
        {
            stripped = "-" + stripped[1..^1];
        }

        return TryParseNumber(stripped, culture, out value);
    }

    /// <summary>
    /// Tolerant numeric parser. Spaces/narrow spaces/NBSPs and apostrophes are treated as group
    /// separators; when both <c>.</c> and <c>,</c> occur the rightmost one is the decimal
    /// separator; a single separator follows the culture, with a 3-digit grouping fallback.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="culture">The culture whose decimal separator wins an ambiguous single separator.</param>
    /// <param name="value">The parsed value, or <c>0</c> when the text is not a number.</param>
    /// <returns><c>true</c> when the text is a number.</returns>
    public static bool TryParseNumber(string? text, CultureInfo culture, out decimal value)
    {
        ArgumentNullException.ThrowIfNull(culture);

        value = 0m;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var input = text.Trim();
        var buffer = new StringBuilder(input.Length);
        var negative = false;
        var hasSign = false;

        foreach (var character in input)
        {
            if (character is ' ' or '\u00A0' or '\u2009' or '\u202F' or '\'' or '\u2019')
            {
                continue;
            }

            if (character is '+' or '-' or '\u2212')
            {
                if (buffer.Length > 0 || hasSign)
                {
                    return false;
                }

                hasSign = true;
                negative = character is '-' or '\u2212';
                continue;
            }

            if (character is '.' or ',' || character is >= '0' and <= '9')
            {
                buffer.Append(character);
                continue;
            }

            return false;
        }

        if (buffer.Length == 0)
        {
            return false;
        }

        var normalized = NormalizeSeparators(buffer.ToString(), culture);
        if (normalized is null)
        {
            return false;
        }

        if (negative)
        {
            normalized = "-" + normalized;
        }

        return decimal.TryParse(
            normalized,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out value);
    }

    /// <summary>
    /// The raw value contract of the text inputs: invariant decimal text without grouping or a
    /// symbol. <c>1234.50m</c> keeps its scale (<c>1234.50</c>), so a consumer's formatting
    /// survives a commit.
    /// </summary>
    /// <param name="value">The amount.</param>
    /// <returns>The invariant decimal text.</returns>
    public static string Raw(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>The number of fraction digits a decimal actually carries.</summary>
    /// <param name="value">The amount.</param>
    /// <returns>The scale, <c>0</c>..<c>28</c>.</returns>
    public static int Scale(decimal value) =>
        Math.Clamp((decimal.GetBits(value)[3] >> 16) & 0x7F, 0, 28);

    /// <summary>
    /// The display precision: the explicit <paramref name="decimals"/> wins, otherwise the culture's
    /// currency digits raised to the amount's own scale and the caller's floor, so an unrounded
    /// amount keeps its extra digits in the display.
    /// </summary>
    private static int DecimalsFor(decimal value, int? decimals, CultureInfo culture, int minimumDecimals)
    {
        if (decimals is { } configured)
        {
            return Math.Clamp(configured, 0, 10);
        }

        return Math.Clamp(
            Math.Max(
                Math.Max(Scale(value), Math.Clamp(minimumDecimals, 0, 10)),
                culture.NumberFormat.CurrencyDecimalDigits),
            0,
            10);
    }

    /// <summary>Removes the currency symbol(s) and the ISO code a formatted value can carry.</summary>
    private static string StripCurrency(string text, string? currency, CultureInfo culture)
    {
        var stripped = RemoveMarker(text, DisplayCulture(culture, currency).NumberFormat.CurrencySymbol);
        stripped = RemoveMarker(stripped, culture.NumberFormat.CurrencySymbol);
        return RemoveMarker(stripped, currency?.Trim());

        static string RemoveMarker(string value, string? marker) =>
            string.IsNullOrEmpty(marker)
                ? value
                : value.Replace(marker, string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Clones the culture so the requested ISO code is rendered with the symbol that currency
    /// actually uses (<c>$</c> for <c>USD</c>, <c>€</c> for <c>EUR</c>, <c>¥</c> for <c>JPY</c>) at
    /// the position the culture puts its own currency. An unknown code renders as the code itself.
    /// </summary>
    private static CultureInfo BuildCulture(CultureInfo culture, string currency)
    {
        var code = currency.Trim().ToUpperInvariant();
        if (string.Equals(CurrencyOf(culture), code, StringComparison.OrdinalIgnoreCase))
        {
            return culture;
        }

        var clone = (CultureInfo)culture.Clone();
        clone.NumberFormat.CurrencySymbol =
            Symbols.Value.TryGetValue(code, out var symbol) && !string.IsNullOrEmpty(symbol)
                ? symbol
                : code;
        return clone;
    }

    /// <summary>The ISO 4217 currency of a culture's region, or <c>null</c> when it cannot be read.</summary>
    private static string? CurrencyOf(CultureInfo culture)
    {
        try
        {
            return new RegionInfo(culture.Name).ISOCurrencySymbol;
        }
        catch (Exception exception) when (exception is ArgumentException or PlatformNotSupportedException)
        {
            // The invariant culture (and a custom culture) has no region, and an app built with
            // InvariantGlobalization cannot read one; there is no symbol to keep.
            return null;
        }
    }

    /// <summary>Keeps one decimal separator and drops group separators.</summary>
    private static string? NormalizeSeparators(string text, CultureInfo culture)
    {
        var decimalSeparator = culture.NumberFormat.NumberDecimalSeparator;
        var dot = text.LastIndexOf('.');
        var comma = text.LastIndexOf(',');

        var decimalIndex = -1;
        if (dot >= 0 && comma >= 0)
        {
            decimalIndex = Math.Max(dot, comma);
        }
        else if (dot >= 0)
        {
            decimalIndex = IsGroupSeparator(text, '.', decimalSeparator) ? -1 : dot;
        }
        else if (comma >= 0)
        {
            decimalIndex = IsGroupSeparator(text, ',', decimalSeparator) ? -1 : comma;
        }

        var builder = new StringBuilder(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character is not ('.' or ','))
            {
                builder.Append(character);
                continue;
            }

            if (index == decimalIndex)
            {
                builder.Append('.');
            }
        }

        var result = builder.ToString();
        if (result.Length == 0 || result is "." or "-")
        {
            return null;
        }

        // A trailing decimal point ("12.") is still a valid commit of 12, but "..." is not.
        return result.EndsWith('.') ? result[..^1] : result;
    }

    /// <summary>
    /// True when <paramref name="separator"/> groups the whole number: a 1–3 digit head followed by
    /// one or more 3-digit groups. A single occurrence of the culture's decimal separator is a
    /// decimal point even when the digits happen to look grouped (<c>"1.234"</c> in en-US), but two
    /// or more occurrences mean grouping (<c>"1.234.567"</c>).
    /// </summary>
    private static bool IsGroupSeparator(string text, char separator, string decimalSeparator)
    {
        var occurrences = text.Count(character => character == separator);
        if (occurrences == 0 || (separator == decimalSeparator.FirstOrDefault() && occurrences < 2))
        {
            return false;
        }

        var index = 0;
        var head = 0;
        while (index < text.Length && text[index] is >= '0' and <= '9')
        {
            head++;
            index++;
            if (head > 3)
            {
                return false;
            }
        }

        if (head == 0)
        {
            return false;
        }

        while (index < text.Length)
        {
            if (text[index] != separator)
            {
                return false;
            }

            index++;
            var group = 0;
            while (index < text.Length && text[index] is >= '0' and <= '9')
            {
                group++;
                index++;
            }

            if (group != 3)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The factory state of <see cref="DisplayCulture"/>.</summary>
    private readonly record struct CultureKey(CultureInfo Culture, string Currency);
}
