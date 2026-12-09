using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AlertDialogTitle : ShadcnPart
{
    [CascadingParameter] private AlertDialog? Root { get; set; }

    private string? Classes => MergeClass("cn-alert-dialog-title cn-font-heading");
}
