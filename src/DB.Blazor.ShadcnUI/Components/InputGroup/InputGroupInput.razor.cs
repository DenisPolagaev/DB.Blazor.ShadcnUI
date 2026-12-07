using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The control inside <c>InputGroup</c>. It renders its own <c>&lt;input&gt;</c> (the group needs
/// the addon/control sibling relationship), so it carries the same optional mask surface as
/// <see cref="Input"/> and shares <see cref="MaskFormatter"/> and <see cref="InputMaskBridge"/>.
/// </summary>
public partial class InputGroupInput : ShadcnComponent, IAsyncDisposable
{
    private ElementReference _input;
    private InputMaskBridge? _bridge;

    /// <summary>JS runtime used by the optional mask module.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The ambient form context, used only to report edits to <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>Native input type, <c>text</c> by default.</summary>
    [Parameter]
    public string Type { get; set; } = "text";

    /// <summary>Two-way bound value (<c>@bind-Value</c>). With a mask this is the formatted value.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Value change callback.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Expression for validation messages when the input is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public System.Linq.Expressions.Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>Placeholder text.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Native <c>name</c>.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Disables the input.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Makes the input read-only.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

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

    /// <summary>The token characters of <see cref="Value"/>, without literals or rejected characters.</summary>
    [Parameter]
    public string? UnmaskedValue { get; set; }

    /// <summary>Fires once per accepted mask edit with the new token characters.</summary>
    [Parameter]
    public EventCallback<string?> UnmaskedValueChanged { get; set; }

    /// <summary>Overrides the <c>inputmode</c> the mask would derive (numeric for a numeric mask).</summary>
    [Parameter]
    public string? InputMode { get; set; }

    /// <summary>
    /// The mask that actually applies. Native types with their own value grammar (<c>number</c>,
    /// <c>date</c>, <c>time</c>, …) reject literal characters, so a mask on them is ignored.
    /// </summary>
    private string? EffectiveMask => MaskFormatter.SupportsMask(Type) ? Mask : null;

    private string? DisplayValue => MaskFormatter.HasMask(EffectiveMask) ? MaskFormatter.Apply(EffectiveMask, Value) : Value;

    private string? EffectivePlaceholder =>
        Placeholder ?? MaskFormatter.Placeholder(EffectiveMask, MaskPlaceholder);

    private string? EffectiveInputMode => MaskFormatter.InputMode(EffectiveMask, InputMode);

    private string? EffectivePattern => MaskFormatter.Pattern(EffectiveMask);

    private string? EffectiveMaxLength => MaskFormatter.MaxLengthAttribute(EffectiveMask);

    private string? Classes => MergeClass("cn-input w-full min-w-0 outline-none file:inline-flex file:border-0 file:bg-transparent file:text-foreground placeholder:text-muted-foreground disabled:pointer-events-none disabled:cursor-not-allowed disabled:opacity-50 cn-input-group-input flex-1");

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
