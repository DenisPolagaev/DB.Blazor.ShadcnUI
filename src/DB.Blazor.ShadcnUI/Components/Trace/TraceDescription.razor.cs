using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TraceDescription : ShadcnPart
{
    private string? Classes => MergeClass(
        "cn-trace-description shrink-0 text-muted-foreground/70 tabular-nums");
}
