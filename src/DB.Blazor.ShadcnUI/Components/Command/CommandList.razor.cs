using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CommandList : ShadcnPart
{
    [CascadingParameter] private Command? Root { get; set; }

    private string? Classes => MergeClass("cn-command-list overflow-x-hidden overflow-y-auto");
}
