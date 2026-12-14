using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The control inside <c>InputGroup</c>. It renders its own <c>&lt;input&gt;</c> (the group needs
/// the addon/control sibling relationship), so it carries the same optional mask and currency
/// surface as <see cref="Input"/> and shares <see cref="MaskFormatter"/>, <see cref="InputMaskBridge"/>
/// and <see cref="CurrencyFormatter"/>.
/// </summary>
public partial class InputGroupInput : ShadcnTextInputBase<string>, IAsyncDisposable
{
    private ElementReference _input;
    private InputMaskBridge? _bridge;
    private string? _currencyDraft;
    private bool _currencyEditing;

    /// <summary>JS runtime used by the optional mask module.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The ambient form context, used only to report edits to <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>Native input type, <c>text</c> by default.</summary>
    [Parameter]
    public string Type { get; set; } = "text";

    /// <summary>Focus handler (used by compositions such as Combobox).</summary>
    [Parameter]
    public EventCallback<FocusEventArgs> OnFocus { get; set; }

    /// <summary>Click handler (used by compositions such as Combobox).</summary>
    [Parameter]
    public EventCallback<MouseEventArgs> OnClick { get; set; }

    /// <summary>Keydown handler (used by compositions such as Combobox).</summary>
    [Parameter]
    public EventCallback<KeyboardEventArgs> OnKeyDown { get; set; }

    /// <summary>
    /// Optional mask: <c>0</c> is a digit, <c>A</c> a letter, <c>*</c> a letter or digit, and any
    /// other character is a literal. <c>null</c>/empty keeps the plain group input unchanged.
    /// Text-entry types only, like <see cref="Input.Mask"/>.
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
    /// (<c>1234.5</c>, <c>1299.99</c>) through <c>ValueChanged</c>. The contract is the one
    /// <see cref="Input.Currency"/> documents: <c>Value</c> stays the raw invariant text and the
    /// model is never rewritten while rendering.
    /// </summary>
    /// <remarks>
    /// <see cref="Currency"/> wins over <see cref="Mask"/>: both own the rendered text and a mask
    /// literal would destroy the currency display, so a field with a currency ignores the mask (and
    /// stops feeding <see cref="UnmaskedValue"/>). A native type with its own value grammar
    /// (<c>number</c>, <c>date</c>, …) ignores the currency exactly like it ignores a mask. The
    /// requested code is rendered with its own symbol (<c>€</c> for <c>EUR</c>) placed by the
    /// display culture, and an unknown code renders as the code itself.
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
    /// <see cref="Currency"/> is set.
    /// </summary>
    [Parameter]
    public CultureInfo? CurrencyCulture { get; set; }

    /// <summary>True when <see cref="Currency"/> names a currency.</summary>
    private bool HasCurrency => CurrencyFormatter.HasCurrency(Currency);

    /// <summary>
    /// True when the currency display replaces the plain or masked value. The display is a literal
    /// string, so it needs the same text-entry types a mask needs: a <c>number</c> or <c>date</c>
    /// input rejects it in the browser.
    /// </summary>
    private bool CurrencyActive => HasCurrency && MaskFormatter.SupportsMask(Type);

    /// <summary>The culture that formats and parses the amount; <see cref="CurrencyCulture"/> wins.</summary>
    private CultureInfo EffectiveCurrencyCulture => CurrencyCulture ?? ShadcnLocalizer.CurrentCulture;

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

    private string? EffectivePattern => MaskFormatter.Pattern(EffectiveMask);

    private string? EffectiveMaxLength => MaskFormatter.MaxLengthAttribute(EffectiveMask);

    private string? Classes => MergeClass("cn-input w-full min-w-0 outline-none file:inline-flex file:border-0 file:bg-transparent file:text-foreground placeholder:text-muted-foreground disabled:pointer-events-none disabled:cursor-not-allowed disabled:opacity-50 cn-input-group-input flex-1");

    /// <summary>
    /// The focus handler. Without a currency it is the consumer's own <see cref="OnFocus"/> callback,
    /// which Blazor elides when nobody bound one, so the plain group input dispatches no focus event
    /// to .NET and its markup is unchanged.
    /// </summary>
    private EventCallback<FocusEventArgs> FocusHandler => CurrencyActive
        ? EventCallback.Factory.Create<FocusEventArgs>(this, HandleFocusAsync)
        : OnFocus;

    /// <summary>The blur handler; bound only for a currency field (see <see cref="FocusHandler"/>).</summary>
    private EventCallback<FocusEventArgs> BlurHandler => CurrencyActive
        ? EventCallback.Factory.Create<FocusEventArgs>(this, HandleBlurAsync)
        : default;

    /// <summary>
    /// The key-down handler: the consumer's callback (used by compositions) plus the currency
    /// commit on Enter. Without both it stays <see cref="OnKeyDown"/>, so a plain group input keeps
    /// its previous event set.
    /// </summary>
    private EventCallback<KeyboardEventArgs> KeyDownHandler => CurrencyActive
        ? EventCallback.Factory.Create<KeyboardEventArgs>(this, HandleKeyDownAsync)
        : OnKeyDown;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (MaskFormatter.HasMask(EffectiveMask))
        {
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
            Value = raw;
            await ValueChanged.InvokeAsync(Value);
            NotifyFieldChanged();
            return;
        }

        if (Disabled || ReadOnly)
        {
            return;
        }

        await CommitAsync(MaskFormatter.Apply(EffectiveMask, raw));
    }

    /// <summary>
    /// Switches the field to editing: the raw number replaces the currency display so the user can
    /// type into it. The draft is neither parsed nor re-formatted until the field loses focus or
    /// Enter is pressed, which is what keeps the caret in place. The consumer's
    /// <see cref="OnFocus"/> still runs, so a composition keeps its behaviour.
    /// </summary>
    private async Task HandleFocusAsync(FocusEventArgs args)
    {
        if (!Disabled && !ReadOnly)
        {
            _currencyEditing = true;
            _currencyDraft = EditableText(Value);
        }

        if (OnFocus.HasDelegate)
        {
            await OnFocus.InvokeAsync(args);
        }
    }

    /// <summary>
    /// Leaves editing: the draft is committed as the raw value (when it is a number) and the field
    /// re-renders with the currency display. A draft that is not a number is dropped, so the previous
    /// amount comes back instead of a string the user cannot see.
    /// </summary>
    private async Task HandleBlurAsync(FocusEventArgs args)
    {
        var draft = _currencyDraft;
        _currencyEditing = false;
        _currencyDraft = null;

        if (Disabled || ReadOnly)
        {
            return;
        }

        await CommitCurrencyDraftAsync(draft);
    }

    /// <summary>
    /// Runs the consumer's key-down callback, then commits the draft on Enter and restores the
    /// currency display without waiting for blur.
    /// </summary>
    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (OnKeyDown.HasDelegate)
        {
            await OnKeyDown.InvokeAsync(args);
        }

        if (!string.Equals(args.Key, "Enter", StringComparison.Ordinal) ||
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
    /// symbol. An empty draft becomes <c>null</c> (an empty field); a draft that is not a number
    /// returns <c>false</c> so the caller leaves the model alone.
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

        raw = CurrencyFormatter.Raw(amount);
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

        return CurrencyFormatter.Format(amount, Currency, CurrencyDecimals, EffectiveCurrencyCulture);
    }

    /// <summary>
    /// Parses a draft or a consumer's formatted value through the shared formatter, so the group
    /// input, <c>Input</c> and <c>NumberField</c> agree on a paste.
    /// </summary>
    private bool TryParseCurrency(string text, out decimal amount) =>
        CurrencyFormatter.TryParse(text, Currency, EffectiveCurrencyCulture, out amount);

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

        return CurrencyFormatter.Raw(amount);
    }

    private Task CommitPasteAsync(string masked, string? unmasked)
    {
        if (Disabled || ReadOnly)
        {
            return Task.CompletedTask;
        }

        return CommitAsync(masked, unmasked);
    }

    private async Task CommitAsync(string masked, string? unmasked = null)
    {
        unmasked ??= MaskFormatter.Unmask(EffectiveMask, masked);

        if (string.Equals(masked, Value, StringComparison.Ordinal) &&
            string.Equals(unmasked, UnmaskedValue, StringComparison.Ordinal))
        {
            return;
        }

        Value = masked;
        UnmaskedValue = unmasked;

        await ValueChanged.InvokeAsync(masked);
        await UnmaskedValueChanged.InvokeAsync(unmasked);

        NotifyFieldChanged();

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

    /// <summary>Focuses the underlying input element.</summary>
    public ValueTask FocusAsync() => _input.FocusAsync();
}
