using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphBullet : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private (string Empty, string Mid, string Fill) _marks = ("-", "=", "=");

    /// <summary>The bullet rows.</summary>
    [Parameter] public IReadOnlyList<GraphBulletItem> Items { get; set; } = [];

    /// <summary>The number of cells in a track.</summary>
    [Parameter] public int Ticks { get; set; } = 20;

    [Parameter] public GraphGlyphSet? Glyphs { get; set; }

    [Parameter] public IReadOnlyList<string>? CustomGlyphs { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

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
