using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NativeSelect : ShadcnValueBase<string>
{
    private readonly EditContextValidationWatcher _validationWatcher;
    private string? _lastValue;

    /// <summary>Creates the select and its validation-state watcher.</summary>
    public NativeSelect()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

    /// <summary>Raised when the selected value changes, so the options re-render their `selected` flag.</summary>
    internal event Action? Changed;

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter] private EditContext? CurrentEditContext { get; set; }

    /// <summary>Native select size.</summary>
    [Parameter] public NativeSelectSize Size { get; set; } = NativeSelectSize.Default;

    /// <summary>Allows the native select to submit multiple selected options.</summary>
    [Parameter] public bool Multiple { get; set; }

    /// <summary><see cref="NativeSelectOption"/> and <see cref="NativeSelectOptGroup"/> children.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>True when the bound field currently has validation messages.</summary>
    internal bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, ValueExpression);

    /// <summary>True when the control is invalid, whether from the <c>EditForm</c> or the enclosing <c>Field</c>.</summary>
    private bool Invalid => IsInvalid || FieldInvalid;

    /// <summary>True when the given option value is selected.</summary>
    internal bool IsSelected(string? value) => string.Equals(Value, value, StringComparison.Ordinal);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);
        if (string.Equals(_lastValue, Value, StringComparison.Ordinal))
        {
            return;
        }

        _lastValue = Value;
        Changed?.Invoke();
    }

    private async Task HandleChangeAsync(ChangeEventArgs args)
    {
        Value = args.Value?.ToString();
        _lastValue = Value;
        Changed?.Invoke();

        await ValueChanged.InvokeAsync(Value);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        await InvokeAsync(StateHasChanged);
    }

    private string? Classes => MergeClass("cn-native-select-wrapper group/native-select relative w-fit has-[select:disabled]:opacity-50");

    private string? SelectClasses => ShadcnSplat.MergeClass(
        AdditionalAttributes,
        "cn-native-select outline-none disabled:pointer-events-none disabled:cursor-not-allowed");

    private string? Styles => ShadcnSplat.MergeStyle(AdditionalAttributes, Style);

    private IReadOnlyDictionary<string, object>? Attributes => ShadcnSplat.Resolve(
        AdditionalAttributes,
        ("id", EffectiveId),
        ("required", Required),
        ("multiple", Multiple),
        ("aria-label", AriaLabel),
        ("class", SelectClasses),
        ("style", Styles));

    /// <inheritdoc />
    public void Dispose()
    {
        _validationWatcher.Dispose();
        GC.SuppressFinalize(this);
    }
}
