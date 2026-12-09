using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TraceIcon : ShadcnPart
{
    private string? Classes => MergeClass(
        "cn-trace-icon flex shrink-0 items-center justify-center [&_svg]:pointer-events-none");
}
