using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphWaterfall : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private readonly List<Segment> _segments = [];
    private (string Empty, string Mid, string Fill) _marks = ("-", "░", "█");
    private double _low;
    private double _high;

    private sealed record Segment(
        string Label,
        double Value,
        string? Display,
        GraphWaterfallKind Kind,
        double From,
        double To);

    /// <summary>The rows; the first renders as the start and the last as the end.</summary>
    [Parameter] public IReadOnlyList<GraphWaterfallItem> Items { get; set; } = [];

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
        _marks = GraphGlyphs.TrackMarks(
            Glyphs is null ? CustomGlyphs : GraphGlyphs.Resolve(Glyphs.Value, CustomGlyphs),
            ("-", "░", "█"));

        _segments.Clear();
        var run = 0d;
        for (var index = 0; index < Items.Count; index++)
        {
            var item = Items[index];
            var kind = item.Kind ?? (index == 0
                ? GraphWaterfallKind.Start
                : index == Items.Count - 1
                    ? GraphWaterfallKind.End
                    : item.Value >= 0 ? GraphWaterfallKind.In : GraphWaterfallKind.Out);
            var magnitude = Math.Abs(item.Value);

            var (from, to) = kind switch
            {
                GraphWaterfallKind.Start => (0d, item.Value),
                GraphWaterfallKind.In => (run, run + magnitude),
                GraphWaterfallKind.Out => (run - magnitude, run),
                _ => (0d, item.Value),
            };

            _segments.Add(new Segment(item.Label, item.Value, item.Display, kind, from, to));

            run = kind switch
            {
                GraphWaterfallKind.In => run + magnitude,
                GraphWaterfallKind.Out => run - magnitude,
                _ => item.Value,
            };
        }

        _low = Math.Min(0d, _segments.Select(segment => Math.Min(segment.From, segment.To)).DefaultIfEmpty(0d).Min());
        _high = Math.Max(1d, _segments.Select(segment => Math.Max(segment.From, segment.To)).DefaultIfEmpty(1d).Max());
    }

    private int Column(double value)
    {
        var span = _high - _low;
        return (int)Math.Round((value - _low) / (span == 0 ? 1 : span) * Ticks);
    }

    private string ToneClass(Segment segment, bool filled)
    {
        if (!filled)
        {
            return GraphClasses.Tone(GraphTone.Empty, Palette);
        }

        return segment.Kind switch
        {
            GraphWaterfallKind.Out => GraphClasses.Tone(GraphTone.Secondary, Palette),
            GraphWaterfallKind.Start => "text-foreground",
            _ => GraphClasses.Tone(GraphTone.Primary, Palette),
        };
    }

    private string? ValueClass(Segment segment) => Cx(
        "text-right tabular-nums",
        segment.Kind == GraphWaterfallKind.Out ? GraphClasses.Tone(GraphTone.Secondary, Palette) : null,
        segment.Kind == GraphWaterfallKind.End ? GraphClasses.Tone(GraphTone.Primary, Palette) : null,
        segment.Kind is GraphWaterfallKind.Start or GraphWaterfallKind.In ? "text-foreground" : null);

    private static string Format(Segment segment)
    {
        if (!string.IsNullOrWhiteSpace(segment.Display))
        {
            return segment.Display;
        }

        var absolute = GraphData.Number(Math.Abs(segment.Value), 3);
        return segment.Kind switch
        {
            GraphWaterfallKind.In => $"+{absolute}",
            GraphWaterfallKind.Out => $"−{absolute}",
            _ => GraphData.Number(segment.Value, 3),
        };
    }
}
