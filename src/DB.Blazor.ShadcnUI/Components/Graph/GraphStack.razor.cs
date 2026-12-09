using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphStack : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private sealed record PaintCell(string Glyph, string Class, bool Dim);

    private sealed record LegendItem(string Glyph, string Label, string Class, bool Highlighted, bool Dim);

    private readonly List<LegendItem> _legend = [];
    private IReadOnlyList<string> _ramp = GraphGlyphs.StackDefault;

    /// <summary>The rows to stack.</summary>
    [Parameter] public IReadOnlyList<GraphStackRow> Rows { get; set; } = [];

    /// <summary>The label to accent in mono; the first series is accented when omitted.</summary>
    [Parameter] public string? Accent { get; set; }

    /// <summary>The number of cells in a track.</summary>
    [Parameter] public int Ticks { get; set; } = 24;

    [Parameter] public GraphGlyphSet? Glyphs { get; set; }

    [Parameter] public IReadOnlyList<string>? CustomGlyphs { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    protected override void OnParametersSet()
    {
        _ramp = GraphGlyphs.Resolve(Glyphs ?? GraphGlyphSet.Shade, CustomGlyphs);
        if (Glyphs is null && CustomGlyphs is null)
        {
            _ramp = GraphGlyphs.StackDefault;
        }

        _legend.Clear();
        foreach (var segment in Rows.SelectMany(row => row.Segments))
        {
            if (_legend.Any(item => item.Label == segment.Label))
            {
                continue;
            }

            var index = _legend.Count;
            var highlighted = Palette == GraphPalette.Mono
                ? (Accent is null ? index == 0 : segment.Label == Accent)
                : true;
            _legend.Add(new LegendItem(
                _ramp[index % _ramp.Count],
                segment.Label,
                GraphClasses.Series(Palette, index),
                highlighted,
                Palette == GraphPalette.Mono && !highlighted));
        }
    }

    private IEnumerable<PaintCell> Paint(GraphStackRow row)
    {
        if (row.Segments.Count == 0)
        {
            yield break;
        }

        var total = row.Segments.Sum(segment => segment.Value);
        if (total <= 0)
        {
            total = 1;
        }

        var left = Ticks;
        for (var index = 0; index < row.Segments.Count; index++)
        {
            var segment = row.Segments[index];
            var raw = (int)Math.Round(segment.Value / total * Ticks);
            var count = index == row.Segments.Count - 1
                ? Math.Max(0, left)
                : Math.Min(Math.Max(0, raw), left);
            left -= count;

            var legendIndex = _legend.FindIndex(item => item.Label == segment.Label);
            if (legendIndex < 0)
            {
                legendIndex = 0;
            }

            var legend = _legend[legendIndex];
            var glyph = _ramp[legendIndex % _ramp.Count];

            for (var cell = 0; cell < count; cell++)
            {
                yield return new PaintCell(glyph, legend.Class, legend.Dim);
            }
        }
    }

    private static string RowLabel(GraphStackRow row) =>
        $"{row.Label}: {string.Join(", ", row.Segments.Select(segment => $"{segment.Label} {GraphData.Number(segment.Value)}"))}";
}
