using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The port's replacement for a Recharts chart (<c>BarChart</c>/<c>LineChart</c>/<c>AreaChart</c>):
/// a real, static SVG chart with a band scale for categories, a nice linear value scale, grouped and
/// stacked bars, lines, stacked areas, a hover band per category, and a tooltip/legend host.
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
public partial class Chart : IChartSlotOwner, IAsyncDisposable
{
    private const double DefaultMarginLeft = 36;
    private const double DefaultMarginRight = 8;
    private const double DefaultMarginTop = 8;
    private const double DefaultMarginBottom = 24;

    /// <summary>Razor-class-library asset path of the pointer/tooltip placement script.</summary>
    private const string TooltipModulePath = "./_content/DB.Blazor.ShadcnUI/dp-chart.js";

    private readonly List<List<BarSeriesEntry>> _barGroups = new();
    private IReadOnlyList<double> _ticks = new double[] { 0, 1 };
    private double _niceMin;
    private double _niceMax = 1;
    private int? _activeIndex;
    private int? _defaultIndex;
    private bool _engaged;
    private ChartTooltip? _tooltipSlot;
    private ChartLegend? _legendSlot;
    private bool _tooltipDefaultsApplied;

    private ElementReference _root;
    private IJSObjectReference? _module;
    private bool _tooltipBound;
    private bool _disposed;

    /// <summary>Injected JS runtime, used to follow the pointer with the HTML tooltip.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    // Geometry memo: the SVG paths are rebuilt from Data/Series and the container size only. A
    // hover/focus re-render changes nothing but _activeIndex, so without the memo every pointer
    // move re-generated every bar/line/area path (thousands of strings for a dense chart).
    private IReadOnlyList<GradientGeometry>? _gradients;
    private IReadOnlyList<BarGeometry>? _bars;
    private IReadOnlyList<LineGeometry>? _lines;
    private IReadOnlyList<AreaGeometry>? _areas;

    private readonly IndexedHandlers _activateHandlers = new();
    private Action<int>? _activate;
    private string[] _bandLabels = Array.Empty<string>();
    private string? _derivedLabel;

    /// <summary>The hover/focus handlers of the cursor bands, one cached delegate per datum.</summary>
    private Action[] ActivateHandlers => _activateHandlers.For(Data.Count, _activate ??= Activate);

    /// <summary>
    /// The categories, in band order. A datum's <see cref="ChartDatum.Label"/> becomes an X axis
    /// tick and the tooltip header.
    /// </summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<ChartDatum> Data { get; set; } = Array.Empty<ChartDatum>();

    /// <summary>
    /// The series drawn on top of one another. Bars with the same <see cref="ChartSeries.StackId"/>
    /// share a slot in the category band and stack; areas with the same stack id stack their fills;
    /// every other series is grouped side by side.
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

    /// <summary>Renders the category labels below (or left of) the plot; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowXAxis { get; set; } = true;

    /// <summary>Renders the numeric (or category) tick labels left of the plot; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowYAxis { get; set; } = true;

    /// <summary>Renders the horizontal grid lines; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowGrid { get; set; } = true;

    /// <summary>
    /// Renders the vertical grid lines (Recharts' <c>&lt;CartesianGrid horizontal={false} /&gt;</c>);
    /// <see langword="false"/> by default.
    /// </summary>
    [Parameter]
    public bool ShowGridVertical { get; set; }

    /// <summary>
    /// Renders the tooltip (the built-in <see cref="ChartTooltipContent"/> or the optional
    /// <see cref="ChartTooltip"/> child); <see langword="true"/> by default.
    /// </summary>
    [Parameter]
    public bool ShowTooltip { get; set; } = true;

    /// <summary>Renders the legend below the plot; <see langword="false"/> by default.</summary>
    [Parameter]
    public bool ShowLegend { get; set; }

    /// <summary>
    /// The <c>aria-label</c> of the chart's <c>svg</c> (it always has <c>role="img"</c>). When it
    /// is set it wins over <see cref="Title"/>; when it is missing the image is named by
    /// <see cref="Title"/> or, if that is missing too, by the <see cref="Series"/> labels, so the
    /// image is never unnamed.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// The chart's title, rendered as the SVG <c>title</c> element. Without an explicit
    /// <see cref="AriaLabel"/> the image is named by it through <c>aria-labelledby</c>.
    /// </summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>
    /// A longer description of the chart, rendered as the SVG <c>desc</c> element and wired to the
    /// image through <c>aria-describedby</c>.
    /// </summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>
    /// Renders the visually hidden <see cref="ChartDataTable"/> with the data behind the drawing:
    /// the textual equivalent a screen reader reads instead of the SVG; <see langword="false"/> by
    /// default.
    /// </summary>
    [Parameter]
    public bool ShowDataTable { get; set; }

    /// <summary>
    /// Recharts' <c>layout</c>: categories along X (the default) or along Y for a horizontal bar
    /// chart (<c>layout="vertical"</c>).
    /// </summary>
    [Parameter]
    public ChartLayout Layout { get; set; } = ChartLayout.Horizontal;

    /// <summary>Recharts' <c>stackOffset</c>: absolute stacking (the default) or <c>expand</c>.</summary>
    [Parameter]
    public ChartStackOffset StackOffset { get; set; } = ChartStackOffset.None;

    /// <summary>Recharts' <c>tickCount</c> of the value axis; <see langword="null"/> uses four intervals.</summary>
    [Parameter]
    public int? YAxisTickCount { get; set; }

    /// <summary>Formats each X axis category before it is rendered (Recharts' <c>tickFormatter</c>).</summary>
    [Parameter]
    public Func<string, string>? XAxisTickFormatter { get; set; }

    /// <summary>Formats each Y axis category before it is rendered (Recharts' <c>tickFormatter</c>).</summary>
    [Parameter]
    public Func<string, string>? YAxisTickFormatter { get; set; }

    /// <summary>
    /// Recharts' <c>minTickGap</c>: the minimum gap in pixels before category labels are skipped;
    /// <c>28</c> by default.
    /// </summary>
    [Parameter]
    public double XAxisMinTickGap { get; set; } = 28;

    /// <summary>The left margin of the plot; <see langword="null"/> uses the engine default (<c>36</c>).</summary>
    [Parameter]
    public double? MarginLeft { get; set; }

    /// <summary>The right margin of the plot; <see langword="null"/> uses the engine default (<c>8</c>).</summary>
    [Parameter]
    public double? MarginRight { get; set; }

    /// <summary>The top margin of the plot; <see langword="null"/> uses the engine default (<c>8</c>).</summary>
    [Parameter]
    public double? MarginTop { get; set; }

    /// <summary>The bottom margin of the plot; <see langword="null"/> uses the engine default (<c>24</c>).</summary>
    [Parameter]
    public double? MarginBottom { get; set; }

    /// <summary>
    /// Optional slots rendered inside the chart: a <see cref="ChartTooltip"/> configures the
    /// tooltip (and may replace its content), a <see cref="ChartLegend"/> the legend.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The config-plus-id context of the surrounding <see cref="ChartContainer"/>.</summary>
    [CascadingParameter]
    private ChartContext? Context { get; set; }

    private string? RootClasses => MergeClass("relative flex h-full w-full flex-col");

    /// <summary>The generated-id prefix of the <c>title</c>/<c>desc</c> ids.</summary>
    protected override string SlotName => "chart";

    /// <summary>The id of the SVG <c>title</c>, the label of <see cref="Title"/>.</summary>
    private string TitleId => $"{ElementId}-title";

    /// <summary>The id of the SVG <c>desc</c>, the description of <see cref="Description"/>.</summary>
    private string DescriptionId => $"{ElementId}-desc";

    /// <summary>The title actually rendered; blank text counts as missing.</summary>
    private string? TitleText => string.IsNullOrWhiteSpace(Title) ? null : Title;

    /// <summary>The description actually rendered; blank text counts as missing.</summary>
    private string? DescriptionText => string.IsNullOrWhiteSpace(Description) ? null : Description;

    /// <summary>
    /// The <c>aria-label</c> of the image: the explicit <see cref="AriaLabel"/>, then the name
    /// derived from the series labels (<see cref="Title"/> names the image through
    /// <c>aria-labelledby</c> instead).
    /// </summary>
    private string? AccessibleLabel => !string.IsNullOrWhiteSpace(AriaLabel)
        ? AriaLabel
        : TitleText is null ? DerivedLabel : null;

    /// <summary>The <c>aria-labelledby</c> of the image, used while <see cref="Title"/> names it.</summary>
    private string? LabelledBy =>
        string.IsNullOrWhiteSpace(AriaLabel) && TitleText is not null ? TitleId : null;

    /// <summary>The <c>aria-describedby</c> of the image, wired to the SVG <c>desc</c>.</summary>
    private string? DescribedBy => DescriptionText is null ? null : DescriptionId;

    /// <summary>The fallback name of the image, built once per parameter set from the series labels.</summary>
    private string DerivedLabel => _derivedLabel ??= ChartText.DerivedName(Series.Select(LabelFor));

    /// <summary>
    /// The text of the polite live region: the label of the category the tooltip and the cursor
    /// describe, empty while the chart is at rest.
    /// </summary>
    private string StatusText => ShowTooltip ? BandLabel(ShownIndex) ?? string.Empty : string.Empty;

    /// <summary>
    /// The drawing width: the container's measured box when it has one, otherwise the static
    /// coordinate system. Recharts measures its parent the same way through
    /// <c>ResponsiveContainer</c>.
    /// </summary>
    private double LayoutWidth => Context?.Size is { Width: > 0 } size ? size.Width : Width;

    /// <summary>The drawing height: measured, aspect-derived, or <see cref="Height"/>.</summary>
    private double LayoutHeight => Context?.Size is { Height: > 0 } size ? size.Height : Height;

    private string ViewBox => ComputeViewBox();

    private double PlotLeft => Math.Max(0, MarginLeft ?? DefaultMarginLeft);

    private double PlotTop => Math.Max(0, MarginTop ?? DefaultMarginTop);

    private double PlotRight => Math.Max(PlotLeft, LayoutWidth - (MarginRight ?? DefaultMarginRight));

    private double PlotBottom => Math.Max(PlotTop, LayoutHeight - (MarginBottom ?? DefaultMarginBottom));

    private double PlotWidth => PlotRight - PlotLeft;

    private double PlotHeight => PlotBottom - PlotTop;

    private double BandWidth => Data.Count > 0 ? PlotWidth / Data.Count : 0;

    private double BandHeight => Data.Count > 0 ? PlotHeight / Data.Count : 0;

    /// <summary>
    /// How many categories to skip between X axis labels: Recharts' <c>minTickGap</c> behaviour.
    /// Every category is labeled when there are at most eight or the bands are wide enough.
    /// </summary>
    private int LabelStep => Data.Count <= 8
        ? 1
        : Math.Max(1, (int)Math.Ceiling(XAxisMinTickGap / Math.Max(1, BandWidth)));

    /// <summary>The tooltip slot provided as a child, if any.</summary>
    internal ChartTooltip? TooltipSlot => _tooltipSlot;

    /// <summary>
    /// The category the tooltip and the cursor describe, or <c>null</c> while the chart is at rest.
    /// Nothing is drawn before the pointer enters the chart or focus lands on a band: the
    /// <see cref="ChartTooltip.DefaultIndex"/> only decides which band an engaged chart shows until
    /// the pointer picks one (Recharts' <c>defaultIndex</c> without an always-on box).
    /// </summary>
    internal int? ShownIndex => _engaged ? _activeIndex ?? _defaultIndex : null;

    /// <summary>
    /// The tooltip payload of the active category: one row per series that has a value there, with
    /// labels and colors already resolved through the chart config.
    /// </summary>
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

                var color = series.ColorKey is { Length: > 0 } colorKey
                    && datum.Text(colorKey) is { Length: > 0 } datumColor
                        ? datumColor
                        : ResolveColor(series, i);

                items.Add(new ChartTooltipItem(
                    series.DataKey,
                    LabelFor(series),
                    value,
                    color,
                    datum,
                    i));
            }

            return items.Count == 0 ? null : new ChartTooltipPayload(datum.Label, items);
        }
    }

    /// <summary>
    /// The horizontal position of the tooltip cursor as a percentage of the SVG width. Like
    /// Recharts' overlay it stays inside the box: the first/last band would otherwise push half of
    /// the tooltip past the container edge. A horizontal bar chart has no horizontal category
    /// position, so the tooltip sits centered.
    /// </summary>
    internal double ActiveTooltipPercent
    {
        get
        {
            if (Layout == ChartLayout.Vertical)
            {
                return 50;
            }

            if (ShownIndex is not int index || Data.Count == 0 || LayoutWidth <= 0)
            {
                return 0;
            }

            var percent = BandCenter(index) / LayoutWidth * 100;
            return percent;
        }
    }

    /// <summary>
    /// The vertical position of the tooltip for a horizontal bar chart: the center of the active
    /// category's band, as a percentage of the drawing height. A vertical-layout chart has no
    /// horizontal category position, so the tooltip follows the hovered row instead of sitting at
    /// the top of the chart.
    /// </summary>
    internal double ActiveTooltipTopPercent
    {
        get
        {
            if (Layout != ChartLayout.Vertical
                || ShownIndex is not int index
                || Data.Count == 0
                || LayoutHeight <= 0)
            {
                return 0;
            }

            var percent = BandCenter(index) / LayoutHeight * 100;
            return percent;
        }
    }

    /// <summary>
    /// The CSS of the HTML layer that hosts the tooltip: the same aspect ratio as the SVG viewBox,
    /// the height of the SVG's content box, and the plot rectangle as percentages of that layer.
    /// The SVG is letterboxed horizontally when the legend shortens it, and percentage coordinates
    /// inside this layer match the drawing. dp-chart.js uses the plot rectangle to flip the tooltip
    /// around the pointer like Recharts does.
    /// </summary>
    internal string TooltipLayerStyle
    {
        get
        {
            var width = LayoutWidth > 0 ? LayoutWidth : 1;
            var height = LayoutHeight > 0 ? LayoutHeight : 1;
            return $"aspect-ratio: {N(width)} / {N(height)}; " +
                   $"--chart-plot-left: {N(PlotLeft / width * 100)}%; " +
                   $"--chart-plot-top: {N(PlotTop / height * 100)}%; " +
                   $"--chart-plot-right: {N(PlotRight / width * 100)}%; " +
                   $"--chart-plot-bottom: {N(PlotBottom / height * 100)}%";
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

    /// <summary>The hover cursor line; horizontal for a bar chart whose categories run down Y.</summary>
    private bool CursorIsVertical => Layout == ChartLayout.Horizontal;

    private IReadOnlyList<GradientGeometry> Gradients
    {
        get
        {
            if (_gradients is not null)
            {
                return _gradients;
            }

            var gradients = new List<GradientGeometry>();
            foreach (var series in Series)
            {
                if (series.Gradient is { Stops.Count: > 0 } gradient)
                {
                    gradients.Add(new GradientGeometry(GradientId(gradient), gradient.Stops));
                }
            }

            return _gradients = gradients;
        }
    }

    private IReadOnlyList<BarGeometry> Bars
    {
        get
        {
            if (_bars is not null)
            {
                return _bars;
            }

            if (Data.Count == 0 || _barGroups.Count == 0 || PlotWidth <= 0 || PlotHeight <= 0)
            {
                return _bars = Array.Empty<BarGeometry>();
            }

            return _bars = Layout == ChartLayout.Vertical ? VerticalBars() : HorizontalBars();
        }
    }

    private IReadOnlyList<LineGeometry> Lines
    {
        get
        {
            if (_lines is not null)
            {
                return _lines;
            }

            var lines = new List<LineGeometry>();
            if (Data.Count == 0 || PlotWidth <= 0)
            {
                return _lines = lines;
            }

            for (var i = 0; i < Series.Count; i++)
            {
                var series = Series[i];
                if (series.Type != ChartSeriesType.Line)
                {
                    continue;
                }

                var dots = new List<LineDot>();
                for (var index = 0; index < Data.Count; index++)
                {
                    if (Data[index][series.DataKey] is not { } value || !double.IsFinite(value))
                    {
                        continue;
                    }

                    dots.Add(new LineDot(BandCenter(index), Y(value), Data[index], index, value));
                }

                if (dots.Count == 0)
                {
                    continue;
                }

                var points = string.Join(" ", dots.Select(dot => $"{N(dot.X)},{N(dot.Y)}"));
                var curved = series.Curve != ChartCurveType.Linear && dots.Count > 1;
                var path = curved
                    ? CurvePath(dots.Select(dot => new Point(dot.X, dot.Y)).ToArray(), series.Curve)
                    : points;

                lines.Add(new LineGeometry(
                    points,
                    path,
                    curved,
                    ResolveColor(series, i),
                    dots,
                    series));
            }

            return _lines = lines;
        }
    }

    private IReadOnlyList<AreaGeometry> Areas
    {
        get
        {
            if (_areas is not null)
            {
                return _areas;
            }

            var areas = new List<AreaGeometry>();
            if (Data.Count == 0 || PlotWidth <= 0)
            {
                return _areas = areas;
            }

            var areaSeries = new List<AreaSeriesEntry>();
            for (var i = 0; i < Series.Count; i++)
            {
                if (Series[i].Type == ChartSeriesType.Area)
                {
                    areaSeries.Add(new AreaSeriesEntry(Series[i], i));
                }
            }

            if (areaSeries.Count == 0)
            {
                return _areas = areas;
            }

            var totals = StackOffset == ChartStackOffset.Expand
                ? AreaStackTotals(areaSeries)
                : new Dictionary<string, double[]>(StringComparer.Ordinal);
            var cursors = new Dictionary<string, double[]>(StringComparer.Ordinal);

            foreach (var entry in areaSeries)
            {
                var series = entry.Series;
                var stackId = series.StackId ?? string.Empty;
                var stacked = stackId.Length > 0;
                double[]? cursor = null;
                if (stacked)
                {
                    if (!cursors.TryGetValue(stackId, out cursor))
                    {
                        cursor = new double[Data.Count];
                        cursors[stackId] = cursor;
                    }
                }

                var tops = new List<Point>(Data.Count);
                var bases = new List<Point>(Data.Count);
                for (var index = 0; index < Data.Count; index++)
                {
                    var value = Data[index][series.DataKey] ?? 0;
                    if (!double.IsFinite(value))
                    {
                        value = 0;
                    }

                    var rawBase = cursor?[index] ?? 0;
                    var rawTop = rawBase + value;
                    if (cursor is not null)
                    {
                        cursor[index] = rawTop;
                    }

                    var divisor = 1d;
                    if (StackOffset == ChartStackOffset.Expand
                        && stacked
                        && totals.TryGetValue(stackId, out var stackTotals)
                        && stackTotals[index] > 0)
                    {
                        divisor = stackTotals[index];
                    }

                    tops.Add(new Point(BandCenter(index), Y(rawTop / divisor)));
                    bases.Add(new Point(BandCenter(index), Y(rawBase / divisor)));
                }

                var path = AreaPath(tops, bases, series.Curve);
                if (path.Length == 0)
                {
                    continue;
                }

                var stroke = ResolveColor(series, entry.Index);
                var fill = series.Gradient is { } gradient
                    ? $"url(#{GradientId(gradient)})"
                    : stroke;
                var opacity = series.FillOpacity ?? (series.Gradient is null ? 0.2 : 1);

                areas.Add(new AreaGeometry(path, fill, stroke, opacity, series.StrokeWidth));
            }

            return _areas = areas;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // New parameters or a new container size invalidate the memoized SVG geometry; a hover
        // (StateHasChanged only) does not.
        InvalidateGeometry();

        BuildBarGroups();
        _derivedLabel = null;
        BuildBandLabels();

        var (min, max) = ValueRange();
        if (StackOffset == ChartStackOffset.Expand && Series.Any(series => series.Type == ChartSeriesType.Area))
        {
            min = 0;
            max = 1;
        }

        var axis = BuildValueAxis(min, max);
        _ticks = axis.Ticks;
        _niceMin = axis.Min;
        _niceMax = axis.Max;

        if (_activeIndex is int active && (active < 0 || active >= Data.Count))
        {
            _activeIndex = null;
        }

        if (_defaultIndex is int fallback && (fallback < 0 || fallback >= Data.Count))
        {
            _defaultIndex = null;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (firstRender)
        {
            await TryLoadDataAsync();
        }

        if (!firstRender)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, TooltipModulePath);
            if (_module is null)
            {
                // A hand-written JS runtime mock can answer the import with null: the tooltip then
                // keeps its markup-only fallback instead of following the pointer.
                return;
            }

            await ShadcnJs.InvokeVoidAsync(_module, "bindChartTooltip", _root);
            _tooltipBound = true;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // Prerender or a disconnected circuit: the tooltip markup still renders.
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_tooltipBound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "unbindChartTooltip", _root);
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        GC.SuppressFinalize(this);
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
            _defaultIndex = index;
        }
    }

    /// <summary>The pointer entered the chart: the tooltip may now show (at the default band first).</summary>
    private void Engage() => _engaged = true;

    /// <summary>A band is hovered or focused: it becomes the shown category.</summary>
    private void Activate(int index)
    {
        if (_engaged && _activeIndex == index)
        {
            return;
        }

        _engaged = true;
        _activeIndex = index;
    }

    /// <summary>The pointer left a band (still over the chart): fall back to the default band.</summary>
    private void DeactivateBand() => _activeIndex = null;

    /// <summary>The pointer left the chart or focus left it: nothing is shown at rest.</summary>
    private void Deactivate()
    {
        _engaged = false;
        _activeIndex = null;
    }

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

    /// <summary>
    /// Recharts' default bar layout: a 10 % category gap on both sides of the group, a four-pixel
    /// gap between the bars of one category, and the remainder split evenly between the stacks.
    /// </summary>
    private static (double Offset, double Size, double Gap) BarLayout(double bandSize, int barCount)
    {
        if (barCount <= 0 || !double.IsFinite(bandSize) || bandSize <= 0)
        {
            return (0, 0, 0);
        }

        var gap = 4d;
        var offset = bandSize * 0.1;
        if (bandSize - (2 * offset) - ((barCount - 1) * gap) <= 0)
        {
            gap = 0;
        }

        var originalSize = (bandSize - (2 * offset) - ((barCount - 1) * gap)) / barCount;
        var size = originalSize > 1
            ? Math.Round(originalSize, MidpointRounding.AwayFromZero)
            : originalSize;
        return (offset, Math.Max(0, size), gap);
    }

    private IReadOnlyList<BarGeometry> HorizontalBars()
    {
        var bars = new List<BarGeometry>();
        var band = BandWidth;
        var (offset, width, gap) = BarLayout(band, _barGroups.Count);

        for (var i = 0; i < Data.Count; i++)
        {
            var datum = Data[i];
            var groupLeft = PlotLeft + (band * i) + offset;

            for (var groupIndex = 0; groupIndex < _barGroups.Count; groupIndex++)
            {
                var group = _barGroups[groupIndex];
                var x = groupLeft + ((width + gap) * groupIndex);
                var positive = 0d;
                var negative = 0d;

                for (var segment = 0; segment < group.Count; segment++)
                {
                    var entry = group[segment];
                    var value = datum[entry.Series.DataKey] ?? 0;
                    if (!double.IsFinite(value) || value == 0)
                    {
                        continue;
                    }

                    double top;
                    double bottom;
                    if (value > 0)
                    {
                        top = Y(positive + value);
                        bottom = Y(positive);
                        positive += value;
                    }
                    else
                    {
                        top = Y(negative);
                        bottom = Y(negative + value);
                        negative += value;
                    }

                    var radius = segment == group.Count - 1 ? entry.Series.Radius : 0;
                    bars.Add(new BarGeometry(
                        x,
                        top,
                        width,
                        bottom - top,
                        Math.Max(0, Math.Min(radius, width / 2)),
                        ResolveBarColor(entry.Series, entry.Index, datum),
                        entry.Series,
                        datum,
                        i,
                        value,
                        entry.Series.Corners,
                        Horizontal: false));
                }
            }
        }

        return bars;
    }

    private IReadOnlyList<BarGeometry> VerticalBars()
    {
        var bars = new List<BarGeometry>();
        var band = BandHeight;
        var (offset, height, gap) = BarLayout(band, _barGroups.Count);

        for (var i = 0; i < Data.Count; i++)
        {
            var datum = Data[i];
            var groupTop = PlotTop + (band * i) + offset;

            for (var groupIndex = 0; groupIndex < _barGroups.Count; groupIndex++)
            {
                var group = _barGroups[groupIndex];
                var y = groupTop + ((height + gap) * groupIndex);
                var positive = 0d;
                var negative = 0d;

                for (var segment = 0; segment < group.Count; segment++)
                {
                    var entry = group[segment];
                    var value = datum[entry.Series.DataKey] ?? 0;
                    if (!double.IsFinite(value) || value == 0)
                    {
                        continue;
                    }

                    double left;
                    double right;
                    if (value > 0)
                    {
                        left = X(positive);
                        right = X(positive + value);
                        positive += value;
                    }
                    else
                    {
                        left = X(negative + value);
                        right = X(negative);
                        negative += value;
                    }

                    var radius = segment == group.Count - 1 ? entry.Series.Radius : 0;
                    bars.Add(new BarGeometry(
                        left,
                        y,
                        Math.Max(0, right - left),
                        height,
                        Math.Max(0, Math.Min(radius, height / 2)),
                        ResolveBarColor(entry.Series, entry.Index, datum),
                        entry.Series,
                        datum,
                        i,
                        value,
                        entry.Series.Corners,
                        Horizontal: true));
                }
            }
        }

        return bars;
    }

    private (double Min, double Max) ValueRange()
    {
        if (Data.Count == 0)
        {
            return (0, 0);
        }

        var min = 0d;
        var max = 0d;

        foreach (var datum in Data)
        {
            foreach (var group in _barGroups)
            {
                var positive = 0d;
                var negative = 0d;
                foreach (var entry in group)
                {
                    var value = datum[entry.Series.DataKey] ?? 0;
                    if (!double.IsFinite(value))
                    {
                        continue;
                    }

                    if (value > 0)
                    {
                        positive += value;
                    }
                    else
                    {
                        negative += value;
                    }
                }

                if (positive > max)
                {
                    max = positive;
                }

                if (negative < min)
                {
                    min = negative;
                }
            }

            foreach (var series in Series)
            {
                if (series.Type == ChartSeriesType.Bar)
                {
                    continue;
                }

                var value = datum[series.DataKey] ?? 0;
                if (!double.IsFinite(value))
                {
                    continue;
                }

                if (value > max)
                {
                    max = value;
                }

                if (value < min)
                {
                    min = value;
                }

                foreach (var extraKey in ExtraValueKeys(series))
                {
                    if (extraKey is { Length: > 0 } && datum[extraKey] is { } extra && double.IsFinite(extra))
                    {
                        if (extra > max)
                        {
                            max = extra;
                        }

                        if (extra < min)
                        {
                            min = extra;
                        }
                    }
                }
            }
        }

        // Waterfall bars reach a running total, so the axis has to fit the cumulative values too.
        foreach (var series in Series.Where(series => series.Type == ChartSeriesType.Waterfall))
        {
            var running = 0d;
            foreach (var datum in Data)
            {
                var value = datum[series.DataKey] ?? 0;
                if (!double.IsFinite(value))
                {
                    continue;
                }

                running += value;
                if (running > max)
                {
                    max = running;
                }

                if (running < min)
                {
                    min = running;
                }
            }
        }

        // Stacked areas add up: their total is the value the axis has to fit.
        foreach (var stackId in Series
                     .Where(series => series.Type == ChartSeriesType.Area && !string.IsNullOrEmpty(series.StackId))
                     .Select(series => series.StackId!)
                     .Distinct(StringComparer.Ordinal))
        {
            var members = Series
                .Where(series => series.Type == ChartSeriesType.Area && string.Equals(series.StackId, stackId, StringComparison.Ordinal))
                .ToArray();
            foreach (var datum in Data)
            {
                var total = members.Sum(series => datum[series.DataKey] is { } value && double.IsFinite(value) ? Math.Max(0, value) : 0);
                if (total > max)
                {
                    max = total;
                }
            }
        }

        return (min, max);
    }

    private Dictionary<string, double[]> AreaStackTotals(IReadOnlyList<AreaSeriesEntry> areaSeries)
    {
        var totals = new Dictionary<string, double[]>(StringComparer.Ordinal);
        foreach (var entry in areaSeries)
        {
            var stackId = entry.Series.StackId ?? string.Empty;
            if (stackId.Length == 0)
            {
                continue;
            }

            if (!totals.TryGetValue(stackId, out var values))
            {
                values = new double[Data.Count];
                totals[stackId] = values;
            }

            for (var index = 0; index < Data.Count; index++)
            {
                var value = Data[index][entry.Series.DataKey] ?? 0;
                if (double.IsFinite(value) && value > 0)
                {
                    values[index] += value;
                }
            }
        }

        return totals;
    }

    /// <summary>Forces every memoized SVG geometry list to be rebuilt on next render.</summary>
    private void InvalidateGeometry()
    {
        _gradients = null;
        _bars = null;
        _lines = null;
        _areas = null;
        _extraPoints = null;
        _waterfallBars = null;
        _funnelBars = null;
        _candles = null;
        _boxes = null;
        _heatmapCells = null;
        _treemapTiles = null;
        _sankey = null;
    }

    private double BandCenter(int index) =>
        Layout == ChartLayout.Vertical
            ? PlotTop + BandHeight * (index + 0.5)
            : PlotLeft + BandWidth * (index + 0.5);

    private double Y(double value)
    {
        var range = _niceMax - _niceMin;
        if (PlotHeight <= 0 || range <= 0)
        {
            return PlotBottom;
        }

        var clamped = value < _niceMin ? _niceMin : value > _niceMax ? _niceMax : value;
        var scaledMin = ScaleValue(_niceMin);
        var scaledMax = ScaleValue(_niceMax);
        var scaled = ScaleValue(clamped);
        var scaledRange = scaledMax - scaledMin;
        return scaledRange <= 0 ? PlotBottom : PlotBottom - ((scaled - scaledMin) / scaledRange * PlotHeight);
    }

    private double X(double value)
    {
        var range = _niceMax - _niceMin;
        if (PlotWidth <= 0 || range <= 0)
        {
            return PlotLeft;
        }

        var clamped = value < _niceMin ? _niceMin : value > _niceMax ? _niceMax : value;
        var scaledMin = ScaleValue(_niceMin);
        var scaledMax = ScaleValue(_niceMax);
        var scaled = ScaleValue(clamped);
        var scaledRange = scaledMax - scaledMin;
        return scaledRange <= 0 ? PlotLeft : PlotLeft + ((scaled - scaledMin) / scaledRange * PlotWidth);
    }

    private string LabelFor(ChartSeries series) =>
        Context?.LabelFor(series.DataKey, series.Label ?? series.DataKey)
        ?? series.Label
        ?? series.DataKey;

    /// <summary>
    /// Rebuilds the accessible name of every category band. The bands are focusable, so each one is
    /// announced on its own: the category followed by the formatted value of every series that has
    /// a value there.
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

    /// <summary>The accessible name of one category band, for example <c>"January: Desktop 186, Mobile 80"</c>.</summary>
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

    /// <summary>The accessible name of the band at <paramref name="index"/>, or <see langword="null"/>.</summary>
    private string? BandLabel(int? index) =>
        index is int value && value >= 0 && value < _bandLabels.Length ? _bandLabels[value] : null;

    private string ResolveColor(ChartSeries series, int index) =>
        Context?.ResolveColor(series.Color, series.DataKey, index)
        ?? series.Color
        ?? $"var(--chart-{index % 5 + 1})";

    private string ResolveBarColor(ChartSeries series, int index, ChartDatum datum) =>
        series.ColorKey is { Length: > 0 } key && datum.Text(key) is { Length: > 0 } color
            ? color
            : ResolveColor(series, index);

    private string ResolveDotColor(ChartSeries series, int index, ChartDatum datum) =>
        series.DotColorKey is { Length: > 0 } key && datum.Text(key) is { Length: > 0 } color
            ? color
            : ResolveColor(series, index);

    private string GradientId(ChartGradient gradient) => $"{Context?.ChartId ?? "chart"}-{gradient.Id}";

    private static string N(double value) => ChartGeometry.Number(value);

    /// <summary>Formats an optional number for an SVG attribute, leaving it out when absent.</summary>
    private static string? NOrNull(double? value) => value is { } number ? N(number) : null;

    /// <summary>The text of a label: the numeric value, the datum label or a text payload field.</summary>
    private static string LabelText(ChartSeriesLabel label, ChartDatum datum, double value)
    {
        var text = label.TextKey switch
        {
            null => ChartGeometry.TickLabel(value),
            "label" => datum.Label,
            var key => datum.Text(key) ?? datum.Label,
        };

        return label.Formatter is { } formatter ? formatter(text) : text;
    }

    private static MarkupString MarkLabel(
        ChartSeriesLabel label,
        string text,
        double x,
        double y,
        string anchor,
        string? baseline,
        string slot) =>
        SvgText(text, x, y, anchor, label.ClassName, label.Fill, label.FontSize, baseline, slot);

    private static bool IsActiveBar(BarGeometry bar) =>
        bar.Series.ActiveShape is { } shape && shape.Index == bar.DatumIndex;

    private static double? ActiveBarOpacity(BarGeometry bar) =>
        IsActiveBar(bar) ? bar.Series.ActiveShape!.FillOpacity : null;

    private static string? ActiveBarStroke(BarGeometry bar) =>
        IsActiveBar(bar) && bar.Series.ActiveShape!.StrokeColorKey is { Length: > 0 } key
            ? bar.Datum.Text(key)
            : null;

    private static double? ActiveBarStrokeWidth(BarGeometry bar) =>
        IsActiveBar(bar) ? bar.Series.ActiveShape!.StrokeWidth : null;

    private static string? ActiveBarDashArray(BarGeometry bar) =>
        IsActiveBar(bar) && bar.Series.ActiveShape!.StrokeDashArray > 0
            ? N(bar.Series.ActiveShape.StrokeDashArray)
            : null;

    private static string? ActiveBarDashOffset(BarGeometry bar) =>
        IsActiveBar(bar) && bar.Series.ActiveShape!.StrokeDashOffset > 0
            ? N(bar.Series.ActiveShape.StrokeDashOffset)
            : null;

    private static string DotColor(LineGeometry line, LineDot dot) =>
        line.Series.DotColorKey is { Length: > 0 } key && dot.Datum.Text(key) is { Length: > 0 } color
            ? color
            : line.Color;

    private static double DotRadius(LineGeometry line, LineDot dot, bool active) =>
        active
            ? line.Series.ActiveDotRadius ?? ((line.Series.ShowDots ?? true) ? line.Series.DotRadius ?? 2 : 4)
            : line.Series.DotRadius ?? 2;

    private static bool ShowDot(LineGeometry line, LineDot dot, bool active) =>
        (line.Series.ShowDots ?? true) || active;

    /// <summary>The anchor and coordinates of a label around a bar or a dot.</summary>
    private static (double X, double Y, string Anchor, string Baseline) LabelPoint(
        ChartLabelPosition position,
        double x,
        double y,
        double width,
        double height,
        ChartSeriesLabel label) => position switch
    {
        ChartLabelPosition.Top => (x + (width / 2), y - label.Offset, "middle", "auto"),
        ChartLabelPosition.Bottom => (x + (width / 2), y + height + label.Offset, "middle", "auto"),
        ChartLabelPosition.Right => (x + width + label.Offset, y + (height / 2), "start", "middle"),
        ChartLabelPosition.Left => (x - label.Offset, y + (height / 2), "end", "middle"),
        _ => (x + label.Offset, y + (height / 2), "start", "middle"),
    };

    private static MarkupString SvgText(
        string text,
        double x,
        double y,
        string anchor,
        string? classes,
        string? fill,
        double fontSize,
        string? baseline = null,
        string? dataSlot = null)
    {
        var builder = new StringBuilder(160);
        builder.Append("<text");
        if (dataSlot is { Length: > 0 })
        {
            builder.Append(" data-slot=\"").Append(dataSlot).Append('"');
        }

        builder.Append(" x=\"").Append(N(x)).Append("\" y=\"").Append(N(y))
            .Append("\" text-anchor=\"").Append(anchor).Append('"');
        if (baseline is { Length: > 0 })
        {
            builder.Append(" dominant-baseline=\"").Append(baseline).Append('"');
        }

        builder.Append(" font-size=\"").Append(N(fontSize)).Append('"');
        if (classes is { Length: > 0 })
        {
            builder.Append(" class=\"").Append(System.Net.WebUtility.HtmlEncode(classes)).Append('"');
        }

        if (fill is { Length: > 0 })
        {
            builder.Append(" fill=\"").Append(System.Net.WebUtility.HtmlEncode(fill)).Append('"');
        }

        builder.Append('>').Append(System.Net.WebUtility.HtmlEncode(text)).Append("</text>");
        return new MarkupString(builder.ToString());
    }

    // Razor reserves the literal <text> tag for inline templates, so SVG text elements cannot be
    // written as markup in a .razor file. Rendering them as MarkupContent keeps the real <text>
    // element (the SVG element is case-sensitive) and the label is HTML-encoded.
    private static MarkupString AxisText(string label, double x, double y, string anchor) =>
        new(
            $"<text x=\"{N(x)}\" y=\"{N(y)}\" text-anchor=\"{anchor}\" class=\"fill-muted-foreground text-[10px]\">" +
            System.Net.WebUtility.HtmlEncode(label) +
            "</text>");

    /// <summary>The SVG path of a polyline through <paramref name="points"/> with the given curve.</summary>
    private static string CurvePath(IReadOnlyList<Point> points, ChartCurveType curve)
    {
        if (points.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(256);
        builder.Append("M ").Append(N(points[0].X)).Append(',').Append(N(points[0].Y));
        AppendCurve(builder, points, curve);
        return builder.ToString();
    }

    /// <summary>The fill path between a top curve and a lower base curve.</summary>
    private static string AreaPath(IReadOnlyList<Point> tops, IReadOnlyList<Point> bases, ChartCurveType curve)
    {
        if (tops.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(512);
        builder.Append("M ").Append(N(tops[0].X)).Append(',').Append(N(tops[0].Y));
        AppendCurve(builder, tops, curve);

        var reversed = new Point[bases.Count];
        for (var i = 0; i < bases.Count; i++)
        {
            reversed[i] = bases[bases.Count - 1 - i];
        }

        builder.Append(" L ").Append(N(reversed[0].X)).Append(',').Append(N(reversed[0].Y));
        AppendCurve(builder, reversed, curve);
        builder.Append(" Z");
        return builder.ToString();
    }

    private static void AppendCurve(StringBuilder builder, IReadOnlyList<Point> points, ChartCurveType curve)
    {
        if (points.Count < 2)
        {
            return;
        }

        switch (curve)
        {
            case ChartCurveType.Step:
                for (var i = 1; i < points.Count; i++)
                {
                    var previous = points[i - 1];
                    var current = points[i];
                    var mid = (previous.X + current.X) / 2;
                    builder.Append(" L ").Append(N(mid)).Append(',').Append(N(previous.Y))
                        .Append(" L ").Append(N(mid)).Append(',').Append(N(current.Y))
                        .Append(" L ").Append(N(current.X)).Append(',').Append(N(current.Y));
                }

                break;

            case ChartCurveType.Natural:
                for (var i = 0; i < points.Count - 1; i++)
                {
                    var p0 = i > 0 ? points[i - 1] : points[i];
                    var p1 = points[i];
                    var p2 = points[i + 1];
                    var p3 = i + 2 < points.Count ? points[i + 2] : p2;

                    var c1X = p1.X + ((p2.X - p0.X) / 6);
                    var c1Y = p1.Y + ((p2.Y - p0.Y) / 6);
                    var c2X = p2.X - ((p3.X - p1.X) / 6);
                    var c2Y = p2.Y - ((p3.Y - p1.Y) / 6);

                    builder.Append(" C ").Append(N(c1X)).Append(',').Append(N(c1Y))
                        .Append(' ').Append(N(c2X)).Append(',').Append(N(c2Y))
                        .Append(' ').Append(N(p2.X)).Append(',').Append(N(p2.Y));
                }

                break;

            case ChartCurveType.Monotone:
                var tangents = MonotoneTangents(points);
                for (var i = 0; i < points.Count - 1; i++)
                {
                    var p1 = points[i];
                    var p2 = points[i + 1];
                    var dx = (p2.X - p1.X) / 3;
                    var c1X = p1.X + dx;
                    var c1Y = p1.Y + (tangents[i] * dx);
                    var c2X = p2.X - dx;
                    var c2Y = p2.Y - (tangents[i + 1] * dx);

                    builder.Append(" C ").Append(N(c1X)).Append(',').Append(N(c1Y))
                        .Append(' ').Append(N(c2X)).Append(',').Append(N(c2Y))
                        .Append(' ').Append(N(p2.X)).Append(',').Append(N(p2.Y));
                }

                break;

            default:
                for (var i = 1; i < points.Count; i++)
                {
                    builder.Append(" L ").Append(N(points[i].X)).Append(',').Append(N(points[i].Y));
                }

                break;
        }
    }

    /// <summary>The Fritsch–Carlson tangents of a monotone cubic (d3's <c>curveMonotoneX</c>).</summary>
    private static double[] MonotoneTangents(IReadOnlyList<Point> points)
    {
        var count = points.Count;
        var slopes = new double[count - 1];
        for (var i = 0; i < count - 1; i++)
        {
            var dx = points[i + 1].X - points[i].X;
            slopes[i] = Math.Abs(dx) < double.Epsilon ? 0 : (points[i + 1].Y - points[i].Y) / dx;
        }

        var tangents = new double[count];
        tangents[0] = slopes[0];
        tangents[^1] = slopes[^1];
        for (var i = 1; i < count - 1; i++)
        {
            if (slopes[i - 1] * slopes[i] <= 0)
            {
                tangents[i] = 0;
            }
            else
            {
                tangents[i] = (slopes[i - 1] + slopes[i]) / 2;
            }
        }

        for (var i = 0; i < count - 1; i++)
        {
            if (Math.Abs(slopes[i]) < double.Epsilon)
            {
                tangents[i] = 0;
                tangents[i + 1] = 0;
                continue;
            }

            var a = tangents[i] / slopes[i];
            var b = tangents[i + 1] / slopes[i];
            var length = (a * a) + (b * b);
            if (length > 9)
            {
                var scale = 3 / Math.Sqrt(length);
                tangents[i] = scale * a * slopes[i];
                tangents[i + 1] = scale * b * slopes[i];
            }
        }

        return tangents;
    }

    /// <summary>The path of a bar with per-corner radii (Recharts' <c>radius={[tl, tr, br, bl]}</c>).</summary>
    private static string CornerPath(double x, double y, double width, double height, ChartBarCorners corners)
    {
        if (width <= 0 || height <= 0)
        {
            return string.Empty;
        }

        var limit = Math.Min(width, height) / 2;
        var tl = Math.Clamp(corners.TopLeft, 0, limit);
        var tr = Math.Clamp(corners.TopRight, 0, limit);
        var br = Math.Clamp(corners.BottomRight, 0, limit);
        var bl = Math.Clamp(corners.BottomLeft, 0, limit);

        return $"M {N(x + tl)},{N(y)} " +
               $"L {N(x + width - tr)},{N(y)} Q {N(x + width)},{N(y)} {N(x + width)},{N(y + tr)} " +
               $"L {N(x + width)},{N(y + height - br)} Q {N(x + width)},{N(y + height)} {N(x + width - br)},{N(y + height)} " +
               $"L {N(x + bl)},{N(y + height)} Q {N(x)},{N(y + height)} {N(x)},{N(y + height - bl)} " +
               $"L {N(x)},{N(y + tl)} Q {N(x)},{N(y)} {N(x + tl)},{N(y)} Z";
    }

    private readonly record struct BarSeriesEntry(ChartSeries Series, int Index);

    private readonly record struct AreaSeriesEntry(ChartSeries Series, int Index);

    private readonly record struct Point(double X, double Y);

    private readonly record struct BarGeometry(
        double X,
        double Y,
        double Width,
        double Height,
        double Radius,
        string Color,
        ChartSeries Series,
        ChartDatum Datum,
        int DatumIndex,
        double Value,
        ChartBarCorners? Corners,
        bool Horizontal);

    private readonly record struct LineDot(double X, double Y, ChartDatum Datum, int Index, double Value);

    private sealed record LineGeometry(
        string Points,
        string Path,
        bool IsCurved,
        string Color,
        IReadOnlyList<LineDot> Dots,
        ChartSeries Series);

    private sealed record AreaGeometry(
        string Path,
        string Fill,
        string Stroke,
        double FillOpacity,
        double StrokeWidth);

    private sealed record GradientGeometry(string Id, IReadOnlyList<ChartGradientStop> Stops);
}
