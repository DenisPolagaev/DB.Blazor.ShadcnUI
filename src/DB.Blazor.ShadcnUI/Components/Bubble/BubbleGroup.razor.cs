using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BubbleGroup : ShadcnPart
{
    private string? Classes => MergeClass("cn-bubble-group flex min-w-0 flex-col");
}
