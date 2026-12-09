using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphMeter : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private double _clamped;
    private int _filled;
    private (string Empty, string Mid, string Fill) _marks = ("-", "=", "=");

    /// <summary>The fraction, <c>0..1</c>.</summary>
    [Parameter] public double? Value { get; set; }

    /// <summary>An alternative to <see cref="Value"/>: <c>"0.67"</c> or <c>"67%"</c>.</summary>
    [Parameter] public string? ValueText { get; set; }

    /// <summary>The number of cells in the track.</summary>
    [Parameter] public int Ticks { get; set; } = 14;

    [Parameter] public string? Caption { get; set; }

    [Parameter] public GraphGlyphSet? Glyphs { get; set; }

    [Parameter] public IReadOnlyList<string>? CustomGlyphs { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    private string PercentText => $"{Math.Round(_clamped * 100d)}%";

    protected override void OnParametersSet()
    {
        _marks = GraphGlyphs.TrackMarks(
            Glyphs is null ? CustomGlyphs : GraphGlyphs.Resolve(Glyphs.Value, CustomGlyphs),
            ("-", "=", "="));
        _clamped = Math.Clamp(Value ?? GraphData.Fraction(ValueText), 0d, 1d);
        Ticks = Math.Max(Ticks, 1);
        _filled = (int)Math.Round(_clamped * Ticks);
    }
}
