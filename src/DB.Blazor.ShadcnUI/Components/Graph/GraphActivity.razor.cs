using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphActivity : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private sealed record Cell(DateOnly Date, double Count, bool InRange);

    private sealed record Week(List<Cell> Days);

    private readonly List<Week> _weeks = [];
    private readonly List<string> _months = [];
    private IReadOnlyList<string> _ramp = GraphGlyphs.Shade;
    private IReadOnlyList<string> _dayLabels = [];
    private string _quiet = "·";
    private string _summary = string.Empty;
    private double _peak;
    private double _total;
    private ElementReference _scrollRef;
    private IJSObjectReference? _module;
    private int _lastWeeks = -1;

    /// <summary>The days with values.</summary>
    [Parameter] public IReadOnlyList<GraphActivityDay> Days { get; set; } = [];

    /// <summary>0 for Sunday, 1 for Monday.</summary>
    [Parameter] public int WeekStartsOn { get; set; }

    /// <summary>The value that maps to the brightest cell.</summary>
    [Parameter] public double? Max { get; set; }

    /// <summary>Show the Less → More scale.</summary>
    [Parameter] public bool Legend { get; set; } = true;

    /// <summary>Show the contributions summary; set to false to drop it.</summary>
    [Parameter] public bool ShowCaption { get; set; } = true;

    [Parameter] public string? Caption { get; set; }

    [Parameter] public GraphGlyphSet? Glyphs { get; set; }

    [Parameter] public IReadOnlyList<string>? CustomGlyphs { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    protected override void OnParametersSet()
    {
        _ramp = GraphGlyphs.Resolve(Glyphs ?? GraphGlyphSet.Shade, CustomGlyphs);
        _quiet = _ramp[0];
        _peak = Max ?? Math.Max(0d, Days.Select(day => day.Count).DefaultIfEmpty(0d).Max());
        _total = Days.Sum(day => day.Count);
        _summary = ShadcnLocalizer.Format("GraphContributionSummary", GraphData.Number(_total, 0));
        _dayLabels = WeekStartsOn == 1
            ? ["M", "", "W", "", "F", "", ""]
            : ["", "M", "", "W", "", "F", ""];

        _weeks.Clear();
        _months.Clear();
        if (Days.Count == 0)
        {
            return;
        }

        var counts = Days.ToDictionary(day => day.Date, day => day.Count);
        var min = Days.Min(day => day.Date);
        var maxDate = Days.Max(day => day.Date);
        var lead = ((int)min.DayOfWeek - WeekStartsOn + 7) % 7;
        var trail = (WeekStartsOn + 6 - (int)maxDate.DayOfWeek + 7) % 7;
        var first = min.AddDays(-lead);
        var last = maxDate.AddDays(trail);

        for (var date = first; date <= last; date = date.AddDays(1))
        {
            var inRange = date >= min && date <= maxDate;
            var week = _weeks.Count == 0 || _weeks[^1].Days.Count == 7
                ? null
                : _weeks[^1];
            if (week is null)
            {
                _weeks.Add(new Week(new List<Cell>()));
            }

            _weeks[^1].Days.Add(new Cell(date, inRange ? counts.GetValueOrDefault(date) : 0, inRange));
        }

        for (var index = 0; index < _weeks.Count; index++)
        {
            var start = _weeks[index].Days.FirstOrDefault(cell => cell.InRange && cell.Date.Day == 1);
            _months.Add(start is null ? string.Empty : start.Date.ToString("MMM", ShadcnLocalizer.CurrentCulture));
        }
    }

    /// <summary>Opens the strip on the latest weeks, like the mdxcn layout effect.</summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_lastWeeks == _weeks.Count)
        {
            return;
        }

        _lastWeeks = _weeks.Count;
        try
        {
            _module ??= await Js.InvokeAsync<IJSObjectReference?>(
                "import", "./_content/DB.Blazor.ShadcnUI/dp-graph.js");
            if (_module is null)
            {
                // No JS runtime (bUnit loose mode, prerender): the figure is still readable.
                return;
            }

            await _module.InvokeVoidAsync("scrollToEnd", _scrollRef);
        }
        catch (Exception)
        {
            // A circuit that disconnected mid-render degrades like every other component.
        }
    }

    /// <summary>Releases the JavaScript module.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_module is null)
        {
            return;
        }

        try
        {
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
        }
    }
}
