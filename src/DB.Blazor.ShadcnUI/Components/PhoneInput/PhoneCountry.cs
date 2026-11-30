namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One entry of the <see cref="PhoneInput"/> country catalog: the ISO-3166 alpha-2 code, the
/// English name, the E.164 dial code and the national-number rules the field formats and
/// validates against.
/// </summary>
/// <remarks>
/// <para>
/// ReUI's phone input reads the same facts from <c>libphonenumber-js</c> (a metadata table with
/// per-country patterns, possible lengths and prefix rules). The Blazor port intentionally does
/// not add that dependency: a catalog entry carries a compact national mask plus a digit-length
/// window, which is enough for progressive formatting and the two validation rules this component
/// exposes. Number portability, mobile/landline distinctions and per-region prefix rules are not
/// modelled; pass a custom <see cref="PhoneInput.Countries"/> list when an application needs stricter metadata.
/// </para>
/// </remarks>
public sealed record PhoneCountry
{
    /// <summary>ISO-3166 alpha-2 code, upper case (<c>US</c>, <c>GB</c>, …).</summary>
    public required string Iso2 { get; init; }

    /// <summary>English display name (<c>United States</c>).</summary>
    public required string Name { get; init; }

    /// <summary>E.164 dial code including the plus sign (<c>+1</c>, <c>+44</c>).</summary>
    public required string DialCode { get; init; }

    /// <summary>
    /// National-number mask in the library's mask alphabet: <c>0</c> is a digit, every other
    /// character is a literal. It describes the longest accepted national number; a partial value
    /// only reaches the literals it has digits for.
    /// </summary>
    public required string NationalPattern { get; init; }

    /// <summary>Alias of <see cref="NationalPattern"/> matching the upstream <c>mask</c> naming.</summary>
    public string Mask => NationalPattern;

    /// <summary>Fewest national digits a valid number may have.</summary>
    public int MinNationalDigits { get; init; }

    /// <summary>Most national digits a valid number may have.</summary>
    public int MaxNationalDigits { get; init; }

    /// <summary>
    /// The country flag as a pair of regional-indicator emoji, derived from <see cref="Iso2"/>.
    /// No image assets or flag package are required.
    /// </summary>
    public string Flag
    {
        get
        {
            var iso = Iso2.ToUpperInvariant();
            if (iso.Length != 2 || iso[0] < 'A' || iso[0] > 'Z' || iso[1] < 'A' || iso[1] > 'Z')
            {
                return string.Empty;
            }

            return string.Concat(
                char.ConvertFromUtf32(0x1F1E6 + (iso[0] - 'A')),
                char.ConvertFromUtf32(0x1F1E6 + (iso[1] - 'A')));
        }
    }
}
