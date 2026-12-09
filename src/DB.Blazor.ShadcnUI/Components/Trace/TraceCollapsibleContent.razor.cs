using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TraceCollapsibleContent : ShadcnPart
{
    // The tsx puts the consumer's className on the inner element (the outer one carries only the
    // animation class list), so <see cref="ShadcnComponent.Class"/> is merged into the inner div.
    private string? InnerClasses => MergeClass(
        "cn-trace-collapsible-content-inner min-w-0 wrap-break-word text-muted-foreground");
}
