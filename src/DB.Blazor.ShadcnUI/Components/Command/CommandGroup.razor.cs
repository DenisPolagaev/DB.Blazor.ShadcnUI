using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CommandGroup : ShadcnComponent
{
    /// <summary>The group heading (cmdk's <c>heading</c>).</summary>
    [Parameter] public string? Heading { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string HeadingId => $"{ElementId}-heading";

    private string? Classes => MergeClass("cn-command-group");
}
