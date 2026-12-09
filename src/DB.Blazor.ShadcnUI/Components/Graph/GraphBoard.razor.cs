using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphBoard : GraphComponentBase
{
    private IReadOnlyList<GraphBoardColumn> _columns = [];

    /// <summary>The board columns; at most four are shown.</summary>
    [Parameter] public IReadOnlyList<GraphBoardColumn> Columns { get; set; } = [];

    protected override void OnParametersSet() =>
        _columns = Columns.Take(4).ToArray();

    private string ItemClass(GraphBoardState state) => state switch
    {
        GraphBoardState.Now => GraphClasses.Tone(GraphTone.Primary, Palette),
        GraphBoardState.Next => GraphClasses.Tone(GraphTone.Secondary, Palette),
        _ => "text-foreground",
    };
}
