using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphBullet : GraphGlyphComponentBase
{
    private (string Empty, string Mid, string Fill) _marks = ("-", "=", "=");

    /// <summary>The bullet rows.</summary>
    [Parameter] public IReadOnlyList<GraphBulletItem> Items { get; set; } = [];

    /// <summary>The number of cells in a track.</summary>
    [Parameter] public int Ticks { get; set; } = 20;

    protected override void OnParametersSet() =>
        _marks = GraphGlyphs.TrackMarks(
            Glyphs is null ? CustomGlyphs : GraphGlyphs.Resolve(Glyphs.Value, CustomGlyphs),
            ("-", "=", "="));

    private static string Format(GraphBulletItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.Display))
        {
            return item.Display;
        }

        var value = GraphData.Number(item.Value, 1);
        return item.Target is double target ? $"{value} / {GraphData.Number(target, 1)}" : value;
    }
}
