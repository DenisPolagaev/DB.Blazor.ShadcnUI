using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class FieldLabel : ShadcnPart
{
    /// <summary>
    /// Id of the labelled control (<c>for</c>). When omitted the enclosing <c>Field</c> supplies
    /// its control id, so the label points at the control without hand-wiring.
    /// </summary>
    [Parameter] public string? For { get; set; }

    /// <summary>The enclosing field, or <c>null</c> when the label is used standalone.</summary>
    [CascadingParameter] private FieldContext? Field { get; set; }

    private string? Classes => Cn.Merge(
        "cn-field-label group/field-label peer/field-label flex w-fit",
        "has-[>[data-slot=field]]:w-full has-[>[data-slot=field]]:flex-col",
        Class);
}
