using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A credit-card field group with live brand detection, number/expiry/CVC formatting, Luhn
/// validation and an optional card-face preview that flips to the security-code side.
/// </summary>
/// <remarks>
/// <para>
/// The visual card is a port of Kibo's <c>credit-card</c> primitives (front/back faces, chip,
/// magstripe and the hover flip), but the component owns the input state as well: bind
/// <see cref="Value"/> or the individual <see cref="Number"/>, <see cref="Expiry"/>,
/// <see cref="Cvc"/> and <see cref="Name"/> parameters. Individual changes are also raised through
/// their own callbacks, so a host can bind either shape.
/// </para>
/// <para>
/// The number is grouped 4-4-4-4 (4-6-5 for American Express and 4-6-4 for Diners Club), the
/// expiry is normalised to <c>MM/YY</c>, and the CVC is capped at four digits for Amex and three
/// for every other network. <see cref="Validate"/> is optional-field friendly: an empty field is
/// valid, so a required card is enforced with DataAnnotations on the bound model.
/// </para>
/// </remarks>
public partial class CreditCardInput : ShadcnComponent
{
    private string _number = string.Empty;
    private string _expiry = string.Empty;
    private string _cvc = string.Empty;
    private string _name = string.Empty;
    private bool _flipped;
    private bool _cvcFocused;
    private CreditCardValue? _lastValue;
    private bool _hasLastValue;
    private string? _lastNumber;
    private string? _lastExpiry;
    private string? _lastCvc;
    private string? _lastName;
    private CreditCardBrand _lastDetectedBrand;

    /// <summary>The ambient form context, used to notify <c>EditForm</c> after a change.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The complete card value; two-way bindable.</summary>
    [Parameter]
    public CreditCardValue? Value { get; set; }

    /// <summary>Fires with the complete card value after every edit.</summary>
    [Parameter]
    public EventCallback<CreditCardValue> ValueChanged { get; set; }

    /// <summary>The formatted card number.</summary>
    [Parameter]
    public string? Number { get; set; }

    /// <summary>Fires with the formatted card number.</summary>
    [Parameter]
    public EventCallback<string?> NumberChanged { get; set; }

    /// <summary>The expiry in <c>MM/YY</c> form.</summary>
    [Parameter]
    public string? Expiry { get; set; }

    /// <summary>Fires with the normalised expiry.</summary>
    [Parameter]
    public EventCallback<string?> ExpiryChanged { get; set; }

    /// <summary>The card security code.</summary>
    [Parameter]
    public string? Cvc { get; set; }

    /// <summary>Fires with the CVC.</summary>
    [Parameter]
    public EventCallback<string?> CvcChanged { get; set; }

    /// <summary>The cardholder name.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Fires with the cardholder name.</summary>
    [Parameter]
    public EventCallback<string?> NameChanged { get; set; }

    /// <summary>
    /// A card-network override. <see cref="CreditCardBrand.Unknown"/> (the default) detects the
    /// brand from the number; any other value pins the preview and validation to that network.
    /// </summary>
    [Parameter]
    public CreditCardBrand Brand { get; set; }

    /// <summary>Fires when the detected network changes.</summary>
    [Parameter]
    public EventCallback<CreditCardBrand> BrandChanged { get; set; }

    /// <summary>Disables every field and the preview flip.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Renders the values but prevents edits.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Shows the cardholder-name field. Defaults to <c>true</c>.</summary>
    [Parameter]
    public bool ShowName { get; set; } = true;

    /// <summary>Shows the CVC field. Defaults to <c>true</c>.</summary>
    [Parameter]
    public bool ShowCvc { get; set; } = true;

    /// <summary>Shows the card-face preview above the fields. Defaults to <c>true</c>.</summary>
    [Parameter]
    public bool ShowPreview { get; set; } = true;

    /// <summary>Accessible name of the field group.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Expression for validation messages when the component is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<CreditCardValue?>>? ValueExpression { get; set; }

    /// <summary>Alias of <see cref="ValueExpression"/>; either one participates in validation.</summary>
    [Parameter]
    public Expression<Func<CreditCardValue?>>? Expression { get; set; }

    /// <inheritdoc />
    protected override string SlotName => "credit-card-input";

    /// <summary>The network recognised from the number, ignoring <see cref="Brand"/>.</summary>
    public CreditCardBrand DetectedBrand => DetectBrand(_number);

    /// <summary>The network in effect: the explicit <see cref="Brand"/> or the detected one.</summary>
    public CreditCardBrand EffectiveBrand => Brand == CreditCardBrand.Unknown ? DetectedBrand : Brand;

    /// <summary>True when <see cref="Validate"/> reports no errors.</summary>
    public bool IsValid => Validate().Count == 0;

    private Expression<Func<CreditCardValue?>>? EffectiveValueExpression => ValueExpression ?? Expression;

    private bool IsDisabled => Disabled;

    private bool IsReadOnly => ReadOnly;

    private string NumberId => $"{ElementId}-number";

    private string ExpiryId => $"{ElementId}-expiry";

    private string CvcId => $"{ElementId}-cvc";

    private string NameId => $"{ElementId}-name";

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Credit card");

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

            return EffectiveValueExpression is not null &&
                   CurrentEditContext?.GetValidationMessages(
                       FieldIdentifier.Create(EffectiveValueExpression)).Any() == true;
        }
    }

    private string? Classes => MergeClass("cn-credit-card-input flex w-full max-w-md flex-col gap-4");

    private string? NumberInputClasses => MergeClass(
        "cn-credit-card-number h-9 w-full min-w-0 rounded-md border border-input bg-transparent " +
        "px-3 py-1 pr-20 text-base shadow-xs outline-none transition-colors " +
        "placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-[3px] " +
        "focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50 " +
        "read-only:cursor-default md:text-sm");

    private string? FieldInputClasses => MergeClass(
        "cn-credit-card-field h-9 w-full min-w-0 rounded-md border border-input bg-transparent " +
        "px-3 py-1 text-base shadow-xs outline-none transition-colors " +
        "placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-[3px] " +
        "focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50 " +
        "read-only:cursor-default md:text-sm");

    private string? GridClasses => Cn.Join(
        "grid gap-3",
        ShowCvc ? "grid-cols-2" : "grid-cols-1");

    private string EffectiveLabel => ShadcnLocalizer.Get("Card number");

    private string ExpiryLabel => ShadcnLocalizer.Get("Expiry");

    private string CvcLabel => ShadcnLocalizer.Get("CVC");

    private string NameLabel => ShadcnLocalizer.Get("Name on card");

    private string BrandText => BrandDisplayName(EffectiveBrand);

    private string NumberDisplay => DigitsOnly(_number).Length == 0
        ? "•••• •••• •••• ••••"
        : FormatNumber(_number, EffectiveBrand);

    private string NameDisplay => string.IsNullOrWhiteSpace(_name)
        ? ShadcnLocalizer.Get("Card holder")
        : _name.ToUpperInvariant();

    private string ExpiryDisplay => string.IsNullOrWhiteSpace(_expiry) ? "MM/YY" : _expiry;

    private string CvcDisplay => string.IsNullOrWhiteSpace(_cvc)
        ? (EffectiveBrand == CreditCardBrand.AmericanExpress ? "••••" : "•••")
        : _cvc;

    private string FaceStyle =>
        "aspect-ratio: 8560 / 5398; transform-style: preserve-3d; " +
        "transition: transform 700ms ease-in-out; " +
        $"transform: rotateY({(_flipped ? 180 : 0)}deg);";

    private string FrontStyle =>
        $"backface-visibility: hidden; background: {FrontBackground(EffectiveBrand)};";

    private static string BackStyle =>
        "backface-visibility: hidden; transform: rotateY(180deg); background: #111827;";

    /// <summary>Returns the network encoded by a card number prefix.</summary>
    public static CreditCardBrand DetectBrand(string? number)
    {
        var digits = DigitsOnly(number);
        if (digits.Length == 0)
        {
            return CreditCardBrand.Unknown;
        }

        if (digits[0] == '4')
        {
            return CreditCardBrand.Visa;
        }

        if (digits.StartsWith("34", StringComparison.Ordinal) ||
            digits.StartsWith("37", StringComparison.Ordinal))
        {
            return CreditCardBrand.AmericanExpress;
        }

        if (IsMaestroPrefix(digits))
        {
            return CreditCardBrand.Maestro;
        }

        if (PrefixInRange(digits, 2, 51, 55) ||
            PrefixInRange(digits, 4, 2221, 2720))
        {
            return CreditCardBrand.Mastercard;
        }

        if (digits.StartsWith("6011", StringComparison.Ordinal) ||
            digits.StartsWith("65", StringComparison.Ordinal) ||
            PrefixInRange(digits, 3, 644, 649) ||
            PrefixInRange(digits, 6, 622126, 622925))
        {
            return CreditCardBrand.Discover;
        }

        if (PrefixInRange(digits, 4, 3528, 3589))
        {
            return CreditCardBrand.Jcb;
        }

        if (PrefixInRange(digits, 3, 300, 305) ||
            digits.StartsWith("36", StringComparison.Ordinal) ||
            digits.StartsWith("38", StringComparison.Ordinal))
        {
            return CreditCardBrand.DinersClub;
        }

        if (digits.StartsWith("62", StringComparison.Ordinal))
        {
            return CreditCardBrand.UnionPay;
        }

        return CreditCardBrand.Unknown;
    }

    /// <summary>Returns the display name of a network.</summary>
    public static string BrandDisplayName(CreditCardBrand brand) => brand switch
    {
        CreditCardBrand.Visa => "Visa",
        CreditCardBrand.Mastercard => "Mastercard",
        CreditCardBrand.AmericanExpress => "Amex",
        CreditCardBrand.Discover => "Discover",
        CreditCardBrand.Jcb => "JCB",
        CreditCardBrand.DinersClub => "Diners Club",
        CreditCardBrand.UnionPay => "UnionPay",
        CreditCardBrand.Maestro => "Maestro",
        _ => "Card",
    };

    /// <summary>The compact brand slug written to <c>data-brand</c>.</summary>
    public static string BrandSlug(CreditCardBrand brand) => brand switch
    {
        CreditCardBrand.AmericanExpress => "amex",
        CreditCardBrand.DinersClub => "diners",
        _ => brand.ToString().ToLowerInvariant(),
    };

    /// <summary>Returns the number of digits a network's security code has.</summary>
    public static int GetCvcLength(CreditCardBrand brand) =>
        brand == CreditCardBrand.AmericanExpress ? 4 : 3;

    /// <summary>Returns the exact digit count of a network, or <c>0</c> when it varies.</summary>
    public static int GetFixedNumberLength(CreditCardBrand brand) => brand switch
    {
        CreditCardBrand.AmericanExpress => 15,
        CreditCardBrand.DinersClub => 14,
        _ => 0,
    };

    /// <summary>Returns the maximum number of digits accepted for a network.</summary>
    public static int GetMaxNumberLength(CreditCardBrand brand) => brand switch
    {
        CreditCardBrand.AmericanExpress => 15,
        CreditCardBrand.DinersClub => 14,
        _ => 19,
    };

    /// <summary>Groups a card number: 4-4-4-4, 4-6-5 for Amex and 4-6-4 for Diners.</summary>
    public static string FormatNumber(string? number, CreditCardBrand? brand = null)
    {
        var digits = DigitsOnly(number);
        var resolved = brand is { } value && value != CreditCardBrand.Unknown
            ? value
            : DetectBrand(digits);

        var maximum = GetMaxNumberLength(resolved);
        if (digits.Length > maximum)
        {
            digits = digits[..maximum];
        }

        var groups = resolved switch
        {
            CreditCardBrand.AmericanExpress => new[] { 4, 6, 5 },
            CreditCardBrand.DinersClub => new[] { 4, 6, 4 },
            _ => new[] { 4, 4, 4, 4, 3 },
        };

        var builder = new System.Text.StringBuilder(digits.Length + 4);
        var offset = 0;
        foreach (var size in groups)
        {
            if (offset >= digits.Length)
            {
                break;
            }

            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            var length = Math.Min(size, digits.Length - offset);
            builder.Append(digits, offset, length);
            offset += length;
        }

        return builder.ToString();
    }

    /// <summary>Normalises free-form expiry input to <c>MM/YY</c>.</summary>
    public static string FormatExpiry(string? expiry)
    {
        var digits = DigitsOnly(expiry);
        if (digits.Length > 4)
        {
            digits = digits[..4];
        }

        return digits.Length <= 2 ? digits : $"{digits[..2]}/{digits[2..]}";
    }

    /// <summary>Parses an <c>MM/YY</c> expiry into a month and a four-digit year.</summary>
    public static bool TryParseExpiry(string? expiry, out int month, out int year)
    {
        month = 0;
        year = 0;
        var digits = DigitsOnly(expiry);
        if (digits.Length != 4 ||
            !int.TryParse(digits[..2], NumberStyles.None, CultureInfo.InvariantCulture, out month) ||
            !int.TryParse(digits[2..], NumberStyles.None, CultureInfo.InvariantCulture, out var shortYear) ||
            month is < 1 or > 12)
        {
            return false;
        }

        year = 2000 + shortYear;
        return true;
    }

    /// <summary>Returns true when a parseable expiry is before <paramref name="today"/>'s month.</summary>
    public static bool IsExpired(string? expiry, DateOnly today) =>
        TryParseExpiry(expiry, out var month, out var year) &&
        (year < today.Year || (year == today.Year && month < today.Month));

    /// <summary>Returns true when the card number passes the Luhn checksum.</summary>
    public static bool PassesLuhn(string? number)
    {
        var digits = DigitsOnly(number);
        if (digits.Length == 0)
        {
            return false;
        }

        var sum = 0;
        var doubleDigit = false;
        for (var index = digits.Length - 1; index >= 0; index--)
        {
            var digit = digits[index] - '0';
            if (doubleDigit)
            {
                digit *= 2;
                if (digit > 9)
                {
                    digit -= 9;
                }
            }

            sum += digit;
            doubleDigit = !doubleDigit;
        }

        return sum % 10 == 0;
    }

    /// <summary>Keeps only ASCII digits.</summary>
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

    /// <summary>
    /// Validates a complete value. An empty field is valid; non-empty fields must be well formed,
    /// the number must pass Luhn and the CVC must match the network's length.
    /// </summary>
    public static IReadOnlyList<string> ValidateValue(CreditCardValue? value)
    {
        if (value is null)
        {
            return Array.Empty<string>();
        }

        var brand = value.Brand == CreditCardBrand.Unknown
            ? DetectBrand(value.Number)
            : value.Brand;

        return ValidateParts(value.Number, value.Expiry, value.Cvc, brand);
    }

    /// <summary>Validates the current field state.</summary>
    public IReadOnlyList<string> Validate() =>
        ValidateParts(_number, _expiry, _cvc, EffectiveBrand);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!_hasLastValue ||
            !EqualityComparer<CreditCardValue?>.Default.Equals(Value, _lastValue))
        {
            _hasLastValue = true;
            _lastValue = Value;
            if (Value is not null)
            {
                _number = Value.Number ?? string.Empty;
                _expiry = Value.Expiry ?? string.Empty;
                _cvc = Value.Cvc ?? string.Empty;
                _name = Value.Name ?? string.Empty;
            }
            else
            {
                // A controlled Value cleared by the host must clear the fields too; the individual
                // parameters below may still repopulate them when the host binds those instead.
                _number = string.Empty;
                _expiry = string.Empty;
                _cvc = string.Empty;
                _name = string.Empty;
            }
        }

        if (!string.Equals(Number, _lastNumber, StringComparison.Ordinal))
        {
            _lastNumber = Number;
            _number = Number ?? string.Empty;
        }

        if (!string.Equals(Expiry, _lastExpiry, StringComparison.Ordinal))
        {
            _lastExpiry = Expiry;
            _expiry = Expiry ?? string.Empty;
        }

        if (!string.Equals(Cvc, _lastCvc, StringComparison.Ordinal))
        {
            _lastCvc = Cvc;
            _cvc = Cvc ?? string.Empty;
        }

        if (!string.Equals(Name, _lastName, StringComparison.Ordinal))
        {
            _lastName = Name;
            _name = Name ?? string.Empty;
        }
    }

    private static IReadOnlyList<string> ValidateParts(
        string? number,
        string? expiry,
        string? cvc,
        CreditCardBrand brand)
    {
        var errors = new List<string>(3);
        var digits = DigitsOnly(number);
        if (digits.Length > 0)
        {
            if (digits.Length is < 12 or > 19)
            {
                errors.Add(ShadcnLocalizer.Get("Card number must be 12 to 19 digits."));
            }
            else
            {
                var fixedLength = GetFixedNumberLength(brand);
                if (fixedLength > 0 && digits.Length != fixedLength)
                {
                    errors.Add(ShadcnLocalizer.Format(
                        "Card number must be {0} digits.",
                        fixedLength));
                }
                else if (!PassesLuhn(digits))
                {
                    errors.Add(ShadcnLocalizer.Get("Card number is invalid."));
                }
            }
        }

        var expiryDigits = DigitsOnly(expiry);
        if (expiryDigits.Length > 0)
        {
            if (expiryDigits.Length != 4)
            {
                errors.Add(ShadcnLocalizer.Get("Expiry must be in MM/YY format."));
            }
            else if (!TryParseExpiry(expiry, out _, out _))
            {
                errors.Add(ShadcnLocalizer.Get("Expiry month is invalid."));
            }
        }

        var cvcDigits = DigitsOnly(cvc);
        if (cvcDigits.Length > 0)
        {
            if (brand == CreditCardBrand.Unknown)
            {
                if (cvcDigits.Length is not (3 or 4))
                {
                    errors.Add(ShadcnLocalizer.Get("CVC must be 3 or 4 digits."));
                }
            }
            else
            {
                var expected = GetCvcLength(brand);
                if (cvcDigits.Length != expected)
                {
                    errors.Add(ShadcnLocalizer.Format("CVC must be {0} digits.", expected));
                }
            }
        }

        return errors;
    }

    private async Task HandleNumberAsync(ChangeEventArgs args)
    {
        if (IsDisabled || IsReadOnly)
        {
            return;
        }

        var raw = args.Value?.ToString();
        var detected = DetectBrand(raw);
        var brand = Brand == CreditCardBrand.Unknown ? detected : Brand;
        var formatted = FormatNumber(raw, brand);

        _number = formatted;
        Number = formatted;
        _lastNumber = formatted;

        await NumberChanged.InvokeAsync(formatted);
        await EmitValueAsync();
    }

    private async Task HandleExpiryAsync(ChangeEventArgs args)
    {
        if (IsDisabled || IsReadOnly)
        {
            return;
        }

        var formatted = FormatExpiry(args.Value?.ToString());
        _expiry = formatted;
        Expiry = formatted;
        _lastExpiry = formatted;

        await ExpiryChanged.InvokeAsync(formatted);
        await EmitValueAsync();
    }

    private async Task HandleCvcAsync(ChangeEventArgs args)
    {
        if (IsDisabled || IsReadOnly)
        {
            return;
        }

        var digits = DigitsOnly(args.Value?.ToString());
        var maximum = EffectiveBrand == CreditCardBrand.AmericanExpress ? 4 : 3;
        if (digits.Length > maximum)
        {
            digits = digits[..maximum];
        }

        _cvc = digits;
        Cvc = digits;
        _lastCvc = digits;

        await CvcChanged.InvokeAsync(digits);
        await EmitValueAsync();
    }

    private async Task HandleNameAsync(ChangeEventArgs args)
    {
        if (IsDisabled || IsReadOnly)
        {
            return;
        }

        var value = args.Value?.ToString() ?? string.Empty;
        _name = value;
        Name = value;
        _lastName = value;

        await NameChanged.InvokeAsync(value);
        await EmitValueAsync();
    }

    private async Task EmitValueAsync()
    {
        var value = new CreditCardValue
        {
            Number = _number,
            Expiry = _expiry,
            Cvc = _cvc,
            Name = _name,
            Brand = EffectiveBrand,
        };

        _lastValue = value;
        Value = value;
        await ValueChanged.InvokeAsync(value);

        var detected = DetectedBrand;
        if (detected != _lastDetectedBrand)
        {
            _lastDetectedBrand = detected;
            await BrandChanged.InvokeAsync(detected);
        }

        NotifyFieldChanged();
    }

    private void NotifyFieldChanged()
    {
        if (CurrentEditContext is not null && EffectiveValueExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(EffectiveValueExpression));
        }
    }

    private void HandlePreviewEnter()
    {
        if (!IsDisabled)
        {
            _flipped = true;
        }
    }

    private void HandlePreviewLeave()
    {
        if (!_cvcFocused)
        {
            _flipped = false;
        }
    }

    private void HandleCvcFocus(FocusEventArgs _)
    {
        _cvcFocused = true;
        _flipped = true;
    }

    private void HandleCvcBlur(FocusEventArgs _)
    {
        _cvcFocused = false;
        _flipped = false;
    }

    private void HandleFrontFocus()
    {
        _cvcFocused = false;
        _flipped = false;
    }

    private void ToggleFlip()
    {
        if (!IsDisabled)
        {
            _flipped = !_flipped;
        }
    }

    private static string FrontBackground(CreditCardBrand brand) => brand switch
    {
        CreditCardBrand.Visa => "linear-gradient(135deg, #1a1f71 0%, #2f3a9e 55%, #11134a 100%)",
        CreditCardBrand.Mastercard => "linear-gradient(135deg, #1d1d1f 0%, #3d2b1f 55%, #1a1a1a 100%)",
        CreditCardBrand.AmericanExpress => "linear-gradient(135deg, #0a5c9e 0%, #1d8fd1 100%)",
        CreditCardBrand.Discover => "linear-gradient(135deg, #3a1d10 0%, #c2410c 100%)",
        CreditCardBrand.Jcb => "linear-gradient(135deg, #0b3566 0%, #b91c1c 100%)",
        CreditCardBrand.DinersClub => "linear-gradient(135deg, #0f3d3e 0%, #115e59 100%)",
        CreditCardBrand.UnionPay => "linear-gradient(135deg, #7f1d1d 0%, #b91c1c 45%, #1e3a8a 100%)",
        CreditCardBrand.Maestro => "linear-gradient(135deg, #111827 0%, #be123c 100%)",
        _ => "linear-gradient(135deg, #0f172a 0%, #334155 100%)",
    };

    private static bool PrefixInRange(string digits, int length, int minimum, int maximum)
    {
        if (digits.Length < length ||
            !int.TryParse(digits[..length], NumberStyles.None, CultureInfo.InvariantCulture, out var prefix))
        {
            return false;
        }

        return prefix >= minimum && prefix <= maximum;
    }

    private static bool IsMaestroPrefix(string digits)
    {
        if (digits.Length < 4)
        {
            return false;
        }

        if (!int.TryParse(digits[..4], NumberStyles.None, CultureInfo.InvariantCulture, out var prefix))
        {
            return false;
        }

        return prefix is 5018 or 5020 or 5038 or 5893 or 6304 or 6759 or 6761 or 6762 or 6763;
    }
}
