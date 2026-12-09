using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Checkbox : ShadcnComponent
{
    [CascadingParameter] private EditContext? CurrentEditContext { get; set; }

    /// <summary>Checked state (<c>@bind-Checked</c>).</summary>
    [Parameter] public bool Checked { get; set; }

    /// <summary>Checked change callback.</summary>
    [Parameter] public EventCallback<bool> CheckedChanged { get; set; }

    /// <summary>Expression for validation messages inside an <c>EditForm</c>.</summary>
    [Parameter] public System.Linq.Expressions.Expression<Func<bool>>? CheckedExpression { get; set; }

    /// <summary>
    /// The mixed state (Radix <c>checked="indeterminate"</c>): renders the indicator and
    /// <c>aria-checked="mixed"</c>. Clicking clears it and checks the box, like Radix.
    /// </summary>
    [Parameter] public bool Indeterminate { get; set; }

    /// <summary>Raised when a click clears <see cref="Indeterminate"/>.</summary>
    [Parameter] public EventCallback<bool> IndeterminateChanged { get; set; }

    /// <summary>Disables the checkbox.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Native form field name; when set, a hidden checked input posts the state.</summary>
    [Parameter] public string? Name { get; set; }

    /// <summary>Value posted by the hidden input while checked; <c>on</c> by default.</summary>
    [Parameter] public string? Value { get; set; }

    /// <summary>Exposes the checkbox as required through <c>aria-required="true"</c>.</summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>Accessible name forwarded to the checkbox button as <c>aria-label</c>.</summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>
    /// Typed DOM <c>id</c> of the checkbox button, for <c>Label.For</c> and ARIA wiring. A splatted
    /// <c>id</c> keeps working when this is left <c>null</c>.
    /// </summary>
    [Parameter] public string? Id { get; set; }

    private async Task ToggleAsync()
    {
        if (Disabled)
        {
            return;
        }

        if (Indeterminate)
        {
            Indeterminate = false;
            await IndeterminateChanged.InvokeAsync(false);
        }

        Checked = !Checked;
        await CheckedChanged.InvokeAsync(Checked);
        NotifyFieldChanged();
    }

    private void NotifyFieldChanged()
    {
        if (CurrentEditContext is not null && CheckedExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(CheckedExpression));
        }
    }

    private string? Classes => ShadcnSplat.MergeClass(
        AdditionalAttributes,
        MergeClass("cn-checkbox peer relative shrink-0 outline-none after:absolute after:-inset-x-3 after:-inset-y-2 disabled:cursor-not-allowed disabled:opacity-50"));

    private string? Styles => ShadcnSplat.MergeStyle(AdditionalAttributes, Style);

    private IReadOnlyDictionary<string, object>? Attributes => ShadcnSplat.Resolve(
        AdditionalAttributes,
        ("id", Id),
        ("aria-label", AriaLabel),
        ("aria-required", Required ? "true" : null),
        ("class", Classes),
        ("style", Styles));
}
