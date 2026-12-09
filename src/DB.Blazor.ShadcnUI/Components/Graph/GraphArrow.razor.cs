using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphArrow : GraphComponentBase
{
    /// <summary>Paint the arrow with the graph accent instead of the frame color.</summary>
    [Parameter] public bool Accent { get; set; }

    /// <summary>Stretch the line to fill the available width.</summary>
    [Parameter] public bool Stretch { get; set; }

    private string? Classes => MergeClass(Cx(
        "flex min-w-6 items-center gap-1",
        Stretch ? "min-w-10 flex-1" : null,
        Accent ? "text-graph-accent" : "text-graph-frame"));
}
