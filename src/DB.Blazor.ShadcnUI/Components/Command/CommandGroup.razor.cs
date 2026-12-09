using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CommandGroup : ShadcnPart
{
    /// <summary>The group heading (cmdk's <c>heading</c>).</summary>
    [Parameter] public string? Heading { get; set; }

    private string HeadingId => $"{ElementId}-heading";

    private string? Classes => MergeClass("cn-command-group");
}
