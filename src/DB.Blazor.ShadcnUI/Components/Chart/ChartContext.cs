using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The port of the TypeScript <c>ChartContext</c>: the chart config plus the chart id, cascaded by
/// <see cref="ChartContainer"/> to every chart primitive below it.
/// </summary>
/// <remarks>
/// React uses a context provider for the same job. The C# port keeps the id here as well because
/// <c>ChartStyle</c> scopes its custom properties with <c>[data-chart=chart-…]</c>: the engine and
/// any consumer-rendered primitive must be able to resolve the same selector.
/// </remarks>
public sealed class ChartContext
{
    /// <summary>Creates the context of one container.</summary>
    /// <param name="config">The chart config.</param>
    /// <param name="chartId">The value of the container's <c>data-chart</c> attribute.</param>
    public ChartContext(ChartConfig config, string chartId)
    {
        Config = config;
        ChartId = chartId;
    }

    /// <summary>The chart config of the container.</summary>
    public ChartConfig Config { get; }

    /// <summary>The container id, such as <c>chart-1f</c>.</summary>
    public string ChartId { get; }

    /// <summary>Looks a config item up by data key.</summary>
    /// <param name="key">A series or slice data key.</param>
    public ChartConfigItem? Find(string? key) => Config.Find(key);

    /// <summary>
    /// Resolves the label of a series: the config label, then <paramref name="fallback"/>.
    /// </summary>
    /// <param name="key">A series or slice data key.</param>
    /// <param name="fallback">The series' own label, usually its data key.</param>
    public string LabelFor(string? key, string fallback) => Find(key)?.Label ?? fallback;

    /// <summary>Resolves the icon of a series, if the config declares one.</summary>
    /// <param name="key">A series or slice data key.</param>
    public RenderFragment? IconFor(string? key) => Find(key)?.Icon;

    /// <summary>
    /// Resolves the color of a series the way the shadcn/ui demos reference it:
    /// the explicit series color, then the config color, then <c>var(--color-&lt;key&gt;)</c> for a
    /// theme-only config item (the <c>ChartStyle</c> block defines that variable), then
    /// <c>var(--chart-N)</c> with <c>N</c> derived from the series index.
    /// </summary>
    /// <param name="color">The series' own <see cref="ChartSeries.Color"/>, if any.</param>
    /// <param name="key">The series or slice data key.</param>
    /// <param name="index">The zero-based series index used for the <c>--chart-N</c> fallback.</param>
    public string ResolveColor(string? color, string? key, int index)
    {
        if (!string.IsNullOrWhiteSpace(color))
        {
            return color;
        }

        var item = Find(key);
        if (!string.IsNullOrWhiteSpace(item?.Color))
        {
            return item!.Color!;
        }

        if (item?.Theme is not null && !string.IsNullOrWhiteSpace(key))
        {
            return $"var(--color-{key})";
        }

        return $"var(--chart-{index % 5 + 1})";
    }
}
