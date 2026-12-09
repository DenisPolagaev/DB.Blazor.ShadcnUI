using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class FieldLabel : ShadcnComponent
{
    /// <summary>Id of the labelled control (<c>for</c>).</summary>
    [Parameter] public string? For { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => Cn.Merge(
        "cn-field-label group/field-label peer/field-label flex w-fit",
        "has-[>[data-slot=field]]:w-full has-[>[data-slot=field]]:flex-col",
        Class);
}
