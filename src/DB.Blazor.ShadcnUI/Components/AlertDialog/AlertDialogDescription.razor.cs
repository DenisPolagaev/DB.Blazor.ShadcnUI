using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AlertDialogDescription : ShadcnPart
{
    [CascadingParameter] private AlertDialog? Root { get; set; }

    private string? Classes => MergeClass("cn-alert-dialog-description");
}
