using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Input</c>: a native <c>&lt;input&gt;</c> with the upstream slot/class contract.
/// </summary>
/// <remarks>
/// <para>
/// The port stays a thin, fully controlled component: <c>Value</c> is the rendered value and
/// <c>ValueChanged</c> fires on <c>input</c>, exactly like the uncontrolled React input.
/// </para>
/// <para>
/// The optional <see cref="Mask"/> adds diceui's <c>MaskInput</c> behaviour without changing the
/// no-mask path: <c>0</c> accepts a digit, <c>A</c> a letter, <c>*</c> a letter or digit, and every
/// other character is a literal. The value is formatted in C# on every render (the server-side
/// fallback) and the <c>dp-input-mask.js</c> module re-formats in place while the user types so the
/// caret does not jump. <see cref="UnmaskedValue"/> exposes the token characters, and
/// <see cref="UnmaskedValueChanged"/> fires once per accepted change.
/// </para>
/// <para>
/// Unlike diceui's component, the port does not bundle named presets (phone, credit card, …) or the
/// validator callbacks: a consumer composes a preset from a mask. The currency scenario is a
/// first-class <see cref="Currency"/> parameter instead of a preset — the amount is formatted from
/// .NET's culture data rather than <c>Intl.NumberFormat</c>, and the string contract of
/// <c>Value</c> is unchanged. Validation still runs through <c>EditForm</c>: a mask or
/// currency change notifies the field described by <c>ValueExpression</c>.
/// </para>
/// </remarks>
public partial class Input : ShadcnTextInputBase<string>, IAsyncDisposable
{
    private ElementReference _input;
    private InputMaskBridge? _bridge;
    private string? _currencyDraft;
    private bool _currencyEditing;
    private CultureInfo? _currencyDisplayCulture;
    private string? _currencyDisplayCultureKey;

    /// <summary>JS runtime used by the optional mask module.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The ambient form context, used only to report user edits to <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>Native input type, <c>text</c> by default — shadcn's <c>type</c> prop.</summary>
    [Parameter]
    public string Type { get; set; } = "text";

    /// <summary>The rendered <c>data-slot</c>, <c>input</c> by default (compositions override it).</summary>
    [Parameter]
    public string DataSlot { get; set; } = "input";

    /// <summary>
    /// Optional mask: <c>0</c> is a digit, <c>A</c> a letter, <c>*</c> a letter or digit, and any
    /// other character is a literal. <c>null</c>/empty keeps the plain input unchanged. Masks
    /// apply to text-entry types only (<c>text</c>, <c>search</c>, <c>tel</c>, <c>url</c>,
    /// <c>email</c>, <c>password</c>); a type with its own value grammar such as <c>number</c> or
    /// <c>date</c> ignores it because the browser rejects literal characters there.
    /// </summary>
    [Parameter]
    public string? Mask { get; set; }

    /// <summary>The character that fills token positions in the placeholder skeleton; <c>_</c> by default.</summary>
    [Parameter]
    public char MaskPlaceholder { get; set; } = '_';

    /// <summary>The token characters of <c>Value</c>, without literals or rejected characters.</summary>
    [Parameter]
    public string? UnmaskedValue { get; set; }

    /// <summary>Fires once per accepted mask edit with the new token characters.</summary>
    [Parameter]
    public EventCallback<string?> UnmaskedValueChanged { get; set; }

    /// <summary>
    /// ISO 4217 currency code (for example <c>USD</c>, <c>EUR</c> or <c>RUB</c>). When set, the field
    /// shows <c>Value</c> in the culture's currency format while it is not focused
    /// (<c>$1,234.50</c>) and the raw number while it is focused (<c>1234.5</c>), so the amount stays
    /// editable; a typed, pasted or already formatted value commits as the raw decimal text
    /// (<c>1234.5</c>, <c>1299.99</c>) through <c>ValueChanged</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>Value</c> keeps its contract: it is the raw, invariant decimal text, never the rendered
    /// currency string. A consumer may pass an already formatted value (<c>$1,234.50</c>) because it
    /// is parsed on the way in and normalized to the raw text on the first commit (Enter or blur);
    /// the model is never rewritten while rendering, so a formatted binding keeps working until the
    /// user touches the field.
    /// </para>
    /// <para>
    /// <see cref="Currency"/> wins over <see cref="Mask"/>: both own the rendered text and a mask
    /// literal would destroy the currency display, so a field with a currency ignores the mask (and
    /// stops feeding <see cref="UnmaskedValue"/>). The display is a literal string, so a native type
    /// with its own value grammar (<c>number</c>, <c>date</c>, …) ignores the currency exactly like it
    /// ignores a mask. The requested code is rendered with its own symbol (<c>€</c> for <c>EUR</c>)
    /// placed by the display culture, and an unknown code renders as the code itself.
    /// </para>
    /// </remarks>
    [Parameter]
    public string? Currency { get; set; }

    /// <summary>
    /// Fraction digits of the currency display. <c>null</c> uses the culture's currency digits (two
    /// for <c>USD</c>), raised to the raw value's own scale so an unrounded amount is not silently
    /// rounded away in the display. An explicit number wins and rounds the display only —
    /// <c>Value</c> keeps every digit that was typed.
    /// </summary>
    [Parameter]
    public int? CurrencyDecimals { get; set; }

    /// <summary>
    /// Culture of the currency display and of parsing: its symbol placement, group/decimal
    /// separators and currency digits. <c>null</c> follows
    /// <see cref="ShadcnLocalizer.CurrentCulture"/>. It is consulted only while
    /// <see cref="Currency"/> is set, so a host that localizes the UI localizes the amount with it.
    /// </summary>
    [Parameter]
    public CultureInfo? CurrencyCulture { get; set; }

    /// <summary>Maximum number of characters accepted by the native input; wins over a mask-derived limit.</summary>
    [Parameter]
    public int? MaxLength { get; set; }

    /// <summary>Minimum number of characters required by native form validation.</summary>
    [Parameter]
    public int? MinLength { get; set; }

    /// <summary>
    /// Native validation <c>pattern</c> (a regular expression). When set it wins over the pattern a
    /// <see cref="Mask"/> would derive.
    /// </summary>
    [Parameter]
    public string? Pattern { get; set; }

    /// <summary>
    /// Native <c>spellcheck</c> hint. <c>null</c> (the default) leaves the browser decision intact;
    /// <c>false</c> renders <c>spellcheck="false"</c>.
    /// </summary>
    [Parameter]
    public bool? SpellCheck { get; set; }

    /// <summary>Focuses the native input when it is first rendered.</summary>
    [Parameter]
    public bool AutoFocus { get; set; }

    /// <summary>
    /// Renders a clear button inside the field while it has a value. The button resets
    /// <c>Value</c> (and the mask tokens) through the normal change callbacks, moves focus back to
    /// the input, and is never rendered on a disabled or read-only field. The field gains a
    /// positioned wrapper, so sizing classes belong on the wrapper's parent (for example
    /// <c>Field</c>) or on <c>Class</c>, which lands on that wrapper.
    /// </summary>
    [Parameter]
    public bool Clearable { get; set; }

    /// <summary>Accessible name of the clear button; <see langword="null"/> uses the localized "Clear".</summary>
    [Parameter]
    public string? ClearButtonLabel { get; set; }

    /// <summary>
    /// Renders a character counter under the field: the current length, and "current / max" when
    /// <see cref="MaxLength"/> is set. The field gains a positioned wrapper, so sizing classes
    /// belong on the wrapper's parent (for example <c>Field</c>) or on <c>Class</c>, which lands on
    /// that wrapper.
    /// </summary>
    [Parameter]
    public bool ShowCharacterCount { get; set; }

    private const string BaseClasses =
        "cn-input w-full min-w-0 outline-none file:inline-flex file:border-0 file:bg-transparent " +
        "file:text-foreground placeholder:text-muted-foreground disabled:pointer-events-none " +
        "disabled:cursor-not-allowed disabled:opacity-50";

    /// <summary>
    /// ISO 4217 code → symbol, read once from the framework's region data. .NET has no API that names
    /// the symbol of a currency a culture does not use, so the scan is the only way to render
    /// <c>EUR</c> as <c>€</c> in <c>en-US</c>; the table is process-wide because a field re-renders
    /// far more often than a currency changes.
    /// </summary>
    /// <remarks>
    /// <c>NumberField</c> keeps the same table for its own currency display. Both belong in one shared
    /// formatter; until that extraction happens the two lists are deliberately identical.
    /// </remarks>
    private static readonly Lazy<IReadOnlyDictionary<string, string>> CurrencySymbols = new(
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

    /// <summary>True when the clear button or the counter needs the wrapper element.</summary>
    private bool NeedsWrapper => Clearable || ShowCharacterCount;

    /// <summary>True when the field has content the clear button can remove.</summary>
    private bool ShowClearButton => Clearable && !Disabled && !ReadOnly && !string.IsNullOrEmpty(Value);

    /// <summary>The class list of the positioned wrapper; the consumer's classes land here.</summary>
    private string? WrapperClasses => MergeClass(ShowCharacterCount ? "grid w-full gap-1" : "w-full");

    private string EffectiveClearLabel => ClearButtonLabel ?? ShadcnLocalizer.Get("Clear");

    /// <summary>
    /// The counter text: the rendered value length, with the limit when one is set. A currency field
    /// counts the raw number, not the formatted amount, so the counter does not change when the
    /// display gains a symbol or a group separator.
    /// </summary>
    private string CounterText
    {
        get
        {
            var length = CurrencyActive ? Value?.Length ?? 0 : DisplayValue?.Length ?? 0;
            return MaxLength is { } max ? $"{length} / {max}" : length.ToString();
        }
    }

    /// <summary>
    /// The mask that actually applies. A currency wins over a mask — both own the rendered text and a
    /// mask literal would destroy the currency display. Native types with their own value grammar
    /// (<c>number</c>, <c>date</c>, <c>time</c>, …) reject literal characters, so a mask on them is
    /// ignored.
    /// </summary>
    private string? EffectiveMask => !CurrencyActive && MaskFormatter.SupportsMask(Type) ? Mask : null;

    /// <summary>
    /// The value written to the DOM: the formatted amount while a currency field is unfocused, the
    /// raw draft while the user edits it, the masked value when a mask applies, otherwise untouched.
    /// </summary>
    private string? DisplayValue
    {
        get
        {
            if (CurrencyActive)
            {
                return _currencyEditing ? _currencyDraft : FormatCurrency(Value);
            }

            return MaskFormatter.HasMask(EffectiveMask) ? MaskFormatter.Apply(EffectiveMask, Value) : Value;
        }
    }

    /// <summary>A mask asks for its skeleton unless the consumer supplied a placeholder.</summary>
    private string? EffectivePlaceholder =>
        Placeholder ?? MaskFormatter.Placeholder(EffectiveMask, MaskPlaceholder);

    /// <summary>
    /// The <c>inputmode</c> the field asks for: a currency amount defaults to the decimal keypad (the
    /// display format is not a native number, so this hint is what opens the right keyboard); an
    /// explicit <c>InputMode</c> always wins.
    /// </summary>
    private string? EffectiveInputMode => CurrencyActive
        ? (string.IsNullOrEmpty(InputMode) ? "decimal" : InputMode)
        : MaskFormatter.InputMode(EffectiveMask, InputMode);

    /// <summary>True when <see cref="Currency"/> names a currency.</summary>
    private bool HasCurrency => !string.IsNullOrWhiteSpace(Currency);

    /// <summary>
    /// True when the currency display replaces the plain or masked value. The display is a literal
    /// string, so it needs the same text-entry types a mask needs: a <c>number</c> or <c>date</c>
    /// input rejects it in the browser.
    /// </summary>
    private bool CurrencyActive => HasCurrency && MaskFormatter.SupportsMask(Type);

    /// <summary>The culture that formats and parses the amount; <see cref="CurrencyCulture"/> wins.</summary>
    private CultureInfo EffectiveCurrencyCulture => CurrencyCulture ?? ShadcnLocalizer.CurrentCulture;

    /// <summary>
    /// The culture the amount is rendered with: <see cref="EffectiveCurrencyCulture"/>, or a clone
    /// whose currency symbol is the requested code's own (<c>€</c> for <c>EUR</c> in <c>en-US</c>).
    /// The clone keeps the culture's symbol placement, grouping and digits.
    /// </summary>
    private CultureInfo CurrencyDisplayCulture
    {
        get
        {
            if (!CurrencyActive)
            {
                return EffectiveCurrencyCulture;
            }

            var culture = EffectiveCurrencyCulture;
            var currency = Currency!;
            var key = string.Concat(culture.Name, "|", currency);
            var cached = _currencyDisplayCulture;
            if (cached is not null &&
                string.Equals(_currencyDisplayCultureKey, key, StringComparison.Ordinal))
            {
                return cached;
            }

            var displayCulture = BuildCurrencyCulture(culture, currency);
            _currencyDisplayCulture = displayCulture;
            _currencyDisplayCultureKey = key;
            return displayCulture;
        }
    }

    /// <summary>
    /// The focus handler, bound by the markup only for a currency field. A plain field receives an
    /// empty callback, which Blazor elides from the render tree, so it dispatches no focus, blur or
    /// keystroke event to .NET and its markup is unchanged.
    /// </summary>
    private EventCallback<FocusEventArgs> FocusHandler =>
        CurrencyActive ? EventCallback.Factory.Create<FocusEventArgs>(this, HandleFocusAsync) : default;

    /// <summary>The blur handler; see <see cref="FocusHandler"/>.</summary>
    private EventCallback<FocusEventArgs> BlurHandler =>
        CurrencyActive ? EventCallback.Factory.Create<FocusEventArgs>(this, HandleBlurAsync) : default;

    /// <summary>The key-down handler (Enter commits); see <see cref="FocusHandler"/>.</summary>
    private EventCallback<KeyboardEventArgs> KeyDownHandler =>
        CurrencyActive ? EventCallback.Factory.Create<KeyboardEventArgs>(this, HandleKeyDownAsync) : default;

    /// <summary>The explicit pattern wins over the one the mask derives.</summary>
    private string? EffectivePattern => Pattern ?? MaskFormatter.Pattern(EffectiveMask);

    /// <summary>The explicit <see cref="MaxLength"/> wins over the mask-derived one.</summary>
    private string? EffectiveMaxLength => MaxLength is { } maxLength
        ? maxLength.ToString(CultureInfo.InvariantCulture)
        : MaskFormatter.MaxLengthAttribute(EffectiveMask);

    private string? MinLengthText => MinLength?.ToString(CultureInfo.InvariantCulture);

    private string? SpellCheckText => SpellCheck is { } spellCheck
        ? (spellCheck ? "true" : "false")
        : null;

    private string? Classes => ShadcnSplat.MergeClass(
        AdditionalAttributes,
        Clearable ? BaseClasses + " pe-9" : MergeClass(BaseClasses));

    private string? Styles => ShadcnSplat.MergeStyle(AdditionalAttributes, Style);

    private IReadOnlyDictionary<string, object>? Attributes => ShadcnSplat.Resolve(
        AdditionalAttributes,
        ("id", EffectiveId),
        ("required", Required),
        ("aria-label", AriaLabel),
        ("aria-describedby", FieldDescribedBy),
        ("aria-invalid", FieldInvalidText),
        ("data-invalid", FieldInvalidText),
        ("autocomplete", AutoComplete),
        ("maxlength", EffectiveMaxLength),
        ("minlength", MinLengthText),
        ("pattern", EffectivePattern),
        ("spellcheck", SpellCheckText),
        ("autofocus", AutoFocus),
        ("inputmode", EffectiveInputMode),
        ("class", Classes),
        ("style", Styles));

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (MaskFormatter.HasMask(EffectiveMask))
        {
            // The server-side fallback: every Value/Mask change re-derives the token string without
            // raising UnmaskedValueChanged (that callback is reserved for user edits).
            UnmaskedValue = MaskFormatter.Unmask(EffectiveMask, Value);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!MaskFormatter.HasMask(EffectiveMask) || Disabled || ReadOnly)
        {
            if (_bridge is not null)
            {
                await _bridge.DetachAsync();
            }

            return;
        }

        _bridge ??= new InputMaskBridge(CommitPasteAsync);
        await _bridge.AttachAsync(Js, _input, EffectiveMask!, MaskPlaceholder);
    }

    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        var raw = args.Value?.ToString();

        if (CurrencyActive)
        {
            if (Disabled || ReadOnly)
            {
                // A programmatic DOM event must not move a field the user cannot edit.
                return;
            }

            // Keep exactly what was typed: re-rendering the draft never changes the DOM value, so the
            // caret stays where it is. Only the parsed number reaches the model.
            _currencyEditing = true;
            _currencyDraft = raw;
            await CommitCurrencyDraftAsync(raw);
            return;
        }

        if (!MaskFormatter.HasMask(EffectiveMask))
        {
            // The pre-mask behaviour, byte for byte: the native value is the model value.
            Value = raw;
            await ValueChanged.InvokeAsync(Value);
            NotifyFieldChanged();
            return;
        }

        if (Disabled || ReadOnly)
        {
            // A masked disabled/read-only input still renders the formatted value, but a programmatic
            // DOM event must not move the model.
            return;
        }

        await CommitAsync(MaskFormatter.Apply(EffectiveMask, raw));
    }

    /// <summary>
    /// Switches the field to editing: the raw number replaces the currency display so the user can
    /// type into it. The draft is neither parsed nor re-formatted until the field loses focus or
    /// Enter is pressed, which is what keeps the caret in place.
    /// </summary>
    private Task HandleFocusAsync(FocusEventArgs args)
    {
        if (!CurrencyActive || Disabled || ReadOnly)
        {
            return Task.CompletedTask;
        }

        _currencyEditing = true;
        _currencyDraft = EditableText(Value);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Leaves editing: the draft is committed as the raw value (when it is a number) and the field
    /// re-renders with the currency display. A draft that is not a number is dropped, so the previous
    /// amount comes back instead of a string the user cannot see.
    /// </summary>
    private async Task HandleBlurAsync(FocusEventArgs args)
    {
        if (!CurrencyActive)
        {
            return;
        }

        var draft = _currencyDraft;
        _currencyEditing = false;
        _currencyDraft = null;

        if (Disabled || ReadOnly)
        {
            return;
        }

        await CommitCurrencyDraftAsync(draft);
    }

    /// <summary>Enter commits the draft and restores the currency display without waiting for blur.</summary>
    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (!string.Equals(args.Key, "Enter", StringComparison.Ordinal) ||
            !CurrencyActive ||
            Disabled ||
            ReadOnly)
        {
            return;
        }

        var draft = _currencyDraft;
        _currencyEditing = false;
        _currencyDraft = null;
        await CommitCurrencyDraftAsync(draft);
    }

    /// <summary>Publishes a parsed draft as the raw value and notifies the form field.</summary>
    private async Task CommitCurrencyDraftAsync(string? draft)
    {
        if (!TryNormalizeCurrency(draft, out var raw) || string.Equals(raw, Value, StringComparison.Ordinal))
        {
            return;
        }

        Value = raw;
        await ValueChanged.InvokeAsync(Value);
        NotifyFieldChanged();
    }

    /// <summary>
    /// Turns a draft into the raw value contract: invariant decimal text without grouping or a
    /// symbol. An empty draft becomes <c>null</c> (the clear button's state); a draft that is not a
    /// number returns <c>false</c> so the caller leaves the model alone.
    /// </summary>
    private bool TryNormalizeCurrency(string? draft, out string? raw)
    {
        raw = null;
        if (string.IsNullOrWhiteSpace(draft))
        {
            return true;
        }

        if (!TryParseCurrency(draft, out var amount))
        {
            return false;
        }

        raw = amount.ToString(CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>
    /// Formats a raw value for the unfocused field. <c>null</c> and an empty string stay exactly as
    /// they are (an empty field renders no value), and a string that is not a number is rendered
    /// untouched instead of being hidden from the user.
    /// </summary>
    private string? FormatCurrency(string? raw)
    {
        if (string.IsNullOrEmpty(raw) || !TryParseCurrency(raw, out var amount))
        {
            return raw;
        }

        return amount.ToString(CurrencyFormatString(amount), CurrencyDisplayCulture);
    }

    /// <summary>
    /// The <c>C{decimals}</c> format of one amount: <see cref="CurrencyDecimals"/> wins, otherwise the
    /// culture's currency digits, raised to the amount's own scale so an unrounded raw value keeps its
    /// extra digits in the display.
    /// </summary>
    private string CurrencyFormatString(decimal amount)
    {
        var decimals = CurrencyDecimals is { } configured
            ? Math.Clamp(configured, 0, 10)
            : Math.Clamp(
                Math.Max(ValueScale(amount), EffectiveCurrencyCulture.NumberFormat.CurrencyDecimalDigits),
                0,
                10);

        return string.Concat("C", decimals.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>The number of fraction digits a decimal actually carries.</summary>
    private static int ValueScale(decimal value) =>
        Math.Clamp((decimal.GetBits(value)[3] >> 16) & 0x7F, 0, 28);

    /// <summary>
    /// Parses a draft or a consumer's formatted value. The currency symbol(s) and the ISO code are
    /// removed first, then the shared tolerant parser accepts <c>.</c>/<c>,</c>, group separators and
    /// both conventions — so <c>$1,234.50</c>, <c>1 234,50 €</c>, <c>1.234,50</c> and <c>1234.5</c>
    /// commit the same number, and the input agrees with <c>NumberField</c> on a paste.
    /// </summary>
    private bool TryParseCurrency(string text, out decimal amount)
    {
        amount = 0m;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var stripped = StripCurrency(text).Trim();

        // The culture's currency format wraps a negative amount in parentheses (en-US renders
        // -1234.5 as "($1,234.50)"); the shared parser takes the sign as a prefix instead.
        if (stripped.Length > 1 && stripped[0] == '(' && stripped[^1] == ')')
        {
            stripped = "-" + stripped[1..^1];
        }

        return NumberField.TryParse(stripped, EffectiveCurrencyCulture, out amount);
    }

    /// <summary>Removes the currency symbol(s) and the ISO code a formatted value can carry.</summary>
    private string StripCurrency(string text)
    {
        var stripped = RemoveMarker(text, CurrencyDisplayCulture.NumberFormat.CurrencySymbol);
        stripped = RemoveMarker(stripped, EffectiveCurrencyCulture.NumberFormat.CurrencySymbol);
        return RemoveMarker(stripped, Currency?.Trim());

        static string RemoveMarker(string value, string? marker) =>
            string.IsNullOrEmpty(marker)
                ? value
                : value.Replace(marker, string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The raw number the focused field shows: the invariant decimal text <c>Value</c> holds,
    /// so a formatted model value (<c>$1,234.50</c>) becomes editable (<c>1234.50</c>) on focus.
    /// </summary>
    private string EditableText(string? raw)
    {
        if (string.IsNullOrEmpty(raw) || !TryParseCurrency(raw, out var amount))
        {
            return raw ?? string.Empty;
        }

        return amount.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Clones the culture so the requested ISO code is rendered with the symbol that currency
    /// actually uses (<c>$</c> for <c>USD</c>, <c>€</c> for <c>EUR</c>, <c>¥</c> for <c>JPY</c>) at the
    /// position the culture puts its own currency. An unknown code renders as the code itself.
    /// </summary>
    private static CultureInfo BuildCurrencyCulture(CultureInfo culture, string currency)
    {
        var code = currency.Trim().ToUpperInvariant();
        if (string.Equals(CurrencyOf(culture), code, StringComparison.OrdinalIgnoreCase))
        {
            return culture;
        }

        var clone = (CultureInfo)culture.Clone();
        clone.NumberFormat.CurrencySymbol =
            CurrencySymbols.Value.TryGetValue(code, out var symbol) && !string.IsNullOrEmpty(symbol)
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

    private Task CommitPasteAsync(string masked, string? unmasked)
    {
        if (Disabled || ReadOnly)
        {
            return Task.CompletedTask;
        }

        return CommitAsync(masked, unmasked);
    }

    /// <summary>Clears the field through the change callbacks and returns focus to the input.</summary>
    private async Task ClearAsync()
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        Value = null;
        _currencyDraft = null;
        _currencyEditing = false;
        if (MaskFormatter.HasMask(EffectiveMask))
        {
            UnmaskedValue = null;
        }

        await ValueChanged.InvokeAsync(Value);
        if (UnmaskedValueChanged.HasDelegate)
        {
            await UnmaskedValueChanged.InvokeAsync(null);
        }

        NotifyFieldChanged();

        if (_input.Context is not null)
        {
            await _input.FocusAsync();
        }
    }

    private async Task CommitAsync(string masked, string? unmasked = null)
    {
        unmasked ??= MaskFormatter.Unmask(EffectiveMask, masked);

        if (string.Equals(masked, Value, StringComparison.Ordinal) &&
            string.Equals(unmasked, UnmaskedValue, StringComparison.Ordinal))
        {
            // A rejected character or a paste that changed nothing must not raise a second change.
            return;
        }

        Value = masked;
        UnmaskedValue = unmasked;

        await ValueChanged.InvokeAsync(masked);
        await UnmaskedValueChanged.InvokeAsync(unmasked);

        // Notify after the bound model has been updated (like Blazor's InputBase), otherwise the
        // DataAnnotations validator would run against the previous value and show a stale message.
        NotifyFieldChanged();

        // A paste is committed from a JSInvokable callback, outside a component event, so the
        // renderer needs the explicit refresh; a normal input event already re-renders.
        StateHasChanged();
    }

    private void NotifyFieldChanged()
    {
        if (CurrentEditContext is not null && ValueExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(ValueExpression));
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_bridge is not null)
        {
            await _bridge.DisposeAsync();
            _bridge = null;
        }
    }
}
