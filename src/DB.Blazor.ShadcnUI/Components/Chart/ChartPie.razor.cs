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
    private const double OuterRadius = 96;

    private int? _activeIndex;
    private ChartTooltip? _tooltipSlot;
    private ChartLegend? _legendSlot;
    private bool _tooltipDefaultsApplied;

    /// <summary>The slices, in drawing order.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<ChartPieDatum> Data { get; set; } = Array.Empty<ChartPieDatum>();

    /// <summary>
    /// The doughnut hole radius in the <c>200 × 200</c> coordinate system; <c>0</c> (the default)
    /// renders a full pie, a positive value a doughnut.
    /// </summary>
    [Parameter]
    public double InnerRadius { get; set; }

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

    /// <summary>Recharts' <c>defaultIndex</c>: the slice whose tooltip is active before the first hover.</summary>
    [Parameter]
    public int? DefaultIndex { get; set; }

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
        if (index >= 0 && index < Data.Count)
        {
            _activeIndex = index;
        }
    }

    /// <summary>The config-plus-id context of the surrounding <see cref="ChartContainer"/>.</summary>
    [CascadingParameter]
    private ChartContext? Context { get; set; }

    private string? RootClasses => MergeClass("relative flex h-full w-full flex-col");

    /// <summary>The sectors, each with its resolved color, label and SVG path.</summary>
    internal IReadOnlyList<PieSlice> Slices => BuildSlices();

    /// <summary>The slice under the pointer or focus, if any.</summary>
    internal PieSlice? ActiveSlice =>
        _activeIndex is int index ? Slices.FirstOrDefault(slice => slice.Index == index) : null;

    /// <summary>The tooltip payload of the active slice: that slice only.</summary>
    internal ChartTooltipPayload? ActivePayload => ActiveSlice is { } slice
        ? new ChartTooltipPayload(slice.Label, new[] { new ChartTooltipItem(slice.Key, slice.Label, slice.Value, slice.Color) })
        : null;

    /// <summary>The legend rows built from the slices and the config labels.</summary>
    internal IReadOnlyList<ChartLegendItem> LegendItems
    {
        get
        {
            var items = new ChartLegendItem[Data.Count];
            for (var i = 0; i < Data.Count; i++)
            {
                var datum = Data[i];
                items[i] = new ChartLegendItem(datum.Key, LabelFor(datum), ColorFor(datum, i), IconFor(datum));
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

            var mid = (slice.Start + slice.Sweep / 2 - 90) * Math.PI / 180;
            var left = (CenterX + OuterRadius * 0.6 * Math.Cos(mid)) / (CenterX * 2) * 100;
            var top = (CenterY + OuterRadius * 0.6 * Math.Sin(mid)) / (CenterY * 2) * 100;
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
        if (!_tooltipDefaultsApplied && DefaultIndex is int defaultIndex && defaultIndex >= 0 && defaultIndex < Data.Count)
        {
            _tooltipDefaultsApplied = true;
            _activeIndex = defaultIndex;
        }

        if (_activeIndex is int index && (index < 0 || index >= Data.Count))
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

    private IReadOnlyList<PieSlice> BuildSlices()
    {
        var total = 0d;
        foreach (var datum in Data)
        {
            if (double.IsFinite(datum.Value) && datum.Value > 0)
            {
                total += datum.Value;
            }
        }

        if (total <= 0)
        {
            return Array.Empty<PieSlice>();
        }

        var slices = new List<PieSlice>(Data.Count);
        var gap = double.IsFinite(PaddingAngle) ? Math.Clamp(PaddingAngle, 0, 89) : 0;
        var angle = 0d;
        for (var i = 0; i < Data.Count; i++)
        {
            var datum = Data[i];
            if (!double.IsFinite(datum.Value) || datum.Value <= 0)
            {
                continue;
            }

            var sweep = datum.Value / total * 360;
            var start = angle + gap / 2;
            var paddedSweep = Math.Max(0, sweep - gap);
            var path = ChartGeometry.Sector(CenterX, CenterY, OuterRadius, InnerRadius, start, paddedSweep);
            if (path.Length > 0)
            {
                slices.Add(new PieSlice(
                    i,
                    datum.Key,
                    LabelFor(datum),
                    datum.Value,
                    ColorFor(datum, i),
                    start,
                    paddedSweep,
                    path));
            }

            angle += sweep;
        }

        return slices;
    }

    private string LabelFor(ChartPieDatum datum) => Context?.LabelFor(datum.Key, datum.Label) ?? datum.Label;

    private string ColorFor(ChartPieDatum datum, int index) =>
        Context?.ResolveColor(null, datum.Key, index) ?? $"var(--chart-{index % 5 + 1})";

    private RenderFragment? IconFor(ChartPieDatum datum) => Context?.IconFor(datum.Key);

    /// <summary>One drawn sector: its path, resolved colors/labels and the angle it covers.</summary>
    internal sealed record PieSlice(
        int Index,
        string Key,
        string Label,
        double Value,
        string Color,
        double Start,
        double Sweep,
        string Path);
}
