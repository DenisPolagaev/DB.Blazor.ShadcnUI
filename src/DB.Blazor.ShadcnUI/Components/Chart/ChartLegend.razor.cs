using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ChartLegend : ShadcnComponent
{
    /// <summary>
    /// The port of shadcn/ui's <c>ChartLegend</c>: a presentational legend below (or above) the
    /// plot. The TypeScript component is Recharts' <c>Legend</c>; the port renders
    /// <see cref="ChartLegendContent"/> directly, with the rows supplied by the chart.
    /// </summary>
    /// <remarks>
    /// As a child of <see cref="Chart"/> or <see cref="ChartPie"/> the legend registers with its
    /// chart and uses the chart's own payload, exactly like Recharts feeding <c>payload</c> into
    /// the <c>content</c> render prop. A <see cref="Payload"/> supplied explicitly wins.
    /// </remarks>
    [CascadingParameter]
    private IChartSlotOwner? Owner { get; set; }

    /// <summary>The legend rows. When omitted inside a chart, the chart's series/slices are used.</summary>
    [Parameter]
    public IReadOnlyList<ChartLegendItem>? Payload { get; set; }

    /// <summary>
    /// Replaces <see cref="ChartLegendContent"/> with the consumer's markup, like Recharts'
    /// <c>content</c> render prop.
    /// </summary>
    [Parameter]
    public RenderFragment<IReadOnlyList<ChartLegendItem>>? Content { get; set; }

    /// <summary>Renders the config icon instead of the color swatch.</summary>
    [Parameter]
    public bool HideIcon { get; set; }

    /// <summary>Where the legend sits; the bottom alignment adds <c>pt-3</c>, the top one <c>pb-3</c>.</summary>
    [Parameter]
    public ChartLegendVerticalAlign VerticalAlign { get; set; } = ChartLegendVerticalAlign.Bottom;

    /// <summary>Uses a config key other than the row's own key for its label.</summary>
    [Parameter]
    public string? NameKey { get; set; }

    private IReadOnlyList<ChartLegendItem>? EffectivePayload => Payload ?? Owner?.LegendItems;

    /// <inheritdoc />
    protected override void OnParametersSet() => Owner?.RegisterLegend(this);
}
