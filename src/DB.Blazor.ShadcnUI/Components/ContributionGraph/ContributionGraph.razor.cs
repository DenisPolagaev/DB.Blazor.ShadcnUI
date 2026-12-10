using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Kibo's <c>ContributionGraph</c>: a GitHub-style activity calendar of 53 week columns, a shade
/// per day, month and weekday labels, a total and a hover/focus readout.
/// </summary>
/// <remarks>
/// <para>
/// The port is pure markup: a CSS grid of <c>BlockSize</c> squares, one per day, so every block is
/// a real focusable element with an accessible label (a tooltip is the same text). The shade is
/// either the explicit <see cref="ContributionDay.Level"/> or is derived from the count against the
/// busiest day, matching Kibo's pre-computed <c>level</c> contract.
/// </para>
/// <para>
/// Without explicit <see cref="StartDate"/>/<see cref="EndDate"/> the grid shows the 53 weeks that
/// end with the latest day in <see cref="Days"/> (or today). Supplying a range snaps it outward to
/// whole weeks, so the columns always contain seven days. The reveal animation reuses the library's
/// <c>graph-reveal</c> keyframes, which already honour <c>prefers-reduced-motion</c>.
/// </para>
/// </remarks>
public partial class ContributionGraph : ShadcnComponent
{
    private const int DefaultWeeks = 53;
    private const int LabelHeight = 18;

    private static readonly string[] GreenRamp = ["var(--muted)", "#9be9a8", "#40c463", "#30a14e", "#216e39"];
    private static readonly string[] BlueRamp = ["var(--muted)", "#bfdbfe", "#60a5fa", "#2563eb", "#1e40af"];
    private static readonly string[] VioletRamp = ["var(--muted)", "#ddd6fe", "#a78bfa", "#7c3aed", "#5b21b6"];
    private static readonly string[] OrangeRamp = ["var(--muted)", "#fed7aa", "#fb923c", "#ea580c", "#9a3412"];

    private sealed record Cell(DateOnly Date, double Count, int Level, bool InRange);

    private sealed record Week(List<Cell> Days);

    private sealed record MonthLabel(int WeekIndex, string Label);

    private readonly record struct BuildKey(
        DateOnly? StartDate,
        DateOnly? EndDate,
        DateOnly? TodayFallback,
        int MaxLevel,
        int WeekStartIndex,
        string CultureName);

    private readonly List<Week> _weeks = [];
    private readonly List<MonthLabel> _months = [];
    private Dictionary<DateOnly, ContributionDay> _byDate = [];
    private IReadOnlyList<ContributionDay>? _daysReference;
    private ContributionDay[]? _daysSnapshot;
    private BuildKey? _buildKey;

    private Cell? _active;
    private DateOnly _firstDate;
    private DateOnly _lastDate;
    private int _maxLevel = 4;
    private int _totalYear;
    private double _peak;
    private double _total;

    /// <summary>The days to draw; a missing day is an empty block.</summary>
    [Parameter]
    public IReadOnlyList<ContributionDay> Days { get; set; } = [];

    /// <summary>The first day of the range; omitted means 53 weeks ending at the latest day.</summary>
    [Parameter]
    public DateOnly? StartDate { get; set; }

    /// <summary>The last day of the range; omitted means the latest day in <see cref="Days"/> or today.</summary>
    [Parameter]
    public DateOnly? EndDate { get; set; }

    /// <summary>
    /// The highest shade, <c>4</c> by default. <see cref="Levels"/> wins when it is greater than one.
    /// </summary>
    [Parameter]
    public int MaxLevel { get; set; } = 4;

    /// <summary>
    /// The number of shades including the empty one, in <c>2..5</c>. <c>0</c> (the default) derives
    /// it from <see cref="MaxLevel"/>; a value of two or more overrides it.
    /// </summary>
    [Parameter]
    public int Levels { get; set; }

    /// <summary>Draws the month names above the week columns, <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowMonthLabels { get; set; } = true;

    /// <summary>Draws the Mon/Wed/Fri labels left of the rows, <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowWeekdayLabels { get; set; } = true;

    /// <summary>Shows the "{count} activities in {year}" total, <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowTotal { get; set; } = true;

    /// <summary>Shows the Less → More legend, <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowLegend { get; set; } = true;

    /// <summary>Adds native titles and the hover/focus readout, <c>true</c> by default.</summary>
    [Parameter]
    public bool Tooltip { get; set; } = true;

    /// <summary>The color ramp; Kibo's muted ramp by default.</summary>
    [Parameter]
    public ContributionColorScheme ColorScheme { get; set; } = ContributionColorScheme.Muted;

    /// <summary>The first day of a week; only <see cref="DayOfWeek.Sunday"/> and Monday are distinct.</summary>
    [Parameter]
    public DayOfWeek WeekStart { get; set; } = DayOfWeek.Sunday;

    /// <summary>The edge of one square in CSS pixels, <c>12</c> by default.</summary>
    [Parameter]
    public int BlockSize { get; set; } = 12;

    /// <summary>Gap between squares in CSS pixels, <c>3</c> by default.</summary>
    [Parameter]
    public int BlockMargin { get; set; } = 3;

    /// <summary>The corner radius of a square in CSS pixels, <c>2</c> by default.</summary>
    [Parameter]
    public int BlockRadius { get; set; } = 2;

    /// <summary>Accessible name of the figure; "Contribution graph" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The total activity count in the rendered range.</summary>
    public double TotalCount => _total;

    /// <summary>The first day of the rendered grid (a week boundary).</summary>
    public DateOnly RangeStart => _firstDate;

    /// <summary>The last day of the rendered grid (a week boundary).</summary>
    public DateOnly RangeEnd => _lastDate;

    /// <summary>The number of shades including the empty one.</summary>
    public int EffectiveLevels => _maxLevel + 1;

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Contribution graph");

    private int Square => Math.Max(4, BlockSize);

    private int Gap => Math.Max(0, BlockMargin);

    private int WeekStartIndex => WeekStart == DayOfWeek.Monday ? 1 : 0;

    private string WeekStartName => WeekStart == DayOfWeek.Monday ? "monday" : "sunday";

    private string SchemeName => ColorScheme switch
    {
        ContributionColorScheme.Green => "green",
        ContributionColorScheme.Blue => "blue",
        ContributionColorScheme.Violet => "violet",
        ContributionColorScheme.Orange => "orange",
        _ => "muted",
    };

    private string? Classes => MergeClass(
        "cn-contribution-graph flex w-full min-w-0 flex-col gap-2 text-xs text-foreground");

    private string GridStyle =>
        $"grid-auto-flow:column;grid-template-rows:repeat(7,{Square}px);grid-auto-columns:{Square}px;gap:{Gap}px;";

    private string MonthStyle =>
        $"grid-template-columns:repeat({Math.Max(_weeks.Count, 1)},{Square}px);gap:{Gap}px;height:{LabelHeight}px;";

    private string WeekdayStyle =>
        $"grid-template-rows:repeat(7,{Square}px);gap:{Gap}px;padding-top:{(ShowMonthLabels ? LabelHeight + Gap : 0)}px;";

    private string TooltipText => _active is Cell cell
        ? CellLabel(cell)
        : ShadcnLocalizer.Get("Hover or focus a day for details");

    private string TotalText =>
        ShadcnLocalizer.Format("{0} activities in {1}", GraphData.Number(_total, 0), _totalYear);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _maxLevel = ResolveMaxLevel();

        var daysReferenceChanged = !ReferenceEquals(Days, _daysReference);
        var daysUnchanged = !daysReferenceChanged
            && _daysSnapshot is not null
            && Days.SequenceEqual(_daysSnapshot);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var buildKey = new BuildKey(
            StartDate,
            EndDate,
            Days.Count == 0 && EndDate is null ? today : null,
            _maxLevel,
            WeekStartIndex,
            ShadcnLocalizer.CurrentCulture.Name);

        // A parent re-render (for example a ticking clock elsewhere on the page) should not rebuild
        // the 53-column grid. Compare record values as well as the list reference so in-place updates
        // remain visible to callers that reuse a mutable list.
        if (daysUnchanged && _buildKey == buildKey)
        {
            return;
        }

        if (daysReferenceChanged || !daysUnchanged)
        {
            _active = null;
        }

        _daysReference = Days;
        _daysSnapshot = Days.ToArray();
        _buildKey = buildKey;

        _byDate = new Dictionary<DateOnly, ContributionDay>();

        foreach (var day in Days)
        {
            _byDate[day.Date] = day;
        }

        var fallbackEnd = _byDate.Count > 0 ? _byDate.Keys.Max() : today;
        var end = EndDate ?? fallbackEnd;
        var start = StartDate;
        if (start is DateOnly explicitStart && explicitStart > end)
        {
            (start, end) = (end, explicitStart);
        }

        var endWeek = StartOfWeek(end);
        var first = start is DateOnly rangeStartValue
            ? StartOfWeek(rangeStartValue)
            : endWeek.AddDays(-7 * (DefaultWeeks - 1));
        var last = endWeek.AddDays(6);

        _firstDate = first;
        _lastDate = last;
        _peak = 0d;
        _total = 0d;

        var rangeStart = start ?? first;
        var rangeEnd = end;
        _totalYear = rangeEnd.Year;

        foreach (var (date, day) in _byDate)
        {
            if (date < rangeStart || date > rangeEnd)
            {
                continue;
            }

            _peak = Math.Max(_peak, day.Count);
            _total += day.Count;
        }

        _weeks.Clear();
        _months.Clear();

        var weekCount = (last.DayNumber - first.DayNumber) / 7 + 1;
        for (var weekIndex = 0; weekIndex < weekCount; weekIndex++)
        {
            var weekStart = first.AddDays(weekIndex * 7);
            var days = new List<Cell>(7);
            for (var dayIndex = 0; dayIndex < 7; dayIndex++)
            {
                var date = weekStart.AddDays(dayIndex);
                var inRange = date >= rangeStart && date <= rangeEnd;
                var count = inRange && _byDate.TryGetValue(date, out var day) ? day.Count : 0d;
                var level = inRange && _byDate.TryGetValue(date, out var shaded)
                    ? ResolveLevel(shaded)
                    : 0;
                days.Add(new Cell(date, count, level, inRange));
            }

            _weeks.Add(new Week(days));
        }

        BuildMonthLabels();
    }

    private int ResolveMaxLevel()
    {
        var configured = Math.Clamp(MaxLevel, 0, 4);
        var count = Levels > 1 ? Math.Clamp(Levels, 2, 5) : configured + 1;
        return Math.Min(count - 1, 4);
    }

    private int ResolveLevel(ContributionDay day)
    {
        if (day.Level is int explicitLevel)
        {
            return Math.Clamp(explicitLevel, 0, _maxLevel);
        }

        if (day.Count <= 0d || _peak <= 0d || _maxLevel <= 0)
        {
            return 0;
        }

        return Math.Max(1, (int)Math.Round(Math.Clamp(day.Count / _peak, 0d, 1d) * _maxLevel));
    }

    private DateOnly StartOfWeek(DateOnly date)
    {
        var index = (int)date.DayOfWeek;
        var offset = (index - WeekStartIndex + 7) % 7;
        return date.AddDays(-offset);
    }

    private void BuildMonthLabels()
    {
        var culture = ShadcnLocalizer.CurrentCulture;
        string? previous = null;

        for (var index = 0; index < _weeks.Count; index++)
        {
            var cell = _weeks[index].Days.FirstOrDefault(day => day.InRange);
            if (cell is null)
            {
                continue;
            }

            var label = cell.Date.ToString("MMM", culture);
            if (!string.Equals(label, previous, StringComparison.Ordinal))
            {
                _months.Add(new MonthLabel(index, label));
                previous = label;
            }
        }

        // Kibo keeps a month label only when it has room for at least three weeks: otherwise the
        // first two labels collide and the last one runs off the right edge.
        if (_months.Count > 1 && _months[1].WeekIndex - _months[0].WeekIndex < 3)
        {
            _months.RemoveAt(0);
        }

        if (_months.Count > 1 && _weeks.Count - _months[^1].WeekIndex < 3)
        {
            _months.RemoveAt(_months.Count - 1);
        }
    }

    private void Show(Cell cell)
    {
        if (!Tooltip || _active == cell)
        {
            return;
        }

        _active = cell;
    }

    private void Clear()
    {
        if (!Tooltip || _active is null)
        {
            return;
        }

        _active = null;
    }

    private string CellLabel(Cell cell)
    {
        var date = cell.Date.ToString("MMM d, yyyy", ShadcnLocalizer.CurrentCulture);
        var count = GraphData.Number(cell.Count, 0);
        var template = Math.Abs(cell.Count - 1d) < 0.0001d
            ? "{0}: {1} contribution"
            : "{0}: {1} contributions";
        return ShadcnLocalizer.Format(template, date, count);
    }

    private string CellStyle(Cell cell, int weekIndex)
    {
        var color = ColorFor(cell.Level);
        var opacity = ColorScheme == ContributionColorScheme.Muted && cell.Level > 0
            ? $";opacity:{(0.2d * cell.Level).ToString("0.0", CultureInfo.InvariantCulture)}"
            : string.Empty;
        var delay = Math.Min(weekIndex * 8, 260);
        return $"background-color:{color}{opacity};border-radius:{Math.Max(0, BlockRadius)}px;animation-delay:{delay}ms;";
    }

    private string ColorFor(int level)
    {
        var index = Math.Clamp(level, 0, Math.Min(_maxLevel, 4));
        return ColorScheme switch
        {
            ContributionColorScheme.Green => GreenRamp[index],
            ContributionColorScheme.Blue => BlueRamp[index],
            ContributionColorScheme.Violet => VioletRamp[index],
            ContributionColorScheme.Orange => OrangeRamp[index],
            _ => index == 0 ? "var(--muted)" : "var(--muted-foreground)",
        };
    }

    private string LegendStyle(int level)
    {
        var color = ColorFor(level);
        var opacity = ColorScheme == ContributionColorScheme.Muted && level > 0
            ? $";opacity:{(0.2d * level).ToString("0.0", CultureInfo.InvariantCulture)}"
            : string.Empty;
        return $"background-color:{color}{opacity};border-radius:{Math.Max(0, BlockRadius)}px;";
    }

    private string WeekdayLabel(int dayIndex)
    {
        var effective = (dayIndex + WeekStartIndex) % 7;
        return effective switch
        {
            1 => ShadcnLocalizer.Get("Mon"),
            3 => ShadcnLocalizer.Get("Wed"),
            5 => ShadcnLocalizer.Get("Fri"),
            _ => string.Empty,
        };
    }

    private static string InvariantDate(DateOnly date) =>
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
