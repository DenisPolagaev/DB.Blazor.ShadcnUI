using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphRank : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private double _peak = 1d;
    private (string Empty, string Mid, string Fill) _marks = ("-", "=", "=");

    /// <summary>The ranked rows.</summary>
    [Parameter] public IReadOnlyList<GraphRankItem> Items { get; set; } = [];

    /// <summary>The value that fills a whole track; defaults to the largest value.</summary>
    [Parameter] public double? Max { get; set; }

    /// <summary>The number of cells in a track.</summary>
    [Parameter] public int Ticks { get; set; } = 20;

    [Parameter] public GraphGlyphSet? Glyphs { get; set; }

    [Parameter] public IReadOnlyList<string>? CustomGlyphs { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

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
