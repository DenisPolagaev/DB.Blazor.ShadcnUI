using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The port's replacement for a Recharts <c>PieChart</c> with a <c>Pie</c>: real SVG sectors drawn
/// with <c>A</c> commands, an optional doughnut hole, per-slice hover and a tooltip that shows only
/// the hovered slice.
/// </summary>
/// <remarks>
/// The pie is drawn in a fixed <c>200 × 200</c> square that scales to the container; the tooltip is
/// HTML outside the SVG, positioned over the hovered slice. Negative and non-finite values are
/// ignored, and an all-zero or empty data set renders no sectors (never a NaN path).
/// </remarks>
/// <remarks>
/// The sectors carry the port-only <c>data-slot="chart-pie-sector"</c> marker; Recharts uses its
/// own <c>recharts-sector</c> class instead. Every sector is a single <c>path</c> with real
/// <c>A</c> commands, so a doughnut hole and a single 100 % slice both render.
/// </remarks>
public partial class ChartPie : IChartSlotOwner
{
    private const double CenterX = 100;
    private const double CenterY = 100;

    private IReadOnlyList<PieRing>? _rings;
    private IReadOnlyList<PieSlice>? _slices;
    private int? _activeIndex;
    private int? _defaultIndex;
    private bool _engaged;
    private ChartTooltip? _tooltipSlot;
    private ChartLegend? _legendSlot;
    private bool _tooltipDefaultsApplied;

    private readonly IndexedHandlers _activateHandlers = new();
    private Action<int>? _activate;

    /// <summary>The hover/focus handlers of the sectors, one cached delegate per slice.</summary>
    private Action[] ActivateHandlers => _activateHandlers.For(Slices.Count, _activate ??= Activate);

    /// <summary>The slices, in drawing order.</summary>
    [Parameter]
    public IReadOnlyList<ChartPieDatum> Data { get; set; } = Array.Empty<ChartPieDatum>();

    /// <summary>
    /// The concentric rings of the pie, in drawing order. When set this replaces <see cref="Data"/>
    /// and the single ring of <see cref="InnerRadius"/>/<see cref="OuterRadius"/>, mirroring the
    /// several <c>Pie</c> children of the upstream "stacked" examples.
    /// </summary>
    [Parameter]
    public IReadOnlyList<ChartPieSeries>? Series { get; set; }

    /// <summary>
    /// The doughnut hole radius in the <c>200 × 200</c> coordinate system; <c>0</c> (the default)
    /// renders a full pie, a positive value a doughnut.
    /// </summary>
    [Parameter]
    public double InnerRadius { get; set; }

    /// <summary>
    /// The outer radius of the single pie in the <c>200 × 200</c> coordinate system. <c>80</c> is
    /// Recharts' default <c>outerRadius="80%"</c> of a <c>250 px</c> container.
    /// </summary>
    [Parameter]
    public double OuterRadius { get; set; } = 80;

    /// <summary>Shows the tooltip of the hovered slice; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowTooltip { get; set; } = true;

    /// <summary>Renders the legend below the pie; <see langword="false"/> by default.</summary>
    [Parameter]
    public bool ShowLegend { get; set; }

    /// <summary>Where the built-in legend sits; the bottom alignment adds <c>pt-3</c>.</summary>
    [Parameter]
    public ChartLegendVerticalAlign LegendVerticalAlign { get; set; } = ChartLegendVerticalAlign.Bottom;

    /// <summary>The bold value drawn in the middle of a doughnut (Recharts' <c>Label</c> content).</summary>
    [Parameter]
    public string? CenterLabel { get; set; }

    /// <summary>The muted caption under <see cref="CenterLabel"/>.</summary>
    [Parameter]
    public string? CenterDescription { get; set; }

    /// <summary>Hides the slice label in the tooltip (Recharts' <c>hideLabel</c>).</summary>
    [Parameter]
    public bool HideTooltipLabel { get; set; }

    /// <summary>The <c>aria-label</c> of the pie's <c>svg</c> (it always has <c>role="img"</c>).</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// Renders the visually hidden table with the slices and their values: the textual equivalent a
    /// screen reader reads instead of the SVG; <see langword="false"/> by default.
    /// </summary>
    [Parameter]
    public bool ShowDataTable { get; set; }

    /// <summary>
    /// The stroke of a sector (Recharts' <c>stroke</c>), <c>#fff</c> by default; the container's
    /// <c>.recharts-sector[stroke='#fff']</c> selector turns it transparent in the upstream DOM.
    /// </summary>
    [Parameter]
    public string Stroke { get; set; } = "#fff";

    /// <summary>
    /// The stroke width of a sector (Recharts' <c>strokeWidth</c>). <c>0</c> by default so the
    /// port matches the upstream rendered result, where the white stroke is transparent.
    /// </summary>
    [Parameter]
    public double StrokeWidth { get; set; }

    /// <summary>
    /// The gap between sectors in degrees (Recharts' <c>paddingAngle</c>), <c>0</c> by default.
    /// </summary>
    [Parameter]
    public double PaddingAngle { get; set; }

    /// <summary>
    /// Content rendered in the middle of the pie/doughnut, replacing Recharts' <c>Label</c>
    /// <c>content</c> render prop. Rendered as an HTML overlay centered on the pie box.
    /// </summary>
    [Parameter]
    public RenderFragment? CenterContent { get; set; }

    /// <summary>
    /// The slots rendered inside the pie: a <see cref="ChartTooltip"/> configures the tooltip and a
    /// <see cref="ChartLegend"/> can render the chart's own legend rows.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Recharts' <c>defaultIndex</c>: the slice the pie shows while the pointer is over it but not
    /// over a sector. The tooltip itself appears on hover or focus, not at rest.
    /// </summary>
    [Parameter]
    public int? DefaultIndex { get; set; }

    /// <summary>
    /// The slice drawn in its active shape (Recharts' <c>activeIndex</c>/<c>shape</c> callback): it
    /// grows by <see cref="ActiveOuterRadiusOffset"/> and can show a detached outer ring.
    /// </summary>
    [Parameter]
    public int? ActiveIndex { get; set; }

    /// <summary>How far the active slice grows outwards, in the <c>200 × 200</c> coordinate system.</summary>
    [Parameter]
    public double ActiveOuterRadiusOffset { get; set; }

    /// <summary>Draws the thin detached ring around the active slice (the interactive pie's halo).</summary>
    [Parameter]
    public bool ShowActiveHalo { get; set; }

    /// <summary>The inner gap between the active slice and its halo, in chart units.</summary>
    [Parameter]
    public double ActiveHaloInnerOffset { get; set; } = 9.6;

    /// <summary>The outer radius of the halo, relative to the active slice's outer radius.</summary>
    [Parameter]
    public double ActiveHaloOuterOffset { get; set; } = 20;

    /// <summary>
    /// What the built-in slice labels print (Recharts' <c>label</c> and <c>LabelList</c> props);
    /// <see cref="ChartPieLabelMode.None"/> by default.
    /// </summary>
    [Parameter]
    public ChartPieLabelMode SliceLabels { get; set; }

    /// <summary>Where the slice labels are drawn; outside with a connector line by default.</summary>
    [Parameter]
    public ChartPieLabelPosition SliceLabelPosition { get; set; } = ChartPieLabelPosition.Outside;

    /// <summary>
    /// Replaces the built-in slice label with the consumer's SVG markup, like Recharts' <c>label</c>
    /// render prop. Rendered inside the pie's <c>svg</c>, so it must emit SVG elements.
    /// </summary>
    [Parameter]
    public RenderFragment<ChartPieLabel>? SliceLabelContent { get; set; }

    /// <summary>
    /// Draws the connector line of an outside label (Recharts' <c>labelLine</c>); <see langword="null"/>
    /// follows <see cref="SliceLabelPosition"/>, so only outside labels get a line.
    /// </summary>
    [Parameter]
    public bool? SliceLabelLine { get; set; }

    /// <summary>The distance between the sector and an outside label, in chart units.</summary>
    [Parameter]
    public double SliceLabelOffset { get; set; } = 16;

    /// <summary>Extra classes of a built-in slice label (for example <c>fill-background</c>).</summary>
    [Parameter]
    public string? SliceLabelClassName { get; set; }

    /// <summary>
    /// The fill of a built-in slice label, <c>var(--foreground)</c> by default; an inside label list
    /// passes <c>var(--background)</c> so the labels read on the colored slices.
    /// </summary>
    [Parameter]
    public string SliceLabelFill { get; set; } = "var(--foreground)";

    /// <summary>The font size of a built-in slice label in chart units, <c>12</c> by default.</summary>
    [Parameter]
    public double SliceLabelFontSize { get; set; } = 12;

    /// <summary>The tooltip slot supplied as a child, if any.</summary>
    internal ChartTooltip? TooltipSlot => _tooltipSlot;

    /// <summary>True when a <see cref="ChartLegend"/> child already renders the legend.</summary>
    internal bool HasLegendSlot => _legendSlot is not null;

    IReadOnlyList<ChartLegendItem> IChartSlotOwner.LegendItems => LegendItems;

    /// <summary>Registers the custom tooltip slot rendered as a child of the pie.</summary>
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

    /// <summary>Registers a <see cref="ChartLegend"/> supplied as a child of the pie.</summary>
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
        if (index >= 0 && index < Slices.Count)
        {
            _defaultIndex = index;
        }
    }

    /// <summary>The config-plus-id context of the surrounding <see cref="ChartContainer"/>.</summary>
    [CascadingParameter]
    private ChartContext? Context { get; set; }

    private string? RootClasses => MergeClass("relative flex h-full w-full flex-col");

    /// <summary>The rings of the pie: the explicit <see cref="Series"/>, or the single default ring.</summary>
    private IReadOnlyList<PieRing> Rings => _rings ??= BuildRings();

    /// <summary>The sectors, each with its resolved color, label and SVG path.</summary>
    internal IReadOnlyList<PieSlice> Slices => _slices ??= BuildSlices();

    private IReadOnlyList<PieRing> BuildRings() => Series is { Count: > 0 } series
        ? series
            .Select((ring, index) => new PieRing(
                index,
                ring.Key,
                ring.Data,
                ring.InnerRadius,
                ring.OuterRadius,
                ring.PaddingAngle ?? 0))
            .ToArray()
        :
        [
            new PieRing(0, null, Data, InnerRadius, OuterRadius, PaddingAngle),
        ];

    /// <summary>The slice under the pointer or focus, if any.</summary>
    internal PieSlice? ActiveSlice =>
        ShownIndex is int index ? Slices.FirstOrDefault(slice => slice.Index == index) : null;

    /// <summary>
    /// The slice the tooltip describes, or <c>null</c> while the chart is at rest: nothing is shown
    /// before the pointer enters the pie or focus lands on a sector. <see cref="DefaultIndex"/> only
    /// decides which slice an engaged chart shows until the pointer picks one.
    /// </summary>
    private int? ShownIndex => _engaged ? _activeIndex ?? _defaultIndex : null;

    /// <summary>The tooltip payload of the active slice: that slice only.</summary>
    internal ChartTooltipPayload? ActivePayload => ActiveSlice is { } slice
        ? new ChartTooltipPayload(
            slice.HeaderLabel ?? slice.Label,
            new[] { new ChartTooltipItem(slice.Key, slice.Label, slice.Value, slice.Color) })
        : null;

    /// <summary>
    /// The text of the polite live region: the sector the tooltip describes, empty while the pie is
    /// at rest. The sectors are focusable and show their tooltip on focus, so keyboard and
    /// screen-reader users get the active slice announced even where the pointer tooltip is
    /// unreachable.
    /// </summary>
    internal string StatusText => ShowTooltip && ActiveSlice is { } slice ? SliceAriaLabel(slice) : string.Empty;

    /// <summary>
    /// The accessible name of one sector: its resolved slice label and formatted value, so a
    /// focusable sector is never announced as an unnamed graphic. A ring with a config key (a
    /// stacked pie) prefixes the ring label, the way its tooltip header does.
    /// </summary>
    /// <param name="slice">The drawn sector.</param>
    internal string SliceAriaLabel(PieSlice slice) =>
        slice.HeaderLabel is { Length: > 0 } header
            ? ShadcnLocalizer.Format("{0}: {1} {2}", header, slice.Label, ChartText.FormatValue(slice.Value))
            : ShadcnLocalizer.Format("{0} {1}", slice.Label, ChartText.FormatValue(slice.Value));

    /// <summary>The legend rows built from the slices and the config labels.</summary>
    internal IReadOnlyList<ChartLegendItem> LegendItems
    {
        get
        {
            var items = new List<ChartLegendItem>();
            foreach (var ring in Rings)
            {
                for (var i = 0; i < ring.Data.Count; i++)
                {
                    var datum = ring.Data[i];
                    items.Add(new ChartLegendItem(
                        datum.Key,
                        LabelFor(datum),
                        ColorFor(datum, i),
                        IconFor(datum)));
                }
            }

            return items;
        }
    }

    /// <summary>
    /// The tooltip position over the active slice, in percentages of the square pie box (the tooltip
    /// lives in that box, so the percentages are exact).
    /// </summary>
    internal string? TooltipStyle
    {
        get
        {
            if (ActiveSlice is not { } slice)
            {
                return null;
            }

            var point = ChartGeometry.PolarRecharts(
                CenterX,
                CenterY,
                (slice.InnerRadius + slice.OuterRadius) / 2,
                slice.Start + slice.Sweep / 2);
            var left = point.X / (CenterX * 2) * 100;
            var top = point.Y / (CenterY * 2) * 100;
            return $"--chart-tooltip-left: {ChartGeometry.Number(left)}%; " +
                   $"left: {ChartGeometry.Number(left)}%; top: {ChartGeometry.Number(top)}%; " +
                   "transform: translate(-50%, -50%)";
        }
    }

    /// <summary>
    /// The SVG <c>text</c> drawn over a doughnut: the bold value and its muted caption. Built as
    /// markup because Razor reserves the literal <c>text</c> tag for inline templates.
    /// </summary>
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
            var text = new System.Text.StringBuilder();
            text.Append("<text data-slot=\"chart-pie-label\" x=\"")
                .Append(ChartGeometry.Number(CenterX))
                .Append("\" y=\"")
                .Append(ChartGeometry.Number(CenterY))
                .Append("\" text-anchor=\"middle\" dominant-baseline=\"middle\">");
            if (value.Length > 0)
            {
                text.Append("<tspan x=\"")
                    .Append(ChartGeometry.Number(CenterX))
                    .Append("\" y=\"")
                    .Append(ChartGeometry.Number(CenterY))
                    .Append("\" class=\"fill-foreground text-3xl font-bold\">")
                    .Append(value)
                    .Append("</tspan>");
            }

            if (description.Length > 0)
            {
                text.Append("<tspan x=\"")
                    .Append(ChartGeometry.Number(CenterX))
                    .Append("\" y=\"")
                    .Append(ChartGeometry.Number(CenterY + 24))
                    .Append("\" class=\"fill-muted-foreground\">")
                    .Append(description)
                    .Append("</tspan>");
            }

            text.Append("</text>");
            return new MarkupString(text.ToString());
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // Parameters (data, series, radii) changed: rebuild the rings/slices on next access. Hover
        // only touches _activeIndex, so the geometry survives a pointer move.
        _rings = null;
        _slices = null;

        if (!_tooltipDefaultsApplied && DefaultIndex is int defaultIndex && defaultIndex >= 0 && defaultIndex < Slices.Count)
        {
            _tooltipDefaultsApplied = true;
            _defaultIndex = defaultIndex;
        }

        if (_activeIndex is int index && (index < 0 || index >= Slices.Count))
        {
            _activeIndex = null;
        }

        if (_defaultIndex is int fallback && (fallback < 0 || fallback >= Slices.Count))
        {
            _defaultIndex = null;
        }
    }

    /// <summary>The pointer entered the pie: the tooltip may now show (at the default slice first).</summary>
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

    /// <summary>The pointer left a sector (still over the pie): fall back to the default slice.</summary>
    private void DeactivateBand() => _activeIndex = null;

    /// <summary>The pointer left the pie or focus left it: nothing is shown at rest.</summary>
    private void Deactivate()
    {
        _engaged = false;
        _activeIndex = null;
    }

    private IReadOnlyList<PieSlice> BuildSlices()
    {
        var rings = Rings;
        var slices = new List<PieSlice>();
        var visualActive = ActiveIndex;
        var index = 0;
        for (var ringIndex = 0; ringIndex < rings.Count; ringIndex++)
        {
            var ring = rings[ringIndex];
            var total = 0d;
            foreach (var datum in ring.Data)
            {
                if (double.IsFinite(datum.Value) && datum.Value > 0)
                {
                    total += datum.Value;
                }
            }

            if (total <= 0)
            {
                continue;
            }

            var gap = double.IsFinite(ring.PaddingAngle) ? Math.Clamp(ring.PaddingAngle, 0, 89) : 0;
            var angle = 0d;
            for (var datumIndex = 0; datumIndex < ring.Data.Count; datumIndex++)
            {
                var datum = ring.Data[datumIndex];
                if (!double.IsFinite(datum.Value) || datum.Value <= 0)
                {
                    continue;
                }

                var sweep = datum.Value / total * 360;
                var start = angle + gap / 2;
                var paddedSweep = Math.Max(0, sweep - gap);
                var active = visualActive == index;
                var outer = ring.OuterRadius + (active ? ActiveOuterRadiusOffset : 0);
                var path = ChartGeometry.Sector(CenterX, CenterY, outer, ring.InnerRadius, start, paddedSweep);
                if (path.Length == 0)
                {
                    angle += sweep;
                    index++;
                    continue;
                }

                var halo = active && ShowActiveHalo
                    ? ChartGeometry.Sector(
                        CenterX,
                        CenterY,
                        outer + ActiveHaloOuterOffset,
                        outer + ActiveHaloInnerOffset,
                        start,
                        paddedSweep)
                    : null;

                var labelRadius = SliceLabelPosition == ChartPieLabelPosition.Inside
                    ? (ring.InnerRadius + outer) / 2
                    : outer + SliceLabelOffset;
                var anchor = ChartGeometry.PolarRecharts(CenterX, CenterY, labelRadius, start + paddedSweep / 2);
                var textAnchor = SliceLabelPosition == ChartPieLabelPosition.Inside
                    ? "middle"
                    : anchor.X < CenterX - 1 ? "end" : anchor.X > CenterX + 1 ? "start" : "middle";

                slices.Add(new PieSlice(
                    index,
                    ringIndex,
                    datum.Key,
                    LabelFor(datum),
                    RingLabel(ring),
                    datum.Value,
                    datum.Value / total,
                    ColorFor(datum, datumIndex),
                    start,
                    paddedSweep,
                    ring.InnerRadius,
                    outer,
                    path,
                    active,
                    halo,
                    anchor.X,
                    anchor.Y,
                    textAnchor));

                angle += sweep;
                index++;
            }
        }

        return slices;
    }

    private string LabelFor(ChartPieDatum datum) => Context?.LabelFor(datum.Key, datum.Label) ?? datum.Label;

    private string? RingLabel(PieRing ring) =>
        ring.Key is { Length: > 0 } key ? Context?.LabelFor(key, key) ?? key : null;

    private string ColorFor(ChartPieDatum datum, int index) =>
        Context?.ResolveColor(null, datum.Key, index) ?? $"var(--chart-{index % 5 + 1})";

    private RenderFragment? IconFor(ChartPieDatum datum) => Context?.IconFor(datum.Key);

    /// <summary>The public label model of a slice, handed to <see cref="SliceLabelContent"/>.</summary>
    internal ChartPieLabel PublicLabel(PieSlice slice) =>
        new(slice.Index, slice.Key, slice.Label, slice.Value, slice.Percent, slice.LabelX, slice.LabelY,
            slice.TextAnchor, SliceLabelFontSize);

    /// <summary>The text of a built-in slice label, per <see cref="SliceLabels"/>.</summary>
    internal string SliceText(PieSlice slice) => SliceLabels switch
    {
        ChartPieLabelMode.Name => slice.Label,
        ChartPieLabelMode.Percent => (slice.Percent * 100).ToString("0.#", ShadcnLocalizer.CurrentCulture) + "%",
        _ => ChartGeometry.TickLabel(slice.Value),
    };

    /// <summary>True when an outside slice label gets its connector line.</summary>
    internal bool ShowLabelLine =>
        SliceLabelLine ?? SliceLabelPosition == ChartPieLabelPosition.Outside;

    /// <summary>
    /// The SVG <c>text</c> of a built-in slice label, built as markup because Razor reserves the
    /// literal <c>text</c> tag.
    /// </summary>
    internal MarkupString SliceLabelMarkup(PieSlice slice)
    {
        var className = string.IsNullOrWhiteSpace(SliceLabelClassName) ? string.Empty : $" class=\"{SliceLabelClassName}\"";
        return new MarkupString(
            $"<text data-slot=\"chart-pie-slice-label\" x=\"{ChartGeometry.Number(slice.LabelX)}\" " +
            $"y=\"{ChartGeometry.Number(slice.LabelY)}\" text-anchor=\"{slice.TextAnchor}\" " +
            $"dominant-baseline=\"middle\" font-size=\"{ChartGeometry.Number(SliceLabelFontSize)}\" " +
            $"fill=\"{SliceLabelFill}\"{className}>" +
            System.Net.WebUtility.HtmlEncode(SliceText(slice)) +
            "</text>");
    }

    /// <summary>One ring of the pie with its resolved geometry.</summary>
    internal sealed record PieRing(
        int Index,
        string? Key,
        IReadOnlyList<ChartPieDatum> Data,
        double InnerRadius,
        double OuterRadius,
        double PaddingAngle);

    /// <summary>One drawn sector: its path, resolved colors/labels and the angle it covers.</summary>
    internal sealed record PieSlice(
        int Index,
        int RingIndex,
        string Key,
        string Label,
        string? HeaderLabel,
        double Value,
        double Percent,
        string Color,
        double Start,
        double Sweep,
        double InnerRadius,
        double OuterRadius,
        string Path,
        bool IsActive,
        string? HaloPath,
        double LabelX,
        double LabelY,
        string TextAnchor);


    private static string N(double value) => ChartGeometry.Number(value);

}
