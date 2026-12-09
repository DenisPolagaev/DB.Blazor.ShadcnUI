using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DialogHeader : ShadcnPart
{
    private string? Classes => MergeClass("cn-dialog-header flex flex-col");
}
