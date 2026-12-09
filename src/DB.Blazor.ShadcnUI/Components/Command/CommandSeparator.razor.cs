using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CommandSeparator : ShadcnComponent
{
    private string? Classes => MergeClass("cn-command-separator");
}
