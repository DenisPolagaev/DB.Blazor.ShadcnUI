using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The port's replacement for a Recharts <c>RadialBarChart</c>: one ring per data row (or one ring
/// split between stacked series), with an optional muted background track, an optional circular
/// grid, labels along the rings and a centered value label.
/// </summary>
/// <remarks>
/// The drawing uses a fixed <c>200 × 200</c> coordinate system that scales to the container. A
/// single <see cref="Value"/> keeps the original one-ring API; <see cref="Data"/> draws the
/// concentric rings of the upstream radial examples, and <see cref="Series"/> stacks several
/// values inside one ring (Recharts' <c>stackId</c>).
/// </remarks>
public partial class ChartRadial : ShadcnPart, IChartSlotOwner
{
    private const double CenterX = 100;
    private const double CenterY = 100;

    private int? _activeRing;
    private int? _activeSegment;
    private ChartTooltip? _tooltipSlot;
    private IReadOnlyList<RadialRing>? _rings;
    private IReadOnlyList<string>? _tableHeaders;
    private IReadOnlyList<RadialTableRow>? _tableRows;

    /// <summary>The value the arc represents.</summary>
    [Parameter]
    public double Value { get; set; }

    /// <summary>The value at the end of the arc; a nice maximum derived from <see cref="Value"/> by default.</summary>
    [Parameter]
    public double? MaxValue { get; set; }

    /// <summary>The fill of the single value arc (the <see cref="Data"/> mode resolves colors from the config).</summary>
    [Parameter]
    public string Color { get; set; } = "var(--chart-2)";

    /// <summary>The inner radius of the ring in the <c>200 × 200</c> coordinate system.</summary>
    [Parameter]
    public double InnerRadius { get; set; } = 64;

    /// <summary>The outer radius of the ring in the <c>200 × 200</c> coordinate system.</summary>
    [Parameter]
    public double OuterRadius { get; set; } = 94;

    /// <summary>The sweep of a full value, in degrees counter-clockwise from three o'clock (Recharts' <c>endAngle</c>).</summary>
    [Parameter]
    public double EndAngle { get; set; } = 100;

    /// <summary>The angle the arc starts at, in degrees counter-clockwise from three o'clock (Recharts' <c>startAngle</c>).</summary>
    [Parameter]
    public double StartAngle { get; set; }

    /// <summary>
    /// One ring per datum (Recharts draws one bar per data row). When omitted the single
    /// <see cref="Value"/> ring is drawn.
    /// </summary>
    [Parameter]
    public IReadOnlyList<ChartRadialDatum>? Data { get; set; }

    /// <summary>
    /// The stacked series of every datum (Recharts' <c>RadialBar</c> children sharing a
    /// <c>stackId</c>): each datum becomes one ring split between the series in order.
    /// </summary>
    [Parameter]
    public IReadOnlyList<ChartSeries>? Series { get; set; }

    /// <summary>Draws the muted track behind every ring (Recharts' <c>background</c>); <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowBackground { get; set; } = true;

    /// <summary>Draws the circular grid of the chart (Recharts' <c>PolarGrid</c>).</summary>
    [Parameter]
    public bool ShowGrid { get; set; }

    /// <summary>
    /// The radii of the grid rings in chart units, outermost first; the four default levels of
    /// <see cref="OuterRadius"/> when omitted (Recharts' <c>polarRadius</c>).
    /// </summary>
    [Parameter]
    public IReadOnlyList<double>? GridRadii { get; set; }

    /// <summary>
    /// Fills the outermost grid ring muted and the innermost one with the page background, the
    /// <c>first:fill-muted last:fill-background</c> trick of the upstream text/shape examples.
    /// </summary>
    [Parameter]
    public bool GridFilled { get; set; }

    /// <summary>The stroke of the unfilled grid rings, <c>var(--border)</c> at half opacity by default.</summary>
    [Parameter]
    public string? GridStroke { get; set; }

    /// <summary>The stroke width of the grid, <c>1</c> by default.</summary>
    [Parameter]
    public double GridStrokeWidth { get; set; } = 1;

    /// <summary>Draws the label of every ring along its arc (Recharts' <c>LabelList</c>).</summary>
    [Parameter]
    public bool ShowLabels { get; set; }

    /// <summary>Extra classes of the ring labels (for example <c>capitalize</c>).</summary>
    [Parameter]
    public string? LabelClassName { get; set; }

    /// <summary>The fill of the ring labels, white by default (the upstream <c>fill-white</c>).</summary>
    [Parameter]
    public string LabelFill { get; set; } = "#fff";

    /// <summary>The font size of the ring labels in chart units, <c>11</c> by default.</summary>
    [Parameter]
    public double LabelFontSize { get; set; } = 11;

    /// <summary>Shows the tooltip of the hovered ring or segment; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowTooltip { get; set; } = true;

    /// <summary>The bold value drawn in the middle.</summary>
    [Parameter]
    public string? CenterLabel { get; set; }

    /// <summary>The muted caption under <see cref="CenterLabel"/>.</summary>
    [Parameter]
    public string? CenterDescription { get; set; }

    /// <summary>Extra classes of the centered value, merged with <c>fill-foreground text-4xl font-bold</c>.</summary>
    [Parameter]
    public string? CenterLabelClassName { get; set; }

    /// <summary>The vertical offset of the centered value from the middle, in chart units.</summary>
    [Parameter]
    public double CenterLabelOffset { get; set; }

    /// <summary>The vertical offset of the centered caption from the middle, in chart units.</summary>
    [Parameter]
    public double CenterDescriptionOffset { get; set; } = 24;

    /// <summary>The <c>aria-label</c> of the ring's <c>svg</c> (it always has <c>role="img"</c>).</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// Renders the visually hidden table with the ring values behind the drawing: the textual
    /// equivalent a screen reader reads instead of the SVG; <see langword="false"/> by default.
    /// </summary>
    [Parameter]
    public bool ShowDataTable { get; set; }

    /// <summary>The config-plus-id context of the surrounding <see cref="ChartContainer"/>.</summary>
    [CascadingParameter]
    private ChartContext? Context { get; set; }

    private string? RootClasses => MergeClass("relative flex h-full w-full flex-col");

    /// <summary>The tooltip slot supplied as a child, if any.</summary>
    internal ChartTooltip? TooltipSlot => _tooltipSlot;

    IReadOnlyList<ChartLegendItem> IChartSlotOwner.LegendItems => Array.Empty<ChartLegendItem>();

    /// <summary>Registers the tooltip slot rendered as a child of the radial chart.</summary>
    /// <param name="tooltip">The tooltip slot that wants to render.</param>
    internal void RegisterTooltip(ChartTooltip tooltip)
    {
        if (ReferenceEquals(_tooltipSlot, tooltip))
        {
            return;
        }

        _tooltipSlot = tooltip;
        StateHasChanged();
    }

    void IChartSlotOwner.RegisterTooltip(ChartTooltip tooltip) => RegisterTooltip(tooltip);

    void IChartSlotOwner.RegisterLegend(ChartLegend legend)
    {
        // The radial chart has no series legend in the upstream examples.
    }

    /// <summary>
    /// The rings of the chart in Recharts' draw order: the first data row is the innermost ring and
    /// the last one the outermost.
    /// </summary>
    /// <remarks>
    /// Memoized: the tooltip resolves the active ring through this list, so without the memo a
    /// hovered radial chart rebuilt every ring, segment and SVG arc on each pointer move.
    /// </remarks>
    internal IReadOnlyList<RadialRing> Rings => _rings ??= BuildRings();

    /// <summary>The grid rings: the explicit radii or the default levels of the outer radius.</summary>
    internal IReadOnlyList<double> GridRingRadii =>
        GridRadii is { Count: > 0 } radii
            ? radii.Where(radius => double.IsFinite(radius) && radius > 0).ToArray()
            : new[] { 0.25, 0.5, 0.75, 1 }.Select(level => OuterRadius * level).ToArray();

    /// <summary>The tooltip payload of the active segment.</summary>
    internal ChartTooltipPayload? ActivePayload
    {
        get
        {
            if (ActiveSegment is not { } segment || ActiveRingModel is not { } ring)
            {
                return null;
            }

            return new ChartTooltipPayload(
                ring.Label,
                new[] { new ChartTooltipItem(segment.Key, segment.Label, segment.Value, segment.Color) });
        }
    }

    /// <summary>
    /// The text of the polite live region: the arc the tooltip describes, empty while the chart is
    /// at rest.
    /// </summary>
    internal string StatusText =>
        ShowTooltip && ActiveSegment is { } segment && ActiveRingModel is { } ring
            ? SegmentAriaLabel(ring, segment)
            : string.Empty;

    /// <summary>
    /// The accessible name of one value arc: its series (or ring) label and formatted value, so a
    /// focusable arc is never announced as an unnamed graphic.
    /// </summary>
    /// <param name="ring">The ring the arc belongs to.</param>
    /// <param name="segment">The drawn arc.</param>
    internal string SegmentAriaLabel(RadialRing ring, RadialSegment segment) =>
        string.Equals(ring.Label, segment.Label, StringComparison.Ordinal)
            ? ShadcnLocalizer.Format("{0} {1}", segment.Label, ChartText.FormatValue(segment.Value))
            : ShadcnLocalizer.Format("{0}: {1} {2}", ring.Label, segment.Label, ChartText.FormatValue(segment.Value));

    /// <summary>
    /// The header cells of the hidden data table: the category and one column per stacked series, or
    /// a single value column for the one-value mode.
    /// </summary>
    internal IReadOnlyList<string> DataTableHeaders => _tableHeaders ??= BuildTableHeaders();

    /// <summary>The rows of the hidden data table: one ring per datum with its formatted values.</summary>
    internal IReadOnlyList<RadialTableRow> DataTableRows => _tableRows ??= BuildTableRows();

    /// <summary>The tooltip position over the active segment, in percentages of the square box.</summary>
    internal string? TooltipStyle
    {
        get
        {
            if (ActiveSegment is not { } segment || ActiveRingModel is not { } ring)
            {
                return null;
            }

            var point = ChartGeometry.PolarRecharts(
                CenterX,
                CenterY,
                (ring.Inner + ring.Outer) / 2,
                segment.Start + segment.Sweep / 2);
            var left = point.X / (CenterX * 2) * 100;
            var top = point.Y / (CenterY * 2) * 100;
            return $"--chart-tooltip-left: {ChartGeometry.Number(left)}%; " +
                   $"left: {ChartGeometry.Number(left)}%; top: {ChartGeometry.Number(top)}%; " +
                   "transform: translate(-50%, -50%)";
        }
    }

    /// <summary>The centered SVG <c>text</c>, built as markup because Razor reserves the <c>text</c> tag.</summary>
    internal MarkupString? CenterLabelMarkup
    {
        get
        {
            if (string.IsNullOrEmpty(CenterLabel) && string.IsNullOrEmpty(CenterDescription))
            {
                return null;
            }

            var value = System.Net.WebUtility.HtmlEncode(CenterLabel ?? string.Empty);
            var description = System.Net.WebUtility.HtmlEncode(CenterDescription ?? string.Empty);
            var valueClasses = Cn.Merge("fill-foreground text-4xl font-bold", CenterLabelClassName);
            var text = new System.Text.StringBuilder();
            text.Append("<text data-slot=\"chart-radial-label\" x=\"")
                .Append(ChartGeometry.Number(CenterX))
                .Append("\" y=\"")
                .Append(ChartGeometry.Number(CenterY))
                .Append("\" text-anchor=\"middle\" dominant-baseline=\"middle\">");
            if (value.Length > 0)
            {
                text.Append("<tspan x=\"")
                    .Append(ChartGeometry.Number(CenterX))
                    .Append("\" y=\"")
                    .Append(ChartGeometry.Number(CenterY + CenterLabelOffset))
                    .Append("\" class=\"")
                    .Append(valueClasses)
                    .Append("\">")
                    .Append(value)
                    .Append("</tspan>");
            }

            if (description.Length > 0)
            {
                text.Append("<tspan x=\"")
                    .Append(ChartGeometry.Number(CenterX))
                    .Append("\" y=\"")
                    .Append(ChartGeometry.Number(CenterY + CenterDescriptionOffset))
                    .Append("\" class=\"fill-muted-foreground\">")
                    .Append(description)
                    .Append("</tspan>");
            }

            text.Append("</text>");
            return new MarkupString(text.ToString());
        }
    }

    /// <summary>
    /// The SVG <c>text</c> of a ring label: the text runs along a circular <c>textPath</c>, exactly
    /// like Recharts' <c>LabelList position="insideStart"</c> on a radial bar.
    /// </summary>
    internal MarkupString LabelMarkup(RadialRing ring, RadialSegment segment)
    {
        var radius = (ring.Inner + ring.Outer) / 2;
        var start = ChartGeometry.PolarRecharts(CenterX, CenterY, radius, segment.Start + 5);
        var end = ChartGeometry.PolarRecharts(CenterX, CenterY, radius, segment.Start + 5 + 359);
        var id = $"{ElementId}-label-{ring.Index}-{segment.Start.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}";
        var label = System.Net.WebUtility.HtmlEncode(segment.Label);
        return new MarkupString(
            $"<text data-slot=\"chart-radial-bar-label\" dominant-baseline=\"central\" " +
            $"font-size=\"{ChartGeometry.Number(LabelFontSize)}\" fill=\"{LabelFill}\" " +
            $"class=\"capitalize {LabelClassName}\">" +
            $"<defs><path id=\"{id}\" d=\"M{ChartGeometry.Number(start.X)},{ChartGeometry.Number(start.Y)} " +
            $"A{ChartGeometry.Number(radius)},{ChartGeometry.Number(radius)},0,1,0," +
            $"{ChartGeometry.Number(end.X)},{ChartGeometry.Number(end.Y)}\" fill=\"none\" /></defs>" +
            $"<textPath href=\"#{id}\">{label}</textPath></text>");
    }

    private RadialRing? ActiveRingModel =>
        _activeRing is int ring ? Rings.ElementAtOrDefault(ring) : null;

    private RadialSegment? ActiveSegment =>
        ActiveRingModel is { } ring && _activeSegment is int segment
            ? ring.Segments.ElementAtOrDefault(segment)
            : null;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _rings = null;
        _tableHeaders = null;
        _tableRows = null;
        var rings = Rings;
        if (_activeRing is int ring && (ring < 0 || ring >= rings.Count))
        {
            _activeRing = null;
            _activeSegment = null;
        }
        else if (_activeRing is int valid && _activeSegment is int segment
                 && (segment < 0 || segment >= rings[valid].Segments.Count))
        {
            _activeSegment = null;
        }
    }

    private void Activate(int ring, int segment)
    {
        if (_activeRing == ring && _activeSegment == segment)
        {
            return;
        }

        _activeRing = ring;
        _activeSegment = segment;
    }

    private void Deactivate()
    {
        _activeRing = null;
        _activeSegment = null;
    }

    private IReadOnlyList<RadialRing> BuildRings()
    {
        var sweepRange = Math.Clamp(EndAngle - StartAngle, 0, 360);
        return Data is { Count: > 0 } data
            ? BuildDataRings(data, sweepRange)
            : BuildSingleRing(sweepRange);
    }

    private IReadOnlyList<RadialRing> BuildSingleRing(double sweepRange)
    {
        var background = ChartGeometry.Sector(CenterX, CenterY, OuterRadius, InnerRadius, StartAngle, sweepRange);
        var sweep = Maximum > 0
            ? Math.Clamp(Value / Maximum, 0, 1) * sweepRange
            : 0;
        var path = ChartGeometry.Sector(CenterX, CenterY, OuterRadius, InnerRadius, StartAngle, sweep);
        var segments = path.Length == 0
            ? Array.Empty<RadialSegment>()
            :
            [
                new RadialSegment("visitors", ShadcnLocalizer.Get("Visitors"), Value, StartAngle, sweep, Color, path),
            ];

        return
        [
            new RadialRing(0, ShadcnLocalizer.Get("Visitors"), InnerRadius, OuterRadius, background, segments),
        ];
    }

    private IReadOnlyList<RadialRing> BuildDataRings(IReadOnlyList<ChartRadialDatum> data, double sweepRange)
    {
        var maximum = DataMaximum(data);
        var count = data.Count;
        var band = Math.Max(0, OuterRadius - InnerRadius) / count;
        var gap = Math.Min(1.5, band * 0.15);
        var rings = new List<RadialRing>(count);
        for (var index = 0; index < count; index++)
        {
            var datum = data[index];

            // Recharts gives the first data row the innermost ring; the last row is the outermost.
            var outer = OuterRadius - ((count - 1 - index) * band) - gap;
            var inner = OuterRadius - ((count - index) * band) + gap;
            if (!double.IsFinite(inner) || !double.IsFinite(outer) || inner >= outer || outer <= 0)
            {
                continue;
            }

            var background = ChartGeometry.Sector(CenterX, CenterY, outer, inner, StartAngle, sweepRange);
            var segments = BuildSegments(datum, index, inner, outer, maximum, sweepRange);
            rings.Add(new RadialRing(
                rings.Count,
                Context?.LabelFor(datum.Key, datum.Label) ?? datum.Label,
                inner,
                outer,
                background,
                segments));
        }

        return rings;
    }

    private IReadOnlyList<RadialSegment> BuildSegments(
        ChartRadialDatum datum,
        int ringIndex,
        double inner,
        double outer,
        double maximum,
        double sweepRange)
    {
        var segments = new List<RadialSegment>();
        var angle = StartAngle;
        if (Series is { Count: > 0 } series)
        {
            for (var i = 0; i < series.Count; i++)
            {
                var entry = series[i];
                var value = datum.Values.TryGetValue(entry.DataKey, out var raw) && double.IsFinite(raw) && raw > 0
                    ? raw
                    : 0;
                var sweep = maximum > 0 ? value / maximum * sweepRange : 0;
                AddSegment(segments, entry.DataKey, LabelFor(entry), value, angle, sweep, ResolveColor(entry, i), inner, outer);
                angle += sweep;
            }

            return segments;
        }

        var single = datum.Values.TryGetValue(datum.Key, out var singleValue) && double.IsFinite(singleValue)
            ? singleValue
            : 0;
        var singleSweep = maximum > 0 && single > 0 ? single / maximum * sweepRange : 0;
        AddSegment(
            segments,
            datum.Key,
            Context?.LabelFor(datum.Key, datum.Label) ?? datum.Label,
            single,
            angle,
            singleSweep,
            KeyColor(datum.Key, ringIndex),
            inner,
            outer);
        return segments;
    }

    private static void AddSegment(
        List<RadialSegment> segments,
        string key,
        string label,
        double value,
        double start,
        double sweep,
        string color,
        double inner,
        double outer)
    {
        if (!double.IsFinite(sweep) || sweep <= 0.0001)
        {
            return;
        }

        var path = ChartGeometry.Sector(CenterX, CenterY, outer, inner, start, sweep);
        if (path.Length > 0)
        {
            segments.Add(new RadialSegment(key, label, value, start, sweep, color, path));
        }
    }

    private IReadOnlyList<string> BuildTableHeaders()
    {
        if (Data is not { Count: > 0 } || Series is not { Count: > 0 } series)
        {
            return new[] { ShadcnLocalizer.Get("Category"), ShadcnLocalizer.Get("Value") };
        }

        return series.Select(LabelFor).Prepend(ShadcnLocalizer.Get("Category")).ToArray();
    }

    private IReadOnlyList<RadialTableRow> BuildTableRows()
    {
        if (Data is not { Count: > 0 } data)
        {
            return Rings is { Count: > 0 } rings
                ? new[] { new RadialTableRow(rings[0].Label, new[] { ChartText.FormatValue(Value) }) }
                : Array.Empty<RadialTableRow>();
        }

        var rows = new List<RadialTableRow>(data.Count);
        foreach (var datum in data)
        {
            var label = Context?.LabelFor(datum.Key, datum.Label) ?? datum.Label;
            if (Series is { Count: > 0 } series)
            {
                var cells = new string[series.Count];
                for (var i = 0; i < series.Count; i++)
                {
                    cells[i] = datum.Values.TryGetValue(series[i].DataKey, out var value) && double.IsFinite(value)
                        ? ChartText.FormatValue(value)
                        : string.Empty;
                }

                rows.Add(new RadialTableRow(label, cells));
                continue;
            }

            var single = datum.Values.TryGetValue(datum.Key, out var raw) && double.IsFinite(raw)
                ? ChartText.FormatValue(raw)
                : string.Empty;
            rows.Add(new RadialTableRow(label, new[] { single }));
        }

        return rows;
    }

    private double Maximum => MaxValue is { } max && double.IsFinite(max) && max > 0
        ? max
        : ChartGeometry.BuildAxis(Value).NiceMax;

    private double DataMaximum(IReadOnlyList<ChartRadialDatum> data)
    {
        if (MaxValue is { } explicitMax && double.IsFinite(explicitMax) && explicitMax > 0)
        {
            return explicitMax;
        }

        var max = 0d;
        foreach (var datum in data)
        {
            if (Series is { Count: > 0 } series)
            {
                var total = 0d;
                foreach (var entry in series)
                {
                    if (datum.Values.TryGetValue(entry.DataKey, out var value) && double.IsFinite(value) && value > 0)
                    {
                        total += value;
                    }
                }

                max = Math.Max(max, total);
            }
            else
            {
                foreach (var value in datum.Values.Values)
                {
                    if (double.IsFinite(value) && value > max)
                    {
                        max = value;
                    }
                }
            }
        }

        return max > 0 ? max : 1;
    }

    private string LabelFor(ChartSeries series) =>
        Context?.LabelFor(series.DataKey, series.Label ?? series.DataKey)
        ?? series.Label
        ?? series.DataKey;

    private string ResolveColor(ChartSeries series, int index) =>
        Context?.ResolveColor(series.Color, series.DataKey, index)
        ?? series.Color
        ?? $"var(--chart-{index % 5 + 1})";

    private string KeyColor(string key, int index) =>
        Context?.ResolveColor(null, key, index) ?? $"var(--chart-{index % 5 + 1})";

    /// <summary>One drawn ring: its band, its background track and its segments.</summary>
    internal sealed record RadialRing(
        int Index,
        string Label,
        double Inner,
        double Outer,
        string BackgroundPath,
        IReadOnlyList<RadialSegment> Segments);

    /// <summary>One drawn value arc of a ring.</summary>
    internal sealed record RadialSegment(
        string Key,
        string Label,
        double Value,
        double Start,
        double Sweep,
        string Color,
        string Path);

    /// <summary>One row of the hidden data table of the radial chart.</summary>
    /// <param name="Label">The category label of the ring.</param>
    /// <param name="Cells">The formatted values, one per series or the single value.</param>
    internal sealed record RadialTableRow(string Label, IReadOnlyList<string> Cells);


    private static string N(double value) => ChartGeometry.Number(value);

}
