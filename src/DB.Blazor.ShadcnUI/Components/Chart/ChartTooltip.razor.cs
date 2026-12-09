using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ChartTooltip
{
    /// <summary>
    /// The tooltip slot of a <see cref="Chart"/> or <see cref="ChartPie"/>. In the TypeScript source
    /// <c>ChartTooltip</c> is Recharts' <c>Tooltip</c> element with a <c>content</c> render prop; in
    /// the port the child is configuration only and the chart owns the absolutely positioned tooltip
    /// inside its container (outside the SVG, where it has to be to use normal HTML).
    /// </summary>
    /// <remarks>
    /// Give it a <see cref="Content"/> fragment to replace the default
    /// <see cref="ChartTooltipContent"/>, or only props (for example <see cref="HideLabel"/> or
    /// <see cref="Indicator"/>) to configure the default content. Without a <see cref="ChartTooltip"/>
    /// child the chart renders the default content with its own defaults.
    /// </remarks>
    [CascadingParameter]
    private IChartSlotOwner? Owner { get; set; }

    /// <summary>Replaces the default <see cref="ChartTooltipContent"/> with the consumer's markup.</summary>
    [Parameter]
    public RenderFragment<ChartTooltipPayload>? Content { get; set; }

    /// <summary>The indicator style of the default content (<c>dot</c>, <c>line</c> or <c>dashed</c>).</summary>
    [Parameter]
    public ChartTooltipIndicator Indicator { get; set; } = ChartTooltipIndicator.Dot;

    /// <summary>Hides the category label of the default content, like Recharts' <c>hideLabel</c>.</summary>
    [Parameter]
    public bool HideLabel { get; set; }

    /// <summary>Hides the color indicator of the default content.</summary>
    [Parameter]
    public bool HideIndicator { get; set; }

    /// <summary>Rewrites the category label before the default content renders it.</summary>
    [Parameter]
    public Func<string, string>? LabelFormatter { get; set; }

    /// <summary>Uses a config key other than the series data key for the row labels.</summary>
    [Parameter]
    public string? NameKey { get; set; }

    /// <summary>
    /// Recharts' <c>labelKey</c>: the config key used for the tooltip header instead of the
    /// category label.
    /// </summary>
    [Parameter]
    public string? LabelKey { get; set; }

    /// <summary>Extra classes merged with the tooltip header's <c>font-medium</c>.</summary>
    [Parameter]
    public string? LabelClassName { get; set; }

    /// <summary>
    /// Extra classes merged with the default content's root, like the demos' <c>w-[150px]</c>.
    /// </summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>
    /// Overrides the color of every indicator in the default content (Recharts'
    /// <c>ChartTooltipContent</c> <c>color</c> prop).
    /// </summary>
    [Parameter]
    public string? Color { get; set; }

    /// <summary>
    /// Replaces the body of each default-content row with the consumer's markup, like Recharts'
    /// <c>formatter</c> render prop.
    /// </summary>
    [Parameter]
    public RenderFragment<ChartTooltipItem>? Formatter { get; set; }

    /// <summary>
    /// Recharts' <c>cursor</c>: <see langword="true"/> (the default) draws the dashed category
    /// cursor line, <see langword="false"/> hides it (the demos pass <c>cursor={false}</c>).
    /// </summary>
    [Parameter]
    public bool Cursor { get; set; } = true;

    /// <summary>
    /// Recharts' <c>defaultIndex</c>: the category the chart shows while the pointer is over it but
    /// not over a category. The tooltip itself appears on hover or focus, not at rest.
    /// </summary>
    [Parameter]
    public int? DefaultIndex { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet() => Owner?.RegisterTooltip(this);
}
