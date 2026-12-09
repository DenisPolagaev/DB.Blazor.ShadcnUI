using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphBars : GraphGlyphComponentBase
{
    private IReadOnlyList<string> _ramp = GraphGlyphs.Shade;
    private string _fill = "█";

    /// <summary>The left series.</summary>
    [Parameter] public GraphSeries? From { get; set; }

    /// <summary>The right series.</summary>
    [Parameter] public GraphSeries? To { get; set; }

    /// <summary>Text under the arrow, such as a processor or a version.</summary>
    [Parameter] public string? Processor { get; set; }

    protected override void OnParametersSet()
    {
        _ramp = GraphGlyphs.Resolve(Glyphs ?? GraphGlyphSet.Shade, CustomGlyphs);
        _fill = GraphGlyphs.TrackMarks(_ramp, ("-", "░", "█")).Fill;
    }

    private static int Height(GraphSeries? series) => series?.Large == true ? 8 : 5;
}
