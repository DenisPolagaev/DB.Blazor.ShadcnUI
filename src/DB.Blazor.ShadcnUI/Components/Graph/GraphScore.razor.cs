using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphScore : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private double _fallback = 5d;
    private bool _anyAccent;
    private (string Empty, string Mid, string Fill) _marks = ("○", "◐", "●");

    /// <summary>The rated rows.</summary>
    [Parameter] public IReadOnlyList<GraphScoreRow> Rows { get; set; } = [];

    /// <summary>The dots per row; defaults to the first row's <c>Max</c>, then five.</summary>
    [Parameter] public double? Max { get; set; }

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
            ("○", "◐", "●"));
        _fallback = Max ?? Rows.FirstOrDefault(row => row.Max is not null)?.Max ?? 5d;
        _anyAccent = Rows.Any(row => row.Accent);
    }

    private static string Format(double value) => value == Math.Truncate(value) ? GraphData.Plain(value, 0) : GraphData.Plain(value, 1);
}
