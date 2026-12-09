using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui-style <c>PhoneInput</c>: a country selector plus a national-number field that formats
/// progressively, emits E.164 and validates a compact per-country length/prefix rule set.
/// </summary>
/// <remarks>
/// <para>
/// The API is modelled on ReUI's <c>PhoneInput</c> (which wraps <c>react-phone-number-input</c>):
/// <see cref="Country"/> and <see cref="Countries"/> replace the library's metadata table, while the
/// selector reuses the library's <see cref="Select{TItem}"/> instead of a combobox. The port does
/// not bundle <c>libphonenumber-js</c>; see <see cref="PhoneCountry"/> for the documented subset.
/// </para>
/// <para>
/// <see cref="Value"/> is always the canonical E.164 string (<c>+14155552671</c>) or <c>null</c>.
/// Typing or pasting a value that starts with <c>+</c> (or <c>00</c>) detects the dial code and
/// switches the country. Changing the country keeps the national digits when they fit the new
/// country's maximum length and clears them otherwise; the country's mask always re-applies.
/// </para>
/// <para>
/// The field is optional: an empty value produces no validation errors, so a required phone number
/// should be enforced with a DataAnnotations <c>[Required]</c> on the bound model.
/// </para>
/// </remarks>
public partial class PhoneInput : ShadcnComponent
{
    private PhoneCountry _selected = PhoneCountries.UnitedStates;
    private string _digits = string.Empty;
    private string? _rawPlusText;
    private int _inputVersion;
    private string? _lastValue;
    private string? _lastCountryParameter;

    /// <summary>The ambient form context, used to notify <c>EditForm</c> after a change.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>Canonical E.164 value (<c>+14155552671</c>), or <c>null</c> when empty.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Value change callback; emits E.164, or <c>null</c> when the field is cleared.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>ISO-3166 alpha-2 code of the selected country (<c>US</c> by default).</summary>
    [Parameter]
    public string? Country { get; set; }

    /// <summary>Country change callback; receives the new ISO-3166 alpha-2 code.</summary>
    [Parameter]
    public EventCallback<string?> CountryChanged { get; set; }

    /// <summary>
    /// The country list. <c>null</c> uses <see cref="PhoneCountries.All"/>; a custom list replaces
    /// (and may extend) the built-in catalog.
    /// </summary>
    [Parameter]
    public IReadOnlyList<PhoneCountry>? Countries { get; set; }

    /// <summary>Renders the country selector; <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowCountrySelect { get; set; } = true;

    /// <summary>Disables the selector and the number field.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Makes the number read-only (the selector stays disabled as well).</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Placeholder; by default the selected country's national mask skeleton.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Native <c>name</c> for the number field, so plain forms post the E.164 value.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Accessible name of the number field.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Explicit id of the number field; needed by a <c>FieldLabel For</c>.</summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>Marks the number field <c>required</c> and <c>aria-required</c>.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>The number field's <c>autocomplete</c>; <c>tel</c> by default.</summary>
    [Parameter]
    public string? AutoComplete { get; set; }

    /// <summary>Expression for validation messages when the field is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>The catalog actually in use.</summary>
    private IReadOnlyList<PhoneCountry> Catalog =>
        Countries is { Count: > 0 } ? Countries : PhoneCountries.All;

    /// <summary>True when the current value passes <see cref="Validate"/>.</summary>
    public bool IsValid => Validate().Count == 0;

    /// <summary>The rendered national value (formatted), or the raw international text while typing.</summary>
    private string? DisplayValue =>
        _rawPlusText ?? (_digits.Length == 0 ? string.Empty : FormatNational(_selected, _digits));

    private string? EffectivePlaceholder =>
        Placeholder ?? MaskFormatter.Placeholder(_selected.NationalPattern, '_');

    private bool IsDisabled => Disabled || ReadOnly;

    private bool IsInvalid
    {
        get
        {
            if (AdditionalAttributes is { } attributes &&
                attributes.TryGetValue("aria-invalid", out var invalid) &&
                string.Equals(invalid?.ToString(), "true", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return ValueExpression is not null &&
                   CurrentEditContext?.GetValidationMessages(FieldIdentifier.Create(ValueExpression)).Any() == true;
        }
    }

    private string? Classes =>
        MergeClass("cn-phone-input flex w-full min-w-0 items-center");

    /// <summary>Splatted root attributes with the explicit <c>Class</c>/<c>Style</c> winning.</summary>
    private IReadOnlyDictionary<string, object>? RootAttributes => FormAttributeSplat.Root(AdditionalAttributes);

    private string? InputClasses =>
        Cn.Join(
            "cn-input h-9 w-full min-w-0 flex-1 rounded-e-md rounded-s-none border border-input " +
            "bg-transparent px-3 py-1 text-base shadow-xs outline-none transition-[color,box-shadow] " +
            "placeholder:text-muted-foreground disabled:cursor-not-allowed disabled:opacity-50 " +
            "read-only:cursor-default md:text-sm",
            IsInvalid ? "border-destructive ring-destructive/20" : null);

    private string? CountryTriggerClasses =>
        Cn.Join(
            "cn-phone-input-country h-9 w-auto shrink-0 gap-1 rounded-s-md rounded-e-none border border-input " +
            "bg-transparent px-2 text-sm shadow-xs outline-none hover:bg-accent/50 " +
            "disabled:cursor-not-allowed disabled:opacity-50",
            IsInvalid ? "border-destructive ring-destructive/20" : null);

    /// <summary>
    /// Returns the validation messages for the current value. An empty value is valid/optional;
    /// a non-empty value must have a national length inside the selected country's window and,
    /// when written in E.164, must carry that country's dial code.
    /// </summary>
    public IReadOnlyList<string> Validate()
    {
        if (string.IsNullOrWhiteSpace(Value))
        {
            return Array.Empty<string>();
        }

        var errors = new List<string>(2);
        var national = DigitsOnly(Value);
        var dial = DigitsOnly(_selected.DialCode);
        var trimmed = Value.TrimStart();
        var international = trimmed.StartsWith('+') ||
                            trimmed.StartsWith("00", StringComparison.Ordinal);

        if (international && national.StartsWith(dial, StringComparison.Ordinal))
        {
            national = national[dial.Length..];
        }

        if (national.Length == 0)
        {
            errors.Add(ShadcnLocalizer.Get("Phone number is too short."));
            return errors;
        }

        if (national.Length < _selected.MinNationalDigits)
        {
            errors.Add(ShadcnLocalizer.Get("Phone number is too short."));
        }
        else if (national.Length > _selected.MaxNationalDigits)
        {
            errors.Add(ShadcnLocalizer.Get("Phone number is too long."));
        }

        if (international &&
            !DigitsOnly(Value).StartsWith(dial, StringComparison.Ordinal))
        {
            errors.Add(ShadcnLocalizer.Get("Phone number does not match the selected country."));
        }

        return errors;
    }

    /// <summary>Formats national digits with a country's mask, truncating to its maximum length.</summary>
    public static string FormatNational(PhoneCountry country, string? nationalDigits)
    {
        ArgumentNullException.ThrowIfNull(country);

        var digits = DigitsOnly(nationalDigits);
        if (country.MaxNationalDigits > 0 && digits.Length > country.MaxNationalDigits)
        {
            digits = digits[..country.MaxNationalDigits];
        }

        return digits.Length == 0 ? string.Empty : MaskFormatter.Apply(country.NationalPattern, digits);
    }

    /// <summary>Builds the canonical E.164 value, or <c>null</c> when there are no national digits.</summary>
    public static string? ToE164(PhoneCountry country, string? nationalDigits)
    {
        ArgumentNullException.ThrowIfNull(country);

        var digits = DigitsOnly(nationalDigits);
        if (digits.Length == 0)
        {
            return null;
        }

        if (country.MaxNationalDigits > 0 && digits.Length > country.MaxNationalDigits)
        {
            digits = digits[..country.MaxNationalDigits];
        }

        return "+" + DigitsOnly(country.DialCode) + digits;
    }

    /// <summary>
    /// Returns the national digits of <paramref name="value"/>, dropping the country's dial code
    /// when the value is in E.164 (or when a national value accidentally repeats it).
    /// </summary>
    public static string ExtractNationalDigits(PhoneCountry country, string? value)
    {
        ArgumentNullException.ThrowIfNull(country);

        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var digits = DigitsOnly(value);
        var dial = DigitsOnly(country.DialCode);
        var trimmed = value.TrimStart();
        var international = trimmed.StartsWith('+') ||
                            trimmed.StartsWith("00", StringComparison.Ordinal);

        if (international)
        {
            if (digits.StartsWith(dial, StringComparison.Ordinal))
            {
                digits = digits[dial.Length..];
            }
        }
        else if (country.MaxNationalDigits > 0 &&
                 digits.Length == country.MaxNationalDigits + 1 &&
                 digits.StartsWith(dial, StringComparison.Ordinal))
        {
            digits = digits[dial.Length..];
        }

        return country.MaxNationalDigits > 0 && digits.Length > country.MaxNationalDigits
            ? digits[..country.MaxNationalDigits]
            : digits;
    }

    /// <summary>Finds the country whose dial code is the longest prefix of <paramref name="value"/>.</summary>
    public static PhoneCountry? FindCountryByDialCode(
        IEnumerable<PhoneCountry> countries,
        string? value,
        PhoneCountry? preferred = null)
    {
        ArgumentNullException.ThrowIfNull(countries);

        var digits = DigitsOnly(value);
        if (digits.Length == 0)
        {
            return null;
        }

        PhoneCountry? match = null;
        var length = 0;
        foreach (var country in countries)
        {
            var dial = DigitsOnly(country.DialCode);
            if (dial.Length == 0 || !digits.StartsWith(dial, StringComparison.Ordinal))
            {
                continue;
            }

            if (dial.Length > length ||
                (dial.Length == length && preferred is not null &&
                 string.Equals(country.Iso2, preferred.Iso2, StringComparison.OrdinalIgnoreCase)))
            {
                match = country;
                length = dial.Length;
            }
        }

        return match;
    }

    /// <summary>Keeps only ASCII digits from <paramref name="value"/>.</summary>
    public static string DigitsOnly(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (character is >= '0' and <= '9')
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var catalog = Catalog;
        var countryChanged = !string.Equals(Country, _lastCountryParameter, StringComparison.Ordinal);
        var valueChanged = !string.Equals(Value, _lastValue, StringComparison.Ordinal);

        if (countryChanged)
        {
            _lastCountryParameter = Country;
            if (PhoneCountries.FindByIso2(catalog, Country) is { } requested)
            {
                _selected = requested;
            }
            else if (string.IsNullOrWhiteSpace(Country))
            {
                _selected = PhoneCountries.FindByIso2(catalog, PhoneCountries.DefaultIso2) ??
                            catalog[0];
            }
        }

        if (valueChanged)
        {
            _lastValue = Value;
            _rawPlusText = null;
            if (string.IsNullOrWhiteSpace(Country) &&
                TryParseInternational(catalog, Value, _selected, out var detected, out _))
            {
                _selected = detected;
            }

            _digits = ExtractNationalDigits(_selected, Value);
        }

        if (PhoneCountries.FindByIso2(catalog, _selected.Iso2) is null)
        {
            _selected = PhoneCountries.FindByIso2(catalog, PhoneCountries.DefaultIso2) ??
                        catalog[0];
        }

        if (countryChanged && !valueChanged)
        {
            _digits = ExtractNationalDigits(_selected, Value);
            _rawPlusText = null;
        }
    }

    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        if (IsDisabled)
        {
            return;
        }

        var raw = args.Value?.ToString() ?? string.Empty;
        var catalog = Catalog;
        var international = raw.TrimStart().StartsWith('+') ||
                            raw.TrimStart().StartsWith("00", StringComparison.Ordinal);
        var country = _selected;
        var digits = DigitsOnly(raw);

        if (international)
        {
            _rawPlusText = raw;
            if (TryParseInternational(catalog, raw, _selected, out var detected, out var national))
            {
                country = detected;
                digits = national;
            }
        }
        else
        {
            _rawPlusText = null;
            var dial = DigitsOnly(country.DialCode);
            if (digits.Length > country.MaxNationalDigits &&
                digits.StartsWith(dial, StringComparison.Ordinal))
            {
                digits = digits[dial.Length..];
            }
        }

        if (country.MaxNationalDigits > 0 && digits.Length > country.MaxNationalDigits)
        {
            digits = digits[..country.MaxNationalDigits];
        }

        var countryChanged = !string.Equals(country.Iso2, _selected.Iso2, StringComparison.Ordinal);
        _selected = country;
        _digits = digits;

        // The displayed value is formatted, so a paste of the already-bound number can leave the
        // canonical Value unchanged while the DOM still shows the raw digits. Blazor only patches an
        // attribute when the render-tree value changes, so force the input to be recreated in that
        // one case; ordinary typing changes Value and keeps the same element/focus.
        var canonical = ToE164(country, digits);
        if (string.Equals(canonical, Value, StringComparison.Ordinal) &&
            !string.Equals(raw, DisplayValue, StringComparison.Ordinal))
        {
            _inputVersion++;
        }

        if (countryChanged)
        {
            Country = country.Iso2;
            _lastCountryParameter = country.Iso2;
            await CountryChanged.InvokeAsync(country.Iso2);
        }

        await CommitValueAsync(canonical);
    }

    private async Task OnCountrySelectedAsync(PhoneCountry? country)
    {
        if (country is null || string.Equals(country.Iso2, _selected.Iso2, StringComparison.Ordinal))
        {
            return;
        }

        _selected = country;
        Country = country.Iso2;
        _lastCountryParameter = country.Iso2;
        _rawPlusText = null;

        // Documented rule: keep the national digits only when they fit the new country.
        _digits = _digits.Length <= country.MaxNationalDigits ? _digits : string.Empty;

        await CountryChanged.InvokeAsync(country.Iso2);
        await CommitValueAsync(ToE164(country, _digits));
    }

    private void HandleBlur()
    {
        if (_rawPlusText is null)
        {
            return;
        }

        _rawPlusText = null;
        _digits = ExtractNationalDigits(_selected, Value);
    }

    private async Task CommitValueAsync(string? value)
    {
        if (string.Equals(value, Value, StringComparison.Ordinal))
        {
            return;
        }

        Value = value;
        _lastValue = value;
        await ValueChanged.InvokeAsync(value);
        NotifyFieldChanged();
    }

    private void NotifyFieldChanged()
    {
        if (CurrentEditContext is not null && ValueExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(ValueExpression));
        }
    }

    private static bool TryParseInternational(
        IReadOnlyList<PhoneCountry> catalog,
        string? raw,
        PhoneCountry preferred,
        out PhoneCountry country,
        out string nationalDigits)
    {
        country = preferred;
        nationalDigits = string.Empty;

        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var text = raw.TrimStart();
        if (text.StartsWith("00", StringComparison.Ordinal))
        {
            text = "+" + text[2..];
        }

        if (!text.StartsWith('+'))
        {
            return false;
        }

        var digits = DigitsOnly(text);
        if (FindCountryByDialCode(catalog, digits, preferred) is not { } detected)
        {
            return false;
        }

        country = detected;
        var dial = DigitsOnly(detected.DialCode);
        nationalDigits = digits.StartsWith(dial, StringComparison.Ordinal)
            ? digits[dial.Length..]
            : digits;

        return true;
    }
}
