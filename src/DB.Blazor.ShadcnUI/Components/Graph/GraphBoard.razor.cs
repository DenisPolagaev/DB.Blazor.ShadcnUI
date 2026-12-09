using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphBoard : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private IReadOnlyList<GraphBoardColumn> _columns = [];

    /// <summary>The board columns; at most four are shown.</summary>
    [Parameter] public IReadOnlyList<GraphBoardColumn> Columns { get; set; } = [];

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    protected override void OnParametersSet() =>
        _columns = Columns.Take(4).ToArray();

    private string ItemClass(GraphBoardState state) => state switch
    {
        GraphBoardState.Now => GraphClasses.Tone(GraphTone.Primary, Palette),
        GraphBoardState.Next => GraphClasses.Tone(GraphTone.Secondary, Palette),
        _ => "text-foreground",
    };
}
