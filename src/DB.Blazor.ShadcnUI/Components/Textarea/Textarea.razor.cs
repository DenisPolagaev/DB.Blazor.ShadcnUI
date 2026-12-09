using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Textarea : ShadcnComponent
{
    [CascadingParameter] private EditContext? CurrentEditContext { get; set; }

    /// <summary>Two-way bound value (<c>@bind-Value</c>).</summary>
    [Parameter] public string? Value { get; set; }

    /// <summary>Value change callback.</summary>
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Expression for validation messages inside an <c>EditForm</c>.</summary>
    [Parameter] public System.Linq.Expressions.Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>Placeholder text.</summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>Native <c>name</c>.</summary>
    [Parameter] public string? Name { get; set; }

    /// <summary>Disables the textarea.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Makes the textarea read-only.</summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>Visible number of text rows, forwarded to the native <c>rows</c> attribute.</summary>
    [Parameter] public int? Rows { get; set; }

    /// <summary>Maximum number of characters accepted by the native textarea.</summary>
    [Parameter] public int? MaxLength { get; set; }

    /// <summary>Minimum number of characters required by native form validation.</summary>
    [Parameter] public int? MinLength { get; set; }

    /// <summary>Marks the native textarea as required for form validation.</summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>Accessible name forwarded to the native textarea as <c>aria-label</c>.</summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>Native <c>autocomplete</c> hint, for example <c>off</c>.</summary>
    [Parameter] public string? AutoComplete { get; set; }

    /// <summary>Native <c>inputmode</c>, for example <c>text</c> or <c>numeric</c>.</summary>
    [Parameter] public string? InputMode { get; set; }

    /// <summary>Native <c>wrap</c> mode: <c>soft</c>, <c>hard</c> or <c>off</c>.</summary>
    [Parameter] public string? Wrap { get; set; }

    /// <summary>
    /// Typed DOM <c>id</c> of the native textarea, for <c>Label.For</c> and ARIA wiring. A
    /// splatted <c>id</c> keeps working when this is left <c>null</c>.
    /// </summary>
    [Parameter] public string? Id { get; set; }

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
        ("id", Id),
        ("rows", Rows),
        ("maxlength", MaxLength),
        ("minlength", MinLength),
        ("required", Required),
        ("aria-label", AriaLabel),
        ("autocomplete", AutoComplete),
        ("inputmode", InputMode),
        ("wrap", Wrap),
        ("class", Classes),
        ("style", Styles));
}
