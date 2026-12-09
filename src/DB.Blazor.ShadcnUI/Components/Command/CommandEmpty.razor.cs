using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CommandEmpty : ShadcnPart
{
    private string? Classes => MergeClass("cn-command-empty");

    // Shown by dp-shadcn.js only while no item matches the filter.
    private string? Styles => StyleWith("display: none");
}
