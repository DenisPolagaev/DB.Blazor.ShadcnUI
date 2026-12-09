using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphCells : GraphGlyphComponentBase
{
    private (string Empty, string Mid, string Fill) _marks = ("·", "░", "█");

    /// <summary>The labelled grids; a cell is filled when it is <c>1</c>.</summary>
    [Parameter] public IReadOnlyList<GraphCellGrid> Items { get; set; } = [];

    protected override void OnParametersSet() =>
        _marks = GraphGlyphs.TrackMarks(
            Glyphs is null ? CustomGlyphs : GraphGlyphs.Resolve(Glyphs.Value, CustomGlyphs),
            ("·", "░", "█"));
}
