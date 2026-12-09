using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ChartTooltipHost
{
    /// <summary>The chart that owns this tooltip (engine plumbing, not a consumer parameter).</summary>
    [Parameter]
    public Chart Owner { get; set; } = default!;

    /// <summary>The category-axis anchor; the other axis comes from the pointer in dp-chart.js.</summary>
    private string Css =>
        Owner.Layout == ChartLayout.Vertical
            ? $"--chart-tooltip-top: {ChartGeometry.Number(Owner.ActiveTooltipTopPercent)}%"
            : $"--chart-tooltip-left: {ChartGeometry.Number(Owner.ActiveTooltipPercent)}%";

    private string LayoutName => Owner.Layout == ChartLayout.Vertical ? "vertical" : "horizontal";
}
