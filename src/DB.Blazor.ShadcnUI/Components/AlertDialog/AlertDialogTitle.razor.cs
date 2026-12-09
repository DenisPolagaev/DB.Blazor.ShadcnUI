using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AlertDialogTitle : ShadcnComponent
{
    [CascadingParameter] private AlertDialog? Root { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-alert-dialog-title cn-font-heading");
}
