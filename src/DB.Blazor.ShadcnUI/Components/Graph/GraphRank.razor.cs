using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphRank : GraphGlyphComponentBase
{
    private double _peak = 1d;
    private (string Empty, string Mid, string Fill) _marks = ("-", "=", "=");

    /// <summary>The ranked rows.</summary>
    [Parameter] public IReadOnlyList<GraphRankItem> Items { get; set; } = [];

    /// <summary>The value that fills a whole track; defaults to the largest value.</summary>
    [Parameter] public double? Max { get; set; }

    /// <summary>The number of cells in a track.</summary>
    [Parameter] public int Ticks { get; set; } = 20;

    protected override void OnParametersSet()
    {
        _marks = GraphGlyphs.TrackMarks(
            Glyphs is null ? CustomGlyphs : GraphGlyphs.Resolve(Glyphs.Value, CustomGlyphs),
            ("-", "=", "="));
        _peak = Max ?? Math.Max(Items.Select(item => item.Value).DefaultIfEmpty(1d).Max(), 1d);
    }

    private static string Format(GraphRankItem item) =>
        item.Display ?? GraphData.Number(item.Value, 1);
}
