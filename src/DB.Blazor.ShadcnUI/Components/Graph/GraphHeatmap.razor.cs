using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphHeatmap : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private IReadOnlyList<string> _columns = [];
    private IReadOnlyList<string> _ramp = GraphGlyphs.Shade;
    private double _peak;

    /// <summary>Column headings.</summary>
    [Parameter] public IReadOnlyList<string>? Columns { get; set; }

    /// <summary>An alternative to <see cref="Columns"/>: <c>"Mon Tue Wed"</c>.</summary>
    [Parameter] public string? ColumnsText { get; set; }

    /// <summary>The labelled rows.</summary>
    [Parameter] public IReadOnlyList<GraphHeatmapRow> Rows { get; set; } = [];

    /// <summary>The value that maps to the brightest cell; defaults to the largest value.</summary>
    [Parameter] public double? Max { get; set; }

    /// <summary>Show the Less → More scale.</summary>
    [Parameter] public bool Legend { get; set; } = true;

    [Parameter] public string? Caption { get; set; }

    [Parameter] public GraphGlyphSet? Glyphs { get; set; }

    [Parameter] public IReadOnlyList<string>? CustomGlyphs { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    protected override void OnParametersSet()
    {
        _columns = Columns
            ?? (string.IsNullOrWhiteSpace(ColumnsText)
                ? []
                : ColumnsText.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        _ramp = GraphGlyphs.Resolve(Glyphs ?? GraphGlyphSet.Shade, CustomGlyphs);
        _peak = Max ?? Math.Max(0d, Rows.SelectMany(row => row.Values).DefaultIfEmpty(0d).Max());
    }

    private string GridStyle => $"grid-template-columns: minmax(0,7rem) repeat({Math.Max(_columns.Count, 1)}, minmax(0,1fr));";

    private string RowStyle(int index) => $"{GridStyle} animation-delay:{Math.Min(index * 40, 280)}ms;";

    private string RowLabel(GraphHeatmapRow row) =>
        $"{row.Label}: {string.Join(", ", _columns.Select((column, index) =>
            $"{column} {(index < row.Values.Count ? GraphData.Number(row.Values[index]) : "0")}"))}";
}
