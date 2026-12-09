using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MarkerContent : ShadcnPart
{
    private string? Classes => MergeClass("cn-marker-content min-w-0 wrap-break-word");
}
