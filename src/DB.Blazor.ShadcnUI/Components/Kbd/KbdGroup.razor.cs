using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class KbdGroup : ShadcnPart
{
    private string? Classes => MergeClass("cn-kbd-group inline-flex items-center");
}
