using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphPlot : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private double _max;
    private double _min;
    private double _range = 1d;
    private int _revealed;
    private int _lastLive;
    private string? _start;
    private string? _end;
    private (string Empty, string Mid, string Fill) _marks = ("-", "░", "█");

    /// <summary>The values, one per column.</summary>
    [Parameter] public IReadOnlyList<double> Values { get; set; } = [];

    /// <summary>Optional labels; the first and last are drawn under the axis.</summary>
    [Parameter] public IReadOnlyList<string>? Labels { get; set; }

    /// <summary>The height of the plot in character rows.</summary>
    [Parameter] public int Height { get; set; } = 7;

    /// <summary>Line or filled area.</summary>
    [Parameter] public GraphPlotVariant Variant { get; set; } = GraphPlotVariant.Area;

    /// <summary>Reveal this fraction of the columns, <c>0..1</c>.</summary>
    [Parameter] public double Progress { get; set; } = 1d;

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
            ("-", "░", "█"));
        _max = Values.DefaultIfEmpty(0d).Max();
        _min = Math.Min(0d, Values.DefaultIfEmpty(0d).Min());
        _range = _max - _min == 0 ? 1 : _max - _min;
        _revealed = (int)Math.Round(Math.Clamp(Progress, 0d, 1d) * Values.Count);
        _lastLive = Math.Max(0, _revealed - 1);
        _start = Labels is { Count: > 0 } ? Labels[0] : null;
        _end = Labels is { Count: > 0 } ? Labels[^1] : null;
        Height = Math.Max(Height, 1);
    }

    private static string Format(double value) => GraphData.Plain(value, 1);
}
