using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The port's replacement for a Recharts <c>RadarChart</c> with <c>Radar</c> children: a real polar
/// chart drawn from the same <see cref="ChartDatum"/> and <see cref="ChartSeries"/> models as
/// <see cref="Chart"/>, with a polygonal grid, axis labels, per-angle hover and the shared tooltip.
/// </summary>
/// <remarks>
/// The drawing uses a fixed <c>200 × 200</c> coordinate system that scales to the container, like
/// <see cref="ChartPie"/>. Every series reads its data key from every datum; a missing or
/// non-finite value is treated as zero so the polygon always closes.
/// </remarks>
public partial class ChartRadar : ShadcnComponent
{
    private const double CenterX = 100;
    private const double CenterY = 100;
    private const double Radius = 78;
    private const double LabelRadius = 92;

    private int? _activeIndex;
    private double _niceMax = 1;

    /// <summary>The angles of the radar, in order; each datum's label is an axis label.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<ChartDatum> Data { get; set; } = Array.Empty<ChartDatum>();

    /// <summary>One polygon per series, drawn in order.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<ChartSeries> Series { get; set; } = Array.Empty<ChartSeries>();

    /// <summary>Renders the polygonal grid and the radial axes; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowGrid { get; set; } = true;

    /// <summary>Renders the category labels around the grid; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowAxisLabels { get; set; } = true;

    /// <summary>Shows the tooltip of the hovered angle; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowTooltip { get; set; } = true;

    /// <summary>Renders the legend below the plot; <see langword="false"/> by default.</summary>
    [Parameter]
    public bool ShowLegend { get; set; }

    /// <summary>The <c>aria-label</c> of the radar's <c>svg</c> (it always has <c>role="img"</c>).</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The config-plus-id context of the surrounding <see cref="ChartContainer"/>.</summary>
    [CascadingParameter]
    private ChartContext? Context { get; set; }

    private string? RootClasses => MergeClass("relative flex h-full w-full flex-col");

    /// <summary>The grid levels as radius fractions of the plot.</summary>
    private static readonly double[] GridLevels = [0.25, 0.5, 0.75, 1];

    /// <summary>The endpoint of every radial axis.</summary>
    private IEnumerable<ChartGeometry.Point> AxisLines =>
        Data.Select((_, index) => PointAt(index, 1));

    /// <summary>The category labels placed around the grid.</summary>
    private IEnumerable<RadarLabel> AxisLabels
    {
        get
        {
            for (var index = 0; index < Data.Count; index++)
            {
                var point = PointAt(index, LabelRadius / Radius);
                var anchor = point.X < CenterX - 1 ? "end" : point.X > CenterX + 1 ? "start" : "middle";
                yield return new RadarLabel(Markup(
                    Data[index].Label,
                    point.X,
                    point.Y + 3,
                    anchor));
            }
        }
    }

    /// <summary>The polygon of every series, with its resolved label and color.</summary>
    private IEnumerable<SeriesPolygon> SeriesPolygons
    {
        get
        {
            for (var seriesIndex = 0; seriesIndex < Series.Count; seriesIndex++)
            {
                var series = Series[seriesIndex];
                var points = new List<string>(Data.Count);
                for (var index = 0; index < Data.Count; index++)
                {
                    var value = Data[index][series.DataKey] ?? 0;
                    var fraction = double.IsFinite(value) && value > 0
                        ? Math.Min(1, value / _niceMax)
                        : 0;
                    var point = PointAt(index, fraction);
                    points.Add($"{N(point.X)},{N(point.Y)}");
                }

                yield return new SeriesPolygon(string.Join(" ", points), ResolveColor(series, seriesIndex));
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

    /// <summary>The tooltip payload of the active angle: one row per series for that datum.</summary>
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
            if (_activeIndex is not int index || index < 0 || index >= Data.Count)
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
        if (_activeIndex is int active && (active < 0 || active >= Data.Count))
        {
            _activeIndex = null;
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

    private string GridPoints(double fraction) =>
        string.Join(" ", Enumerable.Range(0, Data.Count).Select(index =>
        {
            var point = PointAt(index, fraction);
            return $"{N(point.X)},{N(point.Y)}";
        }));

    private ChartGeometry.Point PointAt(int index, double fraction) =>
        ChartGeometry.Polar(CenterX, CenterY, Radius * fraction, Angle(index));

    private double Angle(int index) => Data.Count == 0 ? 0 : index * 360d / Data.Count;

    private string LabelFor(ChartSeries series) =>
        Context?.LabelFor(series.DataKey, series.Label ?? series.DataKey)
        ?? series.Label
        ?? series.DataKey;

    private string ResolveColor(ChartSeries series, int index) =>
        Context?.ResolveColor(series.Color, series.DataKey, index)
        ?? series.Color
        ?? $"var(--chart-{index % 5 + 1})";

    private static MarkupString Markup(string label, double x, double y, string anchor) =>
        new(
            $"<text data-slot=\"chart-radar-label\" x=\"{N(x)}\" y=\"{N(y)}\" text-anchor=\"{anchor}\" " +
            "class=\"fill-muted-foreground text-[10px]\">" +
            System.Net.WebUtility.HtmlEncode(label) +
            "</text>");

    private static string N(double value) => ChartGeometry.Number(value);

    private sealed record SeriesPolygon(string Points, string Color);

    private readonly record struct RadarLabel(MarkupString Markup);
}
