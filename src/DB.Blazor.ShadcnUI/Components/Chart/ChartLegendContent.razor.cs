using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ChartLegendContent : ShadcnComponent
{
    /// <summary>
    /// The port of shadcn/ui's <c>ChartLegendContent</c>: centered rows of a color swatch (or the
    /// config icon) and the config label, with the source's <c>pb-3</c>/<c>pt-3</c> alignment.
    /// </summary>
    [CascadingParameter]
    private ChartContext? Context { get; set; }

    /// <summary>The legend rows; an empty payload renders nothing, like the source.</summary>
    [Parameter]
    public IReadOnlyList<ChartLegendItem>? Payload { get; set; }

    /// <summary>Hides the icons (the color swatch is always rendered).</summary>
    [Parameter]
    public bool HideIcon { get; set; }

    /// <summary>Where the legend sits; the bottom alignment adds <c>pt-3</c>, the top one <c>pb-3</c>.</summary>
    [Parameter]
    public ChartLegendVerticalAlign VerticalAlign { get; set; } = ChartLegendVerticalAlign.Bottom;

    /// <summary>Uses a config key other than the row's own key for its label.</summary>
    [Parameter]
    public string? NameKey { get; set; }

    private string? Classes => MergeClass(Cn.Join(
        "flex items-center justify-center gap-4",
        VerticalAlign == ChartLegendVerticalAlign.Top ? "pb-3" : "pt-3"));

    private ChartConfigItem? ConfigFor(ChartLegendItem item)
    {
        var key = NameKey ?? item.Key;
        var config = Context?.Config.Find(key);
        return config ?? (NameKey is not null ? Context?.Config.Find(item.Key) : null);
    }
}
