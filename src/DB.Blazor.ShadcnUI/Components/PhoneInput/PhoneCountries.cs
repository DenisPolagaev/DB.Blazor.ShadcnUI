namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The built-in <see cref="PhoneInput"/> country catalog. It covers fifty common calling regions
/// with a hand-checked dial code, national mask and digit-length window.
/// </summary>
/// <remarks>
/// The list is a plain <see cref="IReadOnlyList{T}"/> of records: a consumer can pass a filtered
/// list through <see cref="PhoneInput.Countries"/>, or build a custom list with additional regions,
/// without touching this class.
/// </remarks>
public static class PhoneCountries
{
    /// <summary>The default country when <see cref="PhoneInput.Country"/> is not set.</summary>
    public const string DefaultIso2 = "US";

    /// <summary>United States (<c>+1</c>).</summary>
    public static PhoneCountry UnitedStates { get; } = new()
    {
        Iso2 = "US",
        Name = "United States",
        DialCode = "+1",
        NationalPattern = "(000) 000-0000",
        MinNationalDigits = 10,
        MaxNationalDigits = 10,
    };

    /// <summary>All built-in countries, alphabetically by ISO code.</summary>
    public static IReadOnlyList<PhoneCountry> All { get; } = CreateCatalog();

    /// <summary>Finds a catalog entry by ISO-3166 alpha-2 code (case-insensitive).</summary>
    public static PhoneCountry? FindByIso2(IEnumerable<PhoneCountry> countries, string? iso2)
    {
        ArgumentNullException.ThrowIfNull(countries);

        return string.IsNullOrWhiteSpace(iso2)
            ? null
            : countries.FirstOrDefault(country =>
                string.Equals(country.Iso2, iso2.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static PhoneCountry[] CreateCatalog() =>
    [
        UnitedStates,
        Entry("CA", "Canada", "+1", "(000) 000-0000", 10, 10),
        Entry("GB", "United Kingdom", "+44", "0000 000000", 9, 10),
        Entry("RU", "Russia", "+7", "(000) 000-00-00", 10, 10),
        Entry("DE", "Germany", "+49", "0000 0000000", 10, 11),
        Entry("FR", "France", "+33", "0 00 00 00 00", 9, 9),
        Entry("ES", "Spain", "+34", "000 00 00 00", 9, 9),
        Entry("IT", "Italy", "+39", "000 000 0000", 9, 10),
        Entry("PT", "Portugal", "+351", "000 000 000", 9, 9),
        Entry("NL", "Netherlands", "+31", "00 000 0000", 9, 9),
        Entry("BE", "Belgium", "+32", "000 00 00 00", 9, 9),
        Entry("CH", "Switzerland", "+41", "00 000 00 00", 9, 9),
        Entry("AT", "Austria", "+43", "0000 000000", 10, 10),
        Entry("PL", "Poland", "+48", "000 000 000", 9, 9),
        Entry("CZ", "Czechia", "+420", "000 000 000", 9, 9),
        Entry("SK", "Slovakia", "+421", "000 000 000", 9, 9),
        Entry("UA", "Ukraine", "+380", "00 000 0000", 9, 9),
        Entry("KZ", "Kazakhstan", "+7", "000 000 00 00", 10, 10),
        Entry("BY", "Belarus", "+375", "00 000 00 00", 9, 9),
        Entry("TR", "Türkiye", "+90", "000 000 00 00", 10, 10),
        Entry("IL", "Israel", "+972", "00 000 0000", 9, 9),
        Entry("AE", "United Arab Emirates", "+971", "00 000 0000", 9, 9),
        Entry("SA", "Saudi Arabia", "+966", "00 000 0000", 9, 9),
        Entry("IN", "India", "+91", "00000 00000", 10, 10),
        Entry("CN", "China", "+86", "000 0000 0000", 11, 11),
        Entry("JP", "Japan", "+81", "00 0000 0000", 10, 10),
        Entry("KR", "South Korea", "+82", "00 0000 0000", 9, 10),
        Entry("SG", "Singapore", "+65", "0000 0000", 8, 8),
        Entry("AU", "Australia", "+61", "000 000 000", 9, 9),
        Entry("NZ", "New Zealand", "+64", "000 000 0000", 8, 10),
        Entry("BR", "Brazil", "+55", "(00) 00000-0000", 10, 11),
        Entry("MX", "Mexico", "+52", "000 000 0000", 10, 10),
        Entry("AR", "Argentina", "+54", "00 0000 0000", 10, 10),
        Entry("CL", "Chile", "+56", "0 0000 0000", 9, 9),
        Entry("CO", "Colombia", "+57", "000 000 0000", 10, 10),
        Entry("ZA", "South Africa", "+27", "00 000 0000", 9, 9),
        Entry("EG", "Egypt", "+20", "00 0000 0000", 9, 10),
        Entry("NG", "Nigeria", "+234", "000 000 0000", 10, 10),
        Entry("KE", "Kenya", "+254", "000 000000", 9, 9),
        Entry("SE", "Sweden", "+46", "00 000 00 00", 7, 9),
        Entry("NO", "Norway", "+47", "000 00 000", 8, 8),
        Entry("DK", "Denmark", "+45", "00 00 00 00", 8, 8),
        Entry("FI", "Finland", "+358", "000 000 0000", 9, 10),
        Entry("IE", "Ireland", "+353", "00 000 0000", 7, 9),
        Entry("GR", "Greece", "+30", "000 000 0000", 10, 10),
        Entry("RO", "Romania", "+40", "000 000 000", 9, 9),
        Entry("HU", "Hungary", "+36", "00 000 0000", 9, 9),
        Entry("BG", "Bulgaria", "+359", "00 000 0000", 9, 9),
        Entry("RS", "Serbia", "+381", "00 000 0000", 9, 9),
        Entry("HR", "Croatia", "+385", "00 000 0000", 9, 9),
    ];

    private static PhoneCountry Entry(
        string iso2,
        string name,
        string dialCode,
        string nationalPattern,
        int minDigits,
        int maxDigits) => new()
        {
            Iso2 = iso2,
            Name = name,
            DialCode = dialCode,
            NationalPattern = nationalPattern,
            MinNationalDigits = minDigits,
            MaxNationalDigits = maxDigits,
        };
}
