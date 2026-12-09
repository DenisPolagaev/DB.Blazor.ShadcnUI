using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SelectGroup : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The id shared by the group's <c>aria-labelledby</c> and its <see cref="SelectLabel"/>.</summary>
    internal string LabelId => $"{ElementId}-label";

    private string? Classes => MergeClass("cn-select-group");
}
