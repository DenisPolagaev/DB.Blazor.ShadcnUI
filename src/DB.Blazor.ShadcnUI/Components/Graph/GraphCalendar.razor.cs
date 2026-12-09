using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphCalendar : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private readonly Dictionary<int, bool> _marks = [];
    private readonly List<GraphCalendarMark> _notes = [];
    private readonly List<IReadOnlyList<int?>> _weeks = [];
    private IReadOnlyList<string> _headers = [];
    private string _monthName = string.Empty;

    /// <summary>The year.</summary>
    [Parameter] public int Year { get; set; } = DateTime.Today.Year;

    /// <summary>The month, <c>1..12</c>.</summary>
    [Parameter] public int Month { get; set; } = DateTime.Today.Month;

    /// <summary>0 for Sunday, 1 for Monday.</summary>
    [Parameter] public int WeekStartsOn { get; set; } = 1;

    /// <summary>The marked days.</summary>
    [Parameter] public IReadOnlyList<GraphCalendarMark> Marks { get; set; } = [];

    /// <summary>The day that is "today", drawn as <c>[day]</c>.</summary>
    [Parameter] public int? Today { get; set; }

    /// <summary>Overrides the default <c>Month Year</c> caption.</summary>
    [Parameter] public string? Caption { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    protected override void OnParametersSet()
    {
        Month = Math.Clamp(Month, 1, 12);
        var first = new DateOnly(Year, Month, 1);
        var days = DateTime.DaysInMonth(Year, Month);
        var pad = ((int)first.DayOfWeek - WeekStartsOn + 7) % 7;
        var trailing = (7 - ((pad + days) % 7)) % 7;
        _headers = WeekStartsOn == 1
            ? ["M", "T", "W", "T", "F", "S", "S"]
            : ["S", "M", "T", "W", "T", "F", "S"];
        _monthName = first.ToString("MMMM", ShadcnLocalizer.CurrentCulture);

        _marks.Clear();
        _notes.Clear();
        foreach (var mark in Marks.OrderBy(mark => mark.Day))
        {
            _marks[mark.Day] = mark.Accent;
            if (!string.IsNullOrWhiteSpace(mark.Label))
            {
                _notes.Add(mark);
            }
        }

        _weeks.Clear();
        var grid = new List<int?>();
        for (var index = 0; index < pad; index++)
        {
            grid.Add(null);
        }

        for (var day = 1; day <= days; day++)
        {
            grid.Add(day);
        }

        for (var index = 0; index < trailing; index++)
        {
            grid.Add(null);
        }

        for (var index = 0; index < grid.Count; index += 7)
        {
            _weeks.Add(grid.Skip(index).Take(7).ToArray());
        }

        Caption ??= first.ToString("MMMM yyyy", ShadcnLocalizer.CurrentCulture);
    }

    private string Spoken => ShadcnLocalizer.Format("GraphCalendarSpoken", _monthName, Year);
}
