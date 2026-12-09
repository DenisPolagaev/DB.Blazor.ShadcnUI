using System.Globalization;
using System.Linq.Expressions;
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
/// The port stays a thin, fully controlled component: <see cref="Value"/> is the rendered value and
/// <see cref="ValueChanged"/> fires on <c>input</c>, exactly like the uncontrolled React input.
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
/// Unlike diceui's component, the port does not bundle named presets (phone, currency, …),
/// <c>Intl.NumberFormat</c> currency formatting or the validator callbacks. A consumer composes
/// those from a mask now, and validation still runs through <c>EditForm</c>: a mask change notifies
/// the field described by <see cref="ValueExpression"/>.
/// </para>
/// </remarks>
public partial class Input : ShadcnComponent, IAsyncDisposable
{
    private ElementReference _input;
    private InputMaskBridge? _bridge;

    /// <summary>JS runtime used by the optional mask module.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The ambient form context, used only to report mask edits to <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>Native input type, <c>text</c> by default — shadcn's <c>type</c> prop.</summary>
    [Parameter]
    public string Type { get; set; } = "text";

    /// <summary>The rendered <c>data-slot</c>, <c>input</c> by default (compositions override it).</summary>
    [Parameter]
    public string DataSlot { get; set; } = "input";

    /// <summary>Two-way bound value (<c>@bind-Value</c>). With a mask this is the formatted value.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Value change callback (fires on <c>input</c>, like the browser's live editing).</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Expression for validation messages when the input is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>Placeholder text.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Native <c>name</c> attribute, for form posts.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Disables the input.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Makes the input read-only.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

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

    /// <summary>The token characters of <see cref="Value"/>, without literals or rejected characters.</summary>
    [Parameter]
    public string? UnmaskedValue { get; set; }

    /// <summary>Fires once per accepted mask edit with the new token characters.</summary>
    [Parameter]
    public EventCallback<string?> UnmaskedValueChanged { get; set; }

    /// <summary>Overrides the <c>inputmode</c> the mask would derive (numeric for a numeric mask).</summary>
    [Parameter]
    public string? InputMode { get; set; }

    /// <summary>Marks the native input as required for form validation.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>Accessible name forwarded to the native input as <c>aria-label</c>.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Native <c>autocomplete</c> hint (for example <c>email</c>, <c>one-time-code</c> or <c>off</c>).</summary>
    [Parameter]
    public string? AutoComplete { get; set; }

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
    /// Typed DOM <c>id</c> of the native input, for <c>Label.For</c> and ARIA wiring. A splatted
    /// <c>id</c> keeps working when this is left <c>null</c>.
    /// </summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>
    /// The mask that actually applies. Native types with their own value grammar (<c>number</c>,
    /// <c>date</c>, <c>time</c>, …) reject literal characters, so a mask on them is ignored.
    /// </summary>
    private string? EffectiveMask => MaskFormatter.SupportsMask(Type) ? Mask : null;

    /// <summary>The value written to the DOM: formatted when a mask is present, otherwise untouched.</summary>
    private string? DisplayValue => MaskFormatter.HasMask(EffectiveMask) ? MaskFormatter.Apply(EffectiveMask, Value) : Value;

    /// <summary>A mask asks for its skeleton unless the consumer supplied a placeholder.</summary>
    private string? EffectivePlaceholder =>
        Placeholder ?? MaskFormatter.Placeholder(EffectiveMask, MaskPlaceholder);

    private string? EffectiveInputMode => MaskFormatter.InputMode(EffectiveMask, InputMode);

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
        MergeClass("cn-input w-full min-w-0 outline-none file:inline-flex file:border-0 file:bg-transparent file:text-foreground placeholder:text-muted-foreground disabled:pointer-events-none disabled:cursor-not-allowed disabled:opacity-50"));

    private string? Styles => ShadcnSplat.MergeStyle(AdditionalAttributes, Style);

    private IReadOnlyDictionary<string, object>? Attributes => ShadcnSplat.Resolve(
        AdditionalAttributes,
        ("id", Id),
        ("required", Required),
        ("aria-label", AriaLabel),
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
