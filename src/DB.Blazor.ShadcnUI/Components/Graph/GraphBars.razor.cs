using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphBars : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private IReadOnlyList<string> _ramp = GraphGlyphs.Shade;
    private string _fill = "█";

    /// <summary>The left series.</summary>
    [Parameter] public GraphSeries? From { get; set; }

    /// <summary>The right series.</summary>
    [Parameter] public GraphSeries? To { get; set; }

    /// <summary>Text under the arrow, such as a processor or a version.</summary>
    [Parameter] public string? Processor { get; set; }

    [Parameter] public GraphGlyphSet? Glyphs { get; set; }

    [Parameter] public IReadOnlyList<string>? CustomGlyphs { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    protected override void OnParametersSet()
    {
        _ramp = GraphGlyphs.Resolve(Glyphs ?? GraphGlyphSet.Shade, CustomGlyphs);
        _fill = GraphGlyphs.TrackMarks(_ramp, ("-", "░", "█")).Fill;
    }

    private static int Height(GraphSeries? series) => series?.Large == true ? 8 : 5;
}
