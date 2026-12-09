using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphFlow : GraphComponentBase
{
    /// <summary>The paths, top to bottom.</summary>
    [Parameter] public IReadOnlyList<GraphFlowRow> Rows { get; set; } = [];

    private string ToneClass(GraphFlowTone tone) => tone switch
    {
        GraphFlowTone.Accent => GraphClasses.Tone(GraphTone.Primary, Palette),
        GraphFlowTone.Muted => GraphClasses.Tone(GraphTone.Secondary, Palette),
        _ => "text-foreground",
    };
}
