using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ChartTooltipContent : ShadcnComponent
{
    /// <summary>
    /// The port of <c>ChartTooltipContent</c>: the tooltip body with the category label, one row per
    /// series, a dot/line/dashed color indicator and the formatted value.
    /// </summary>
    /// <remarks>
    /// In the TypeScript source Recharts passes <c>active</c> and <c>payload</c> into the content
    /// component. The port exposes the same two parameters; the chart resolves the series labels
    /// and colors against the config before handing the payload over.
    /// </remarks>
    [CascadingParameter]
    private ChartContext? Context { get; set; }

    /// <summary>Whether the tooltip is visible; <see langword="false"/> renders nothing.</summary>
    [Parameter]
    public bool Active { get; set; }

    /// <summary>The active category: a label and one item per series with a value.</summary>
    [Parameter]
    public ChartTooltipPayload? Payload { get; set; }

    /// <summary>
    /// The tooltip header. When it is <see langword="null"/> the payload label is used; a label
    /// that is itself a config key is resolved through <see cref="ChartConfig"/> like the source does.
    /// </summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>The indicator style: <c>dot</c> (default), <c>line</c> or <c>dashed</c>.</summary>
    [Parameter]
    public ChartTooltipIndicator Indicator { get; set; } = ChartTooltipIndicator.Dot;

    /// <summary>Hides the tooltip header (Recharts' <c>hideLabel</c>).</summary>
    [Parameter]
    public bool HideLabel { get; set; }

    /// <summary>Hides the color indicator of every row.</summary>
    [Parameter]
    public bool HideIndicator { get; set; }

    /// <summary>Rewrites the header text before it is rendered.</summary>
    [Parameter]
    public Func<string, string>? LabelFormatter { get; set; }

    /// <summary>Uses a config key other than the series data key for the row labels.</summary>
    [Parameter]
    public string? NameKey { get; set; }

    /// <summary>The config key used for the header instead of the category label (Recharts' <c>labelKey</c>).</summary>
    [Parameter]
    public string? LabelKey { get; set; }

    /// <summary>Extra classes merged with the header's <c>font-medium</c>.</summary>
    [Parameter]
    public string? LabelClassName { get; set; }

    /// <summary>Overrides the color of every indicator (Recharts' <c>color</c> prop).</summary>
    [Parameter]
    public string? Color { get; set; }

    /// <summary>Replaces the body of a row, like Recharts' <c>formatter</c> render prop.</summary>
    [Parameter]
    public RenderFragment<ChartTooltipItem>? Formatter { get; set; }

    /// <summary>
    /// Formats a row value; <see langword="null"/> keeps <see cref="ChartText.FormatValue(double)"/>,
    /// the same format the hidden <see cref="ChartDataTable"/> and the <c>aria-label</c>s of the
    /// focusable marks use: up to three decimals with grouped thousands, so both ratios
    /// (<c>0.034</c>) and counts (<c>12,486</c>) read correctly. Pass a formatter for currency or
    /// compact numbers.
    /// </summary>
    [Parameter]
    public Func<double, string>? ValueFormatter { get; set; }

    private string? Classes => MergeClass("cn-chart-tooltip grid min-w-32 items-start");

    private string? LabelClasses => Cn.Merge("font-medium", LabelClassName);

    /// <summary>The source's <c>nestLabel</c>: a single non-dot row owns the header.</summary>
    private bool NestLabel => Payload is { } payload && payload.Items.Count == 1 && Indicator != ChartTooltipIndicator.Dot;

    private string? LabelText
    {
        get
        {
            if (HideLabel)
            {
                return null;
            }

            // Recharts: with a labelKey the header is that item's config label; otherwise the
            // category label itself may be a config key.
            var text = LabelKey is { Length: > 0 } labelKey
                ? Context?.Config.Find(labelKey)?.Label ?? labelKey
                : Label ?? Payload?.Label;
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            if (LabelKey is null && Context?.Config.Find(text) is { Label: { Length: > 0 } configured })
            {
                text = configured;
            }

            return LabelFormatter is { } formatter ? formatter(text) : text;
        }
    }

    private string? ItemClasses => Cn.Merge(
        "flex w-full flex-wrap items-stretch gap-2 [&>svg]:h-2.5 [&>svg]:w-2.5 [&>svg]:text-muted-foreground",
        Indicator == ChartTooltipIndicator.Dot ? "items-center" : null);

    private string? RowClasses => Cn.Merge(
        "flex flex-1 justify-between leading-none",
        NestLabel ? "items-end" : "items-center");

    private string? IndicatorClasses => Cn.Merge(
        "shrink-0 rounded-[2px] border-(--color-border) bg-(--color-bg)",
        Indicator switch
        {
            ChartTooltipIndicator.Line => "w-1",
            ChartTooltipIndicator.Dashed => "w-0 border-[1.5px] border-dashed bg-transparent",
            _ => "h-2.5 w-2.5",
        },
        NestLabel && Indicator == ChartTooltipIndicator.Dashed ? "my-0.5" : null);

    private string IndicatorStyle(ChartTooltipItem item)
    {
        var color = Color ?? item.Color;
        return $"--color-bg: {color}; --color-border: {color}";
    }

    private ChartConfigItem? ConfigFor(ChartTooltipItem item)
    {
        var key = NameKey ?? item.Key;
        var config = Context?.Config.Find(key);
        return config ?? (NameKey is not null ? Context?.Config.Find(item.Key) : null);
    }
}
