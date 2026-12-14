using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The port's replacement for a Recharts <c>RadarChart</c> with <c>Radar</c> children: a real polar
/// chart drawn from the same <see cref="ChartDatum"/> and <see cref="ChartSeries"/> models as
/// <see cref="Chart"/>, with a polygonal or circular grid, axis labels, per-angle hover and the
/// shared tooltip.
/// </summary>
/// <remarks>
/// The drawing uses a fixed <c>200 × 200</c> coordinate system that scales to the container, like
/// <see cref="ChartPie"/>. Every series reads its data key from every datum; a missing or
/// non-finite value is treated as zero so the polygon always closes.
/// </remarks>
public partial class ChartRadar : ShadcnPart, IChartSlotOwner
{
    private const double CenterX = 100;
    private const double CenterY = 100;
    private const double Radius = 78;
    private const double LabelRadius = 92;

    private static readonly double[] DefaultGridLevels = [0.25, 0.5, 0.75, 1];

    private int? _activeIndex;
    private int? _defaultIndex;
    private bool _engaged;

    private readonly IndexedHandlers _activateHandlers = new();
    private Action<int>? _activate;

    /// <summary>The hover/focus handlers of the hover circles, one cached delegate per datum.</summary>
    private Action[] ActivateHandlers => _activateHandlers.For(Data.Count, _activate ??= Activate);
    private double _niceMax = 1;
    private ChartTooltip? _tooltipSlot;
    private ChartLegend? _legendSlot;
    private bool _tooltipDefaultsApplied;
    private string[] _bandLabels = Array.Empty<string>();

    /// <summary>The angles of the radar, in order; each datum's label is an axis label.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<ChartDatum> Data { get; set; } = Array.Empty<ChartDatum>();

    /// <summary>One polygon per series, drawn in order.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<ChartSeries> Series { get; set; } = Array.Empty<ChartSeries>();

    /// <summary>Renders the grid and the radial axes; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowGrid { get; set; } = true;

    /// <summary>The shape of the grid rings (Recharts' <c>gridType</c>), polygons by default.</summary>
    [Parameter]
    public ChartRadarGridType GridType { get; set; } = ChartRadarGridType.Polygon;

    /// <summary>Draws the spokes of the grid (Recharts' <c>radialLines</c>), <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowRadialLines { get; set; } = true;

    /// <summary>
    /// The radii of the grid rings in chart units, outermost first. When omitted the four default
    /// levels of <see cref="Radius"/> are used (Recharts' <c>polarRadius</c>).
    /// </summary>
    [Parameter]
    public IReadOnlyList<double>? GridRadii { get; set; }

    /// <summary>The fill of the grid rings (Recharts' <c>className="fill-…"</c>), none by default.</summary>
    [Parameter]
    public string? GridFill { get; set; }

    /// <summary>The opacity of <see cref="GridFill"/>, <c>0.2</c> by default.</summary>
    [Parameter]
    public double GridFillOpacity { get; set; } = 0.2;

    /// <summary>The stroke of the grid, <c>var(--border)</c> at half opacity by default.</summary>
    [Parameter]
    public string? GridStroke { get; set; }

    /// <summary>The stroke width of the grid, <c>1</c> by default.</summary>
    [Parameter]
    public double GridStrokeWidth { get; set; } = 1;

    /// <summary>Renders the category labels around the grid; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowAxisLabels { get; set; } = true;

    /// <summary>
    /// Replaces the built-in axis label with the consumer's SVG markup, like Recharts'
    /// <c>PolarAngleAxis</c> <c>tick</c> render prop.
    /// </summary>
    [Parameter]
    public RenderFragment<ChartRadarAxisLabel>? AxisLabelContent { get; set; }

    /// <summary>Shows the tooltip of the hovered angle; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowTooltip { get; set; } = true;

    /// <summary>Renders the legend below the plot; <see langword="false"/> by default.</summary>
    [Parameter]
    public bool ShowLegend { get; set; }

    /// <summary>
    /// Draws a radius axis with its tick labels (Recharts' <c>PolarRadiusAxis</c>),
    /// <see langword="false"/> by default.
    /// </summary>
    [Parameter]
    public bool ShowRadiusAxis { get; set; }

    /// <summary>The angle of the radius axis, in degrees clockwise from twelve o'clock.</summary>
    [Parameter]
    public double RadiusAxisAngle { get; set; }

    /// <summary>Draws the radius axis line; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool RadiusAxisShowLine { get; set; } = true;

    /// <summary>The stroke of the radius axis, <c>var(--foreground)</c> by default.</summary>
    [Parameter]
    public string? RadiusAxisStroke { get; set; }

    /// <summary>The <c>aria-label</c> of the radar's <c>svg</c> (it always has <c>role="img"</c>).</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// Renders the visually hidden <see cref="ChartDataTable"/> with the angles and series behind
    /// the drawing: the textual equivalent a screen reader reads instead of the SVG;
    /// <see langword="false"/> by default.
    /// </summary>
    [Parameter]
    public bool ShowDataTable { get; set; }

    /// <summary>The config-plus-id context of the surrounding <see cref="ChartContainer"/>.</summary>
    [CascadingParameter]
    private ChartContext? Context { get; set; }

    private string? RootClasses => MergeClass("relative flex h-full w-full flex-col");

    /// <summary>The tooltip slot supplied as a child, if any.</summary>
    internal ChartTooltip? TooltipSlot => _tooltipSlot;

    /// <summary>True when a <see cref="ChartLegend"/> child already renders the legend.</summary>
    internal bool HasLegendSlot => _legendSlot is not null;

    /// <summary>The grid radii, explicit or the default levels of the plot.</summary>
    private IEnumerable<double> GridRingRadii =>
        GridRadii is { Count: > 0 } radii
            ? radii.Where(radius => double.IsFinite(radius) && radius > 0)
            : DefaultGridLevels.Select(level => Radius * level);

    /// <summary>The endpoint of every radial axis.</summary>
    private IEnumerable<ChartGeometry.Point> AxisLines =>
        Data.Select((_, index) => PointAt(index, 1));

    /// <summary>The category labels placed around the grid.</summary>
    private IEnumerable<ChartRadarAxisLabel> AxisLabels
    {
        get
        {
            for (var index = 0; index < Data.Count; index++)
            {
                var point = PointAt(index, LabelRadius / Radius);
                var anchor = point.X < CenterX - 1 ? "end" : point.X > CenterX + 1 ? "start" : "middle";
                yield return new ChartRadarAxisLabel(
                    index,
                    Data[index].Label,
                    Data[index],
                    point.X,
                    point.Y + 3,
                    anchor);
            }
        }
    }

    /// <summary>The polygon of every series, with its resolved label, color and dots.</summary>
    private IEnumerable<SeriesPolygon> SeriesPolygons
    {
        get
        {
            for (var seriesIndex = 0; seriesIndex < Series.Count; seriesIndex++)
            {
                var series = Series[seriesIndex];
                var points = new List<string>(Data.Count);
                var dots = new List<ChartGeometry.Point>();
                for (var index = 0; index < Data.Count; index++)
                {
                    var value = Data[index][series.DataKey] ?? 0;
                    var fraction = double.IsFinite(value) && value > 0
                        ? Math.Min(1, value / _niceMax)
                        : 0;
                    var point = PointAt(index, fraction);
                    points.Add($"{N(point.X)},{N(point.Y)}");
                    dots.Add(point);
                }

                var color = ResolveColor(series, seriesIndex);
                yield return new SeriesPolygon(
                    string.Join(" ", points),
                    series.Fill ?? color,
                    Math.Clamp(series.FillOpacity ?? 0.6, 0, 1),
                    series.Stroke ?? color,
                    double.IsFinite(series.StrokeWidth) && series.StrokeWidth >= 0 ? series.StrokeWidth : 2,
                    series.ShowDots ?? false,
                    series.DotRadius ?? 4,
                    Math.Clamp(double.IsFinite(series.DotFillOpacity) ? series.DotFillOpacity : 1, 0, 1),
                    dots);
            }
        }
    }

    /// <summary>The radius-axis ticks: the same "nice" values as the cartesian Y axis.</summary>
    internal IEnumerable<RadiusTick> RadiusTicks
    {
        get
        {
            var axis = ChartGeometry.BuildAxis(_niceMax);
            foreach (var value in axis.Ticks)
            {
                if (!double.IsFinite(value))
                {
                    continue;
                }

                var fraction = Math.Min(1, value / _niceMax);
                var point = ChartGeometry.Polar(CenterX, CenterY, Radius * fraction, RadiusAxisAngle);
                yield return new RadiusTick(value, point);
            }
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

    IReadOnlyList<ChartLegendItem> IChartSlotOwner.LegendItems => LegendItems;

    /// <summary>
    /// True when the radar has no explicit <see cref="ChartTooltip"/> child: the default content is
    /// rendered unchanged, which keeps the port's original tooltip.
    /// </summary>
    private ChartTooltipEffective Tooltip => TooltipSlot is { } slot
        ? new ChartTooltipEffective(
            slot.Indicator,
            slot.HideLabel,
            slot.HideIndicator,
            slot.LabelFormatter,
            slot.NameKey,
            slot.LabelKey,
            slot.LabelClassName,
            slot.Color,
            slot.Formatter,
            slot.Content)
        : new ChartTooltipEffective(
            ChartTooltipIndicator.Dot,
            false,
            false,
            null,
            null,
            null,
            null,
            null,
            null,
            null);

    /// <summary>
    /// The angle the tooltip describes, or <c>null</c> while the chart is at rest: nothing is shown
    /// before the pointer enters the radar or focus lands on an angle. The
    /// <see cref="ChartTooltip.DefaultIndex"/> only decides which angle an engaged chart shows until
    /// the pointer picks one.
    /// </summary>
    private int? ShownIndex => _engaged ? _activeIndex ?? _defaultIndex : null;

    /// <summary>
    /// The text of the polite live region: the angle the tooltip describes, empty while the radar is
    /// at rest.
    /// </summary>
    internal string StatusText => ShowTooltip && ShownIndex is int index ? BandLabel(index) ?? string.Empty : string.Empty;

    /// <summary>The tooltip payload of the active angle: one row per series for that datum.</summary>
    internal ChartTooltipPayload? ActivePayload
    {
        get
        {
            if (ShownIndex is not int index || index < 0 || index >= Data.Count)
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

                items.Add(new ChartTooltipItem(series.DataKey, LabelFor(series), value, ResolveColor(series, i)));
            }

            return items.Count == 0 ? null : new ChartTooltipPayload(datum.Label, items);
        }
    }

    /// <summary>The tooltip position over the active angle, in percentages of the square box.</summary>
    internal string? TooltipStyle
    {
        get
        {
            if (ShownIndex is not int index || index < 0 || index >= Data.Count)
            {
                return null;
            }

            var point = PointAt(index, 1);
            var left = point.X / (CenterX * 2) * 100;
            var top = point.Y / (CenterY * 2) * 100;
            return $"--chart-tooltip-left: {ChartGeometry.Number(left)}%; " +
                   $"left: {ChartGeometry.Number(left)}%; top: {ChartGeometry.Number(top)}%; " +
                   "transform: translate(-50%, -50%)";
        }
    }

    /// <summary>Registers the custom tooltip slot rendered as a child of the radar.</summary>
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

    /// <summary>Registers a <see cref="ChartLegend"/> supplied as a child of the radar.</summary>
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
            _defaultIndex = index;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var max = 0d;
        foreach (var datum in Data)
        {
            foreach (var series in Series)
            {
                var value = datum[series.DataKey] ?? 0;
                if (double.IsFinite(value) && value > max)
                {
                    max = value;
                }
            }
        }

        _niceMax = ChartGeometry.BuildAxis(max).NiceMax;
        BuildBandLabels();
        if (_activeIndex is int active && (active < 0 || active >= Data.Count))
        {
            _activeIndex = null;
        }

        if (_defaultIndex is int fallback && (fallback < 0 || fallback >= Data.Count))
        {
            _defaultIndex = null;
        }
    }

    /// <summary>The pointer entered the radar: the tooltip may now show (at the default angle first).</summary>
    private void Engage() => _engaged = true;

    private void Activate(int index)
    {
        if (_engaged && _activeIndex == index)
        {
            return;
        }

        _engaged = true;
        _activeIndex = index;
    }

    /// <summary>The pointer left an angle (still over the radar): fall back to the default angle.</summary>
    private void DeactivateBand() => _activeIndex = null;

    /// <summary>The pointer left the radar or focus left it: nothing is shown at rest.</summary>
    private void Deactivate()
    {
        _engaged = false;
        _activeIndex = null;
    }

    private string GridPoints(double radius) =>
        string.Join(" ", Enumerable.Range(0, Data.Count).Select(index =>
        {
            var point = ChartGeometry.Polar(CenterX, CenterY, radius, Angle(index));
            return $"{N(point.X)},{N(point.Y)}";
        }));

    private ChartGeometry.Point PointAt(int index, double fraction) =>
        ChartGeometry.Polar(CenterX, CenterY, Radius * fraction, Angle(index));

    /// <summary>
    /// The transparent hit sector of one radar category: the whole wedge from the center to the
    /// outer ring. Recharts activates a radar category from the pointer's angle, so a tooltip is
    /// available anywhere in the chart; a small circle at the outer tip (the previous hit target)
    /// missed most of the surface.
    /// </summary>
    private string HoverSector(int index)
    {
        if (Data.Count == 0)
        {
            return string.Empty;
        }

        var step = 360d / Data.Count;
        if (!double.IsFinite(step) || step <= 0)
        {
            return string.Empty;
        }

        // Radar angles run clockwise from twelve o'clock; the sector helper uses Recharts'
        // counter-clockwise-from-three-o'clock convention.
        var start = 90 - Angle(index) - (step / 2);
        return ChartGeometry.Sector(CenterX, CenterY, Radius, 0, start, step);
    }

    private double Angle(int index) => Data.Count == 0 ? 0 : index * 360d / Data.Count;

    /// <summary>
    /// Rebuilds the accessible name of every hover sector. The sectors are focusable, so each one is
    /// announced on its own: the angle followed by the formatted value of every series that has a
    /// value there.
    /// </summary>
    private void BuildBandLabels()
    {
        if (_bandLabels.Length != Data.Count)
        {
            _bandLabels = new string[Data.Count];
        }

        for (var index = 0; index < Data.Count; index++)
        {
            _bandLabels[index] = BuildBandLabel(Data[index]);
        }
    }

    /// <summary>The accessible name of one angle, for example <c>"January: Sales 186, Revenue 80"</c>.</summary>
    private string BuildBandLabel(ChartDatum datum)
    {
        var values = new List<string>(Series.Count);
        foreach (var series in Series)
        {
            if (datum[series.DataKey] is { } value && double.IsFinite(value))
            {
                values.Add(ShadcnLocalizer.Format("{0} {1}", LabelFor(series), ChartText.FormatValue(value)));
            }
        }

        return values.Count == 0
            ? datum.Label
            : ShadcnLocalizer.Format("{0}: {1}", datum.Label, string.Join(", ", values));
    }

    /// <summary>The accessible name of the angle at <paramref name="index"/>, or <see langword="null"/>.</summary>
    private string? BandLabel(int index) =>
        index >= 0 && index < _bandLabels.Length ? _bandLabels[index] : null;

    private string LabelFor(ChartSeries series) =>
        Context?.LabelFor(series.DataKey, series.Label ?? series.DataKey)
        ?? series.Label
        ?? series.DataKey;

    private string ResolveColor(ChartSeries series, int index) =>
        Context?.ResolveColor(series.Color, series.DataKey, index)
        ?? series.Color
        ?? $"var(--chart-{index % 5 + 1})";

    private static MarkupString DefaultAxisLabelMarkup(ChartRadarAxisLabel label) =>
        new(
            $"<text data-slot=\"chart-radar-label\" x=\"{N(label.X)}\" y=\"{N(label.Y)}\" " +
            $"text-anchor=\"{label.TextAnchor}\" class=\"fill-muted-foreground text-[10px]\">" +
            System.Net.WebUtility.HtmlEncode(label.Label) +
            "</text>");

    /// <summary>The SVG <c>text</c> of a radius-axis tick, built as markup because Razor reserves the tag.</summary>
    internal static MarkupString RadiusTickMarkup(RadiusTick tick) =>
        new(
            $"<text data-slot=\"chart-radar-radius-tick\" x=\"{N(tick.Point.X)}\" y=\"{N(tick.Point.Y)}\" " +
            "text-anchor=\"middle\" dominant-baseline=\"middle\" font-size=\"10\" " +
            "class=\"fill-muted-foreground\">" + ChartGeometry.TickLabel(tick.Value) + "</text>");

    internal static string N(double value) => ChartGeometry.Number(value);

    private sealed record SeriesPolygon(
        string Points,
        string Fill,
        double FillOpacity,
        string Stroke,
        double StrokeWidth,
        bool ShowDots,
        double DotRadius,
        double DotFillOpacity,
        IReadOnlyList<ChartGeometry.Point> Dots);

    /// <summary>One radius-axis tick: its value and the point on the axis.</summary>
    internal sealed record RadiusTick(double Value, ChartGeometry.Point Point);

    /// <summary>The resolved tooltip configuration of the radar.</summary>
    internal sealed record ChartTooltipEffective(
        ChartTooltipIndicator Indicator,
        bool HideLabel,
        bool HideIndicator,
        Func<string, string>? LabelFormatter,
        string? NameKey,
        string? LabelKey,
        string? LabelClassName,
        string? Color,
        RenderFragment<ChartTooltipItem>? Formatter,
        RenderFragment<ChartTooltipPayload>? Content);
}
