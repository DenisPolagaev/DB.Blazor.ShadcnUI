using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphUptime : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private readonly List<IReadOnlyList<GraphUptimeStatus>> _rows = [];
    private readonly Dictionary<GraphUptimeStatus, string> _mark = [];
    private IReadOnlyList<GraphUptimeStatus> _days = [];
    private int _known;
    private int _percent;
    private IReadOnlyList<string> _ramp = GraphGlyphs.Shade;

    /// <summary>The days, in order.</summary>
    [Parameter] public IReadOnlyList<GraphUptimeStatus>? Days { get; set; }

    /// <summary>An alternative to <see cref="Days"/>: <c>"ok*40 degraded ok*20 down*2"</c>.</summary>
    [Parameter] public string? DaysText { get; set; }

    /// <summary>The label of the first day.</summary>
    [Parameter] public string? From { get; set; }

    /// <summary>The label of the last day.</summary>
    [Parameter] public string? To { get; set; }

    /// <summary>The number of days per row.</summary>
    [Parameter] public int Columns { get; set; } = 30;

    [Parameter] public GraphGlyphSet? Glyphs { get; set; }

    [Parameter] public IReadOnlyList<string>? CustomGlyphs { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    protected override void OnParametersSet()
    {
        _ramp = GraphGlyphs.Resolve(Glyphs ?? GraphGlyphSet.Shade, CustomGlyphs);
        var last = _ramp.Count - 1;
        _mark[GraphUptimeStatus.Ok] = _ramp[last];
        _mark[GraphUptimeStatus.Degraded] = _ramp[Math.Min(2, last)];
        _mark[GraphUptimeStatus.Down] = _ramp[0];
        _mark[GraphUptimeStatus.Empty] = "-";

        _days = Days ?? GraphData.Runs(DaysText)
            .Select(token => Enum.TryParse<GraphUptimeStatus>(token, ignoreCase: true, out var status) ? status : (GraphUptimeStatus?)null)
            .Where(status => status is not null)
            .Select(status => status!.Value)
            .ToArray();

        var columns = Math.Max(1, Columns);
        _rows.Clear();
        for (var index = 0; index < _days.Count; index += columns)
        {
            _rows.Add(_days.Skip(index).Take(columns).ToArray());
        }

        _known = _days.Count(day => day != GraphUptimeStatus.Empty);
        var ok = _days.Count(day => day == GraphUptimeStatus.Ok);
        _percent = _known == 0 ? 0 : (int)Math.Round(ok / (double)_known * 100d);
    }

    private string ToneOf(GraphUptimeStatus status) => status switch
    {
        GraphUptimeStatus.Ok => GraphClasses.Tone(GraphTone.Primary, Palette),
        GraphUptimeStatus.Degraded => GraphClasses.Tone(GraphTone.Secondary, Palette),
        _ => GraphClasses.Tone(GraphTone.Empty, Palette),
    };
}
