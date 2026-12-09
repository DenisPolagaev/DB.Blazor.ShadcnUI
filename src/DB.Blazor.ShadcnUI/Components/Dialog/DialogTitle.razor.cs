using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DialogTitle : ShadcnPart
{
    [CascadingParameter] private Dialog? Root { get; set; }

    private string? Classes => MergeClass("cn-dialog-title cn-font-heading");
}
