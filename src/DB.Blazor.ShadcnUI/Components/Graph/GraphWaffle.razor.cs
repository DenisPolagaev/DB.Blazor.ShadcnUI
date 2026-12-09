using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphWaffle : GraphGlyphComponentBase
{
    private double _clamped;
    private int _filled;
    private int _rows;
    private int _cells;
    private int _columns;
    private (string Empty, string Mid, string Fill) _marks = ("░", "░", "█");

    /// <summary>The fraction, <c>0..1</c>.</summary>
    [Parameter] public double? Value { get; set; }

    /// <summary>An alternative to <see cref="Value"/>: <c>"0.73"</c> or <c>"73%"</c>.</summary>
    [Parameter] public string? ValueText { get; set; }

    /// <summary>The total number of cells.</summary>
    [Parameter] public int Cells { get; set; } = 100;

    /// <summary>The number of cells per row.</summary>
    [Parameter] public int Columns { get; set; } = 10;

    [Parameter] public string? Caption { get; set; }

    private string PercentText => $"{Math.Round(_clamped * 100d)}%";

    protected override void OnParametersSet()
    {
        _marks = GraphGlyphs.TrackMarks(
            Glyphs is null ? CustomGlyphs : GraphGlyphs.Resolve(Glyphs.Value, CustomGlyphs),
            ("░", "░", "█"));
        _clamped = Math.Clamp(Value ?? GraphData.Fraction(ValueText), 0d, 1d);
        _cells = Math.Max(Cells, 1);
        _columns = Math.Max(Columns, 1);
        _filled = (int)Math.Round(_clamped * _cells);
        _rows = (int)Math.Ceiling(_cells / (double)_columns);
    }
}
