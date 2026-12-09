using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Kbd : ShadcnPart
{
    private string? Classes => MergeClass("cn-kbd pointer-events-none inline-flex items-center justify-center select-none");
}
