using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphFlow : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>The paths, top to bottom.</summary>
    [Parameter] public IReadOnlyList<GraphFlowRow> Rows { get; set; } = [];

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    private string ToneClass(GraphFlowTone tone) => tone switch
    {
        GraphFlowTone.Accent => GraphClasses.Tone(GraphTone.Primary, Palette),
        GraphFlowTone.Muted => GraphClasses.Tone(GraphTone.Secondary, Palette),
        _ => "text-foreground",
    };
}
