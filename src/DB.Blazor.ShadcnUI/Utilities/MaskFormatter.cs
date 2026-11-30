using System.Globalization;
using System.Text;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// The dependency-free input-mask engine shared by <c>Input</c> and <c>InputGroupInput</c>.
/// </summary>
/// <remarks>
/// <para>
/// The mask alphabet is deliberately tiny (the same one the Blazor port exposes to consumers):
/// <c>0</c> accepts a digit, <c>A</c> accepts a letter, <c>*</c> accepts a letter or a digit, and
/// every other character is a literal emitted in place. diceui's registry component builds on
/// named patterns (<c>phone</c>, <c>creditCard</c>, currency formatters, validators); the port
/// keeps the token machine those patterns compile down to and leaves the named presets to the
/// caller, so no <c>Intl</c> formatting or validation policy ships in the library.
/// </para>
/// <para>
/// <see cref="Apply"/> is idempotent: its output can be fed back as its input (that is what the
/// server round trip and the JS module both do). Characters that do not fit the current token are
/// skipped, so pasting <c>12ab34</c> into <c>00/00</c> yields <c>12/34</c>, and a value longer
/// than the mask is truncated to the mask's capacity.
/// </para>
/// </remarks>
internal static class MaskFormatter
{
    /// <summary>True when <paramref name="mask"/> contains at least one character.</summary>
    public static bool HasMask(string? mask) => !string.IsNullOrEmpty(mask);

    /// <summary>
    /// True when the native input <paramref name="type"/> can carry a masked value. Browsers reject
    /// arbitrary strings for <c>number</c>/<c>date</c>/<c>time</c>/<c>color</c>/<c>file</c> inputs,
    /// so a mask on those types is ignored instead of producing a value the element cannot hold.
    /// </summary>
    public static bool SupportsMask(string? type) => type?.ToLowerInvariant() switch
    {
        null or "" or "text" or "search" or "tel" or "url" or "email" or "password" => true,
        _ => false,
    };

    /// <summary>True for the three token characters of the mask alphabet.</summary>
    public static bool IsToken(char value) => value is '0' or 'A' or '*';

    /// <summary>True when <paramref name="value"/> fills <paramref name="token"/>.</summary>
    public static bool Accepts(char token, char value) => token switch
    {
        '0' => value is >= '0' and <= '9',
        'A' => char.IsLetter(value),
        '*' => char.IsLetterOrDigit(value),
        _ => false,
    };

    /// <summary>
    /// Formats <paramref name="value"/> with <paramref name="mask"/>. Literals are only emitted
    /// while there is still source text to place, so a partial value does not trail separators.
    /// </summary>
    public static string Apply(string? mask, string? value)
    {
        if (string.IsNullOrEmpty(mask))
        {
            return value ?? string.Empty;
        }

        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(mask.Length);
        var index = 0;
        foreach (var token in mask)
        {
            if (IsToken(token))
            {
                while (index < value.Length && !Accepts(token, value[index]))
                {
                    index++;
                }

                if (index >= value.Length)
                {
                    break;
                }

                builder.Append(value[index]);
                index++;
                continue;
            }

            if (index >= value.Length)
            {
                break;
            }

            builder.Append(token);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Extracts the characters that actually fill tokens. Masked and unmasked input both work:
    /// literals (and rejected characters) are skipped, trailing extra characters are ignored.
    /// </summary>
    public static string Unmask(string? mask, string? value)
    {
        if (string.IsNullOrEmpty(mask) || string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        var index = 0;
        foreach (var token in mask)
        {
            if (!IsToken(token))
            {
                if (index >= value.Length)
                {
                    break;
                }

                continue;
            }

            while (index < value.Length && !Accepts(token, value[index]))
            {
                index++;
            }

            if (index >= value.Length)
            {
                break;
            }

            builder.Append(value[index]);
            index++;
        }

        return builder.ToString();
    }

    /// <summary>The placeholder skeleton of a mask: tokens become <paramref name="placeholder"/>.</summary>
    public static string? Placeholder(string? mask, char placeholder)
    {
        if (string.IsNullOrEmpty(mask))
        {
            return null;
        }

        var builder = new StringBuilder(mask.Length);
        foreach (var token in mask)
        {
            builder.Append(IsToken(token) ? placeholder : token);
        }

        return builder.ToString();
    }

    /// <summary>
    /// An HTML <c>pattern</c> equivalent of the mask. HTML anchors the pattern implicitly, and
    /// tokens become one-character classes; <c>\p{L}</c> matches the Unicode letters
    /// <see cref="char.IsLetter(char)"/> accepts.
    /// </summary>
    public static string? Pattern(string? mask)
    {
        if (string.IsNullOrEmpty(mask))
        {
            return null;
        }

        var builder = new StringBuilder(mask.Length * 6);
        foreach (var token in mask)
        {
            switch (token)
            {
                case '0':
                    builder.Append("[0-9]");
                    break;
                case 'A':
                    builder.Append(@"\p{L}");
                    break;
                case '*':
                    builder.Append(@"[\p{L}0-9]");
                    break;
                default:
                    AppendLiteral(builder, token);
                    break;
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// The <c>inputmode</c> the mask implies. A caller-supplied value always wins; a numeric mask
    /// asks the on-screen keyboard for digits; a mask with <c>A</c>/<c>*</c> leaves the attribute
    /// alone (the platform's default text keyboard is the right one).
    /// </summary>
    public static string? InputMode(string? mask, string? configured)
    {
        if (!string.IsNullOrEmpty(configured))
        {
            return configured;
        }

        if (string.IsNullOrEmpty(mask))
        {
            return null;
        }

        foreach (var token in mask)
        {
            if (token is 'A' or '*')
            {
                return null;
            }
        }

        return "numeric";
    }

    /// <summary>The HTML <c>maxlength</c> of a mask (literals count, like the rendered value).</summary>
    public static int? MaxLength(string? mask) =>
        HasMask(mask) ? mask!.Length : null;

    /// <summary>The rendered constraint string, or <c>null</c> when there is no mask.</summary>
    public static string? MaxLengthAttribute(string? mask)
    {
        var length = MaxLength(mask);
        return length?.ToString(CultureInfo.InvariantCulture);
    }

    private static void AppendLiteral(StringBuilder builder, char value)
    {
        // SyntaxCharacter set of the HTML `v` pattern flag (identity escapes are limited there).
        if (value is '^' or '$' or '\\' or '.' or '*' or '+' or '?' or '(' or ')' or '[' or ']' or '{' or '}' or '|')
        {
            builder.Append('\\');
        }

        builder.Append(value);
    }
}
