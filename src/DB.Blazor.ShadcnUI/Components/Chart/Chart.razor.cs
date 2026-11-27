using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The port's replacement for a Recharts chart (<c>BarChart</c>/<c>LineChart</c>/<c>AreaChart</c>):
/// a real, static SVG chart with a band scale for categories, a nice linear Y scale, grouped and
/// stacked bars, lines, areas, a hover band per category, and a tooltip/legend host.
/// </summary>
/// <remarks>
/// Recharts wraps its chart in a <c>ResponsiveContainer</c> that measures the parent and re-lays
/// out on resize. The port does the same: <see cref="ChartContainer"/> reports its measured box
/// through <c>dp-chart.js</c> (a <c>ResizeObserver</c>) and the chart redraws in that box. Before
/// the first measurement — and whenever the container is not <see cref="ChartContainer.Responsive"/>
/// — the SVG falls back to the static coordinate system (<see cref="Width"/> ×
/// <see cref="Height"/>). The drawing always scales through its <c>viewBox</c>, so it never
/// stretches.
/// </remarks>
/// <remarks>
/// The SVG carries port-only <c>data-slot</c> markers — <c>chart-bar</c>, <c>chart-line</c>,
/// <c>chart-area</c>, <c>chart-grid</c>, <c>chart-x-axis</c>, <c>chart-y-axis</c>,
/// <c>chart-cursor</c>, <c>chart-hover</c> and the root/svg slots. Recharts has no such slots; the
/// port adds them so tests and consumers can target the engine's output without matching on tags
/// or presentation attributes.
/// </remarks>
public partial class Chart : IChartSlotOwner
{
    private const double MarginLeft = 36;
    private const double MarginRight = 8;
    private const double MarginTop = 8;
    private const double MarginBottom = 24;

    private readonly List<List<BarSeriesEntry>> _barGroups = new();
    private IReadOnlyList<double> _ticks = new double[] { 0, 1 };
    private double _niceMax = 1;
    private int? _activeIndex;
    private ChartTooltip? _tooltipSlot;
    private ChartLegend? _legendSlot;
    private bool _tooltipDefaultsApplied;

    /// <summary>
    /// The categories, in band order. A datum's <see cref="ChartDatum.Label"/> becomes an X axis
    /// tick and the tooltip header.
    /// </summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<ChartDatum> Data { get; set; } = Array.Empty<ChartDatum>();

    /// <summary>
    /// The series drawn on top of one another. Bars with the same <see cref="ChartSeries.StackId"/>
    /// share a slot in the category band and stack; every other series is grouped side by side.
    /// </summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<ChartSeries> Series { get; set; } = Array.Empty<ChartSeries>();

    /// <summary>
    /// The height of the fallback coordinate system, <c>200</c> by default. A responsive
    /// <see cref="ChartContainer"/> replaces it with its measured (or aspect-derived) height.
    /// </summary>
    [Parameter]
    public double Height { get; set; } = 200;

    /// <summary>
    /// The width of the fallback coordinate system, <c>600</c> by default. A responsive
    /// <see cref="ChartContainer"/> replaces it with its measured width; outside a container this
    /// only controls the drawing's aspect ratio and resolution because the SVG scales through its
    /// <c>viewBox</c>.
    /// </summary>
    [Parameter]
    public double Width { get; set; } = 600;

    /// <summary>Renders the category labels below the plot; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowXAxis { get; set; } = true;

    /// <summary>Renders the numeric tick labels left of the plot; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowYAxis { get; set; } = true;

    /// <summary>Renders the horizontal grid lines; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowGrid { get; set; } = true;

    /// <summary>
    /// Renders the tooltip (the built-in <see cref="ChartTooltipContent"/> or the optional
    /// <see cref="ChartTooltip"/> child); <see langword="true"/> by default.
    /// </summary>
    [Parameter]
    public bool ShowTooltip { get; set; } = true;

    /// <summary>Renders the legend below the plot; <see langword="false"/> by default.</summary>
    [Parameter]
    public bool ShowLegend { get; set; }

    /// <summary>The <c>aria-label</c> of the chart's <c>svg</c> (it always has <c>role="img"</c>).</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// Optional slots rendered inside the chart: a <see cref="ChartTooltip"/> configures the
    /// tooltip (and may replace its content). The port renders no other child here.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The config-plus-id context of the surrounding <see cref="ChartContainer"/>.</summary>
    [CascadingParameter]
    private ChartContext? Context { get; set; }

    private string? RootClasses => MergeClass("relative flex h-full w-full flex-col");

    /// <summary>
    /// The drawing width: the container's measured box when it has one, otherwise the static
    /// coordinate system. Recharts measures its parent the same way through
    /// <c>ResponsiveContainer</c>.
    /// </summary>
    private double LayoutWidth => Context?.Size is { Width: > 0 } size ? size.Width : Width;

    /// <summary>The drawing height: measured, aspect-derived, or <see cref="Height"/>.</summary>
    private double LayoutHeight => Context?.Size is { Height: > 0 } size ? size.Height : Height;

    private string ViewBox => $"0 0 {N(LayoutWidth)} {N(LayoutHeight)}";

    private double PlotLeft => MarginLeft;

    private double PlotTop => MarginTop;

    private double PlotRight => Math.Max(MarginLeft, LayoutWidth - MarginRight);

    private double PlotBottom => Math.Max(MarginTop, LayoutHeight - MarginBottom);

    private double PlotWidth => PlotRight - PlotLeft;

    private double PlotHeight => PlotBottom - PlotTop;

    private double BandWidth => Data.Count > 0 ? PlotWidth / Data.Count : 0;

    /// <summary>
    /// How many categories to skip between X axis labels: Recharts' <c>minTickGap</c> behaviour.
    /// Every category is labeled when there are at most eight or the bands are wide enough.
    /// </summary>
    private int LabelStep => Data.Count <= 8
        ? 1
        : Math.Max(1, (int)Math.Ceiling(28 / Math.Max(1, BandWidth)));

    /// <summary>The tooltip slot provided as a child, if any.</summary>
    internal ChartTooltip? TooltipSlot => _tooltipSlot;

    /// <summary>
    /// The tooltip payload of the active category: one row per series that has a value there, with
    /// labels and colors already resolved through the chart config.
    /// </summary>
    internal ChartTooltipPayload? ActivePayload
    {
        get
        {
            if (_activeIndex is not int index || index < 0 || index >= Data.Count)
            {
                return null;
            }

            var datum = Data[index];
            var items = new List<ChartTooltipItem>(Series.Count);
            for (var i = 0; i < Series.Count; i++)
            {
                var series = Series[i];
                if (datum[series.DataKey] is not { } value || !double.IsFinite(value))
                {
                    continue;
                }

                items.Add(new ChartTooltipItem(
                    series.DataKey,
                    LabelFor(series),
                    value,
                    ResolveColor(series, i)));
            }

            return items.Count == 0 ? null : new ChartTooltipPayload(datum.Label, items);
        }
    }

    /// <summary>
    /// The horizontal position of the tooltip cursor as a percentage of the SVG width. Like
    /// Recharts' overlay it stays inside the box: the first/last band would otherwise push half of
    /// the tooltip past the container edge.
    /// </summary>
    internal double ActiveTooltipPercent
    {
        get
        {
            if (_activeIndex is not int index || Data.Count == 0 || LayoutWidth <= 0)
            {
                return 0;
            }

            var percent = BandCenter(index) / LayoutWidth * 100;
            return Math.Clamp(percent, 8, 92);
        }
    }

    /// <summary>The legend rows built from the series and the config labels.</summary>
    internal IReadOnlyList<ChartLegendItem> LegendItems
    {
        get
        {
            var items = new ChartLegendItem[Series.Count];
            for (var i = 0; i < Series.Count; i++)
            {
                var series = Series[i];
                items[i] = new ChartLegendItem(
                    series.DataKey,
                    LabelFor(series),
                    ResolveColor(series, i),
                    Context?.IconFor(series.DataKey));
            }

            return items;
        }
    }

    private IReadOnlyList<BarGeometry> Bars
    {
        get
        {
            if (Data.Count == 0 || _barGroups.Count == 0 || PlotWidth <= 0)
            {
                return Array.Empty<BarGeometry>();
            }

            var bars = new List<BarGeometry>();
            var band = BandWidth;
            var usable = band * 0.8;
            var slot = usable / _barGroups.Count;
            var width = Math.Max(0, slot * 0.9);

            for (var i = 0; i < Data.Count; i++)
            {
                var datum = Data[i];
                var groupLeft = PlotLeft + band * i + (band - usable) / 2;

                for (var groupIndex = 0; groupIndex < _barGroups.Count; groupIndex++)
                {
                    var group = _barGroups[groupIndex];
                    var x = groupLeft + slot * groupIndex + (slot - width) / 2;
                    var cumulative = 0d;

                    for (var segment = 0; segment < group.Count; segment++)
                    {
                        var entry = group[segment];
                        var value = datum[entry.Series.DataKey] ?? 0;
                        if (!double.IsFinite(value) || value < 0)
                        {
                            continue;
                        }

                        var top = Y(cumulative + value);
                        var bottom = Y(cumulative);
                        var radius = segment == group.Count - 1 ? entry.Series.Radius : 0;

                        bars.Add(new BarGeometry(
                            x,
                            top,
                            width,
                            bottom - top,
                            Math.Max(0, Math.Min(radius, width / 2)),
                            ResolveColor(entry.Series, entry.Index)));

                        cumulative += value;
                    }
                }
            }

            return bars;
        }
    }

    private IReadOnlyList<LineGeometry> Lines
    {
        get
        {
            var lines = new List<LineGeometry>();
            if (Data.Count == 0 || PlotWidth <= 0)
            {
                return lines;
            }

            for (var i = 0; i < Series.Count; i++)
            {
                var series = Series[i];
                if (series.Type != ChartSeriesType.Line)
                {
                    continue;
                }

                var dots = new List<(double X, double Y)>();
                for (var index = 0; index < Data.Count; index++)
                {
                    if (Data[index][series.DataKey] is not { } value || !double.IsFinite(value))
                    {
                        continue;
                    }

                    dots.Add((BandCenter(index), Y(value)));
                }

                if (dots.Count == 0)
                {
                    continue;
                }

                var points = string.Join(" ", dots.Select(point => $"{N(point.X)},{N(point.Y)}"));
                lines.Add(new LineGeometry(points, ResolveColor(series, i), dots));
            }

            return lines;
        }
    }

    private IReadOnlyList<AreaGeometry> Areas
    {
        get
        {
            var areas = new List<AreaGeometry>();
            if (Data.Count == 0 || PlotWidth <= 0)
            {
                return areas;
            }

            for (var i = 0; i < Series.Count; i++)
            {
                var series = Series[i];
                if (series.Type != ChartSeriesType.Area)
                {
                    continue;
                }

                var points = new List<(double X, double Y)>();
                for (var index = 0; index < Data.Count; index++)
                {
                    if (Data[index][series.DataKey] is not { } value || !double.IsFinite(value))
                    {
                        continue;
                    }

                    points.Add((BandCenter(index), Y(value)));
                }

                if (points.Count == 0)
                {
                    continue;
                }

                var baseline = Y(0);
                var path = $"M {N(points[0].X)},{N(baseline)} L " +
                           string.Join(" L ", points.Select(point => $"{N(point.X)},{N(point.Y)}")) +
                           $" L {N(points[^1].X)},{N(baseline)} Z";

                areas.Add(new AreaGeometry(path, ResolveColor(series, i)));
            }

            return areas;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        BuildBarGroups();

        var axis = ChartGeometry.BuildAxis(MaxValue());
        _ticks = axis.Ticks;
        _niceMax = axis.NiceMax;

        if (_activeIndex is int active && (active < 0 || active >= Data.Count))
        {
            _activeIndex = null;
        }
    }

    /// <summary>
    /// Called by a <see cref="ChartTooltip"/> child so the chart knows a custom tooltip exists. The
    /// chart owns the tooltip DOM (it has to live inside the relative container, outside the SVG),
    /// so a registration is all the child has to do.
    /// </summary>
    /// <param name="tooltip">The tooltip slot that wants to render.</param>
    internal void RegisterTooltip(ChartTooltip tooltip)
    {
        if (ReferenceEquals(_tooltipSlot, tooltip))
        {
            return;
        }

        _tooltipSlot = tooltip;
        ApplyTooltipDefault(tooltip);
        StateHasChanged();
    }

    /// <summary>Registers a <see cref="ChartLegend"/> supplied as a child of the chart.</summary>
    /// <param name="legend">The legend slot.</param>
    internal void RegisterLegend(ChartLegend legend)
    {
        if (ReferenceEquals(_legendSlot, legend))
        {
            return;
        }

        _legendSlot = legend;
        StateHasChanged();
    }

    /// <summary>True when Recharts would draw its tooltip cursor line for the active category.</summary>
    internal bool ShowCursor => _tooltipSlot?.Cursor ?? true;

    /// <summary>True when a <see cref="ChartLegend"/> child already renders the legend.</summary>
    internal bool HasLegendSlot => _legendSlot is not null;

    IReadOnlyList<ChartLegendItem> IChartSlotOwner.LegendItems => LegendItems;

    void IChartSlotOwner.RegisterTooltip(ChartTooltip tooltip) => RegisterTooltip(tooltip);

    void IChartSlotOwner.RegisterLegend(ChartLegend legend) => RegisterLegend(legend);

    private void ApplyTooltipDefault(ChartTooltip tooltip)
    {
        if (_tooltipDefaultsApplied || tooltip.DefaultIndex is not int index)
        {
            return;
        }

        _tooltipDefaultsApplied = true;
        if (index >= 0 && index < Data.Count)
        {
            _activeIndex = index;
        }
    }

    private void Activate(int index)
    {
        if (_activeIndex == index)
        {
            return;
        }

        _activeIndex = index;
    }

    private void Deactivate() => _activeIndex = null;

    private void BuildBarGroups()
    {
        _barGroups.Clear();
        var stacks = new Dictionary<string, List<BarSeriesEntry>>(StringComparer.Ordinal);

        for (var i = 0; i < Series.Count; i++)
        {
            var series = Series[i];
            if (series.Type != ChartSeriesType.Bar)
            {
                continue;
            }

            var entry = new BarSeriesEntry(series, i);
            if (!string.IsNullOrEmpty(series.StackId))
            {
                if (!stacks.TryGetValue(series.StackId, out var group))
                {
                    group = new List<BarSeriesEntry>();
                    stacks[series.StackId] = group;
                    _barGroups.Add(group);
                }

                group.Add(entry);
            }
            else
            {
                _barGroups.Add(new List<BarSeriesEntry> { entry });
            }
        }
    }

    private double MaxValue()
    {
        if (Data.Count == 0)
        {
            return 0;
        }

        var max = 0d;
        foreach (var datum in Data)
        {
            foreach (var group in _barGroups)
            {
                var stackTotal = 0d;
                foreach (var entry in group)
                {
                    var value = datum[entry.Series.DataKey] ?? 0;
                    if (double.IsFinite(value) && value > 0)
                    {
                        stackTotal += value;
                    }
                }

                if (stackTotal > max)
                {
                    max = stackTotal;
                }
            }

            foreach (var series in Series)
            {
                if (series.Type == ChartSeriesType.Bar)
                {
                    continue;
                }

                var value = datum[series.DataKey] ?? 0;
                if (double.IsFinite(value) && value > max)
                {
                    max = value;
                }
            }
        }

        return max;
    }

    private double BandCenter(int index) => PlotLeft + BandWidth * (index + 0.5);

    private double Y(double value)
    {
        if (PlotHeight <= 0 || _niceMax <= 0)
        {
            return PlotBottom;
        }

        var clamped = value < 0 ? 0 : value > _niceMax ? _niceMax : value;
        return PlotBottom - clamped / _niceMax * PlotHeight;
    }

    private string LabelFor(ChartSeries series) =>
        Context?.LabelFor(series.DataKey, series.Label ?? series.DataKey)
        ?? series.Label
        ?? series.DataKey;

    private string ResolveColor(ChartSeries series, int index) =>
        Context?.ResolveColor(series.Color, series.DataKey, index)
        ?? series.Color
        ?? $"var(--chart-{index % 5 + 1})";

    private static string N(double value) => ChartGeometry.Number(value);

    // Razor reserves the literal <text> tag for inline templates, so SVG text elements cannot be
    // written as markup in a .razor file. Rendering them as MarkupContent keeps the real <text>
    // element (the SVG element is case-sensitive) and the label is HTML-encoded.
    private static MarkupString AxisText(string label, double x, double y, string anchor) =>
        new(
            $"<text x=\"{N(x)}\" y=\"{N(y)}\" text-anchor=\"{anchor}\" class=\"fill-muted-foreground text-[10px]\">" +
            System.Net.WebUtility.HtmlEncode(label) +
            "</text>");

    private readonly record struct BarSeriesEntry(ChartSeries Series, int Index);

    private readonly record struct BarGeometry(
        double X,
        double Y,
        double Width,
        double Height,
        double Radius,
        string Color);

    private sealed record LineGeometry(
        string Points,
        string Color,
        IReadOnlyList<(double X, double Y)> Dots);

    private sealed record AreaGeometry(string Path, string Color);
}
