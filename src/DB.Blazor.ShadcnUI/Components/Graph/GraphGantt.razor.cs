using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphGantt : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private (string Empty, string Mid, string Fill) _marks = ("-", "░", "█");
    private int? _playhead;

    /// <summary>The bars; start/end are fractions of the track.</summary>
    [Parameter] public IReadOnlyList<GraphGanttItem> Items { get; set; } = [];

    /// <summary>Axis labels under the track.</summary>
    [Parameter] public IReadOnlyList<string>? Ticks { get; set; }

    /// <summary>The number of cells in a track.</summary>
    [Parameter] public int Columns { get; set; } = 24;

    /// <summary>Focus one bar and dim the rest.</summary>
    [Parameter] public string? Stage { get; set; }

    /// <summary>The playhead as a fraction, <c>0..1</c>.</summary>
    [Parameter] public double? Progress { get; set; }

    [Parameter] public GraphGlyphSet? Glyphs { get; set; }

    [Parameter] public IReadOnlyList<string>? CustomGlyphs { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    private static string AriaLabel(GraphGanttItem item)
    {
        var label = ShadcnLocalizer.Format(
            "GraphGanttRange",
            item.Label,
            Math.Round(item.Start * 100),
            Math.Round(item.End * 100));
        return item.Complete is double complete
            ? ShadcnLocalizer.Format("GraphGanttComplete", label, Math.Round(complete * 100))
            : label;
    }

    protected override void OnParametersSet()
    {
        _marks = GraphGlyphs.TrackMarks(
            Glyphs is null ? CustomGlyphs : GraphGlyphs.Resolve(Glyphs.Value, CustomGlyphs),
            ("-", "░", "█"));
        Columns = Math.Max(Columns, 1);
        _playhead = Progress is double progress
            ? (int)Math.Round(Math.Clamp(progress, 0d, 1d) * (Columns - 1))
            : null;
    }
}
