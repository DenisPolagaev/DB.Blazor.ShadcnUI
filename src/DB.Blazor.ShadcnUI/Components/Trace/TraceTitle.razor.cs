using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TraceTitle : ShadcnPart
{
    private string? Classes => MergeClass("cn-trace-title min-w-0 truncate motion-reduce:shimmer-none");
}
