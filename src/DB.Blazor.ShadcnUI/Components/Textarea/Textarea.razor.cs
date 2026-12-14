using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Textarea : ShadcnTextInputBase<string>
{
    [CascadingParameter] private EditContext? CurrentEditContext { get; set; }

    /// <summary>Visible number of text rows, forwarded to the native <c>rows</c> attribute.</summary>
    [Parameter] public int? Rows { get; set; }

    /// <summary>Maximum number of characters accepted by the native textarea.</summary>
    [Parameter] public int? MaxLength { get; set; }

    /// <summary>Minimum number of characters required by native form validation.</summary>
    [Parameter] public int? MinLength { get; set; }

    /// <summary>Native <c>wrap</c> mode: <c>soft</c>, <c>hard</c> or <c>off</c>.</summary>
    [Parameter] public string? Wrap { get; set; }

    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        Value = args.Value?.ToString();
        await ValueChanged.InvokeAsync(Value);
        NotifyFieldChanged();
    }

    private void NotifyFieldChanged()
    {
        if (CurrentEditContext is not null && ValueExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(ValueExpression));
        }
    }

    private string? Classes => ShadcnSplat.MergeClass(
        AdditionalAttributes,
        MergeClass("cn-textarea flex field-sizing-content min-h-16 w-full outline-none placeholder:text-muted-foreground disabled:cursor-not-allowed disabled:opacity-50"));

    private string? Styles => ShadcnSplat.MergeStyle(AdditionalAttributes, Style);

    private IReadOnlyDictionary<string, object>? Attributes => ShadcnSplat.Resolve(
        AdditionalAttributes,
        ("id", EffectiveId),
        ("rows", Rows),
        ("maxlength", MaxLength),
        ("minlength", MinLength),
        ("required", Required),
        ("aria-label", AriaLabel),
        ("aria-describedby", FieldDescribedBy),
        ("aria-invalid", FieldInvalidText),
        ("data-invalid", FieldInvalidText),
        ("autocomplete", AutoComplete),
        ("inputmode", InputMode),
        ("wrap", Wrap),
        ("class", Classes),
        ("style", Styles));
}
