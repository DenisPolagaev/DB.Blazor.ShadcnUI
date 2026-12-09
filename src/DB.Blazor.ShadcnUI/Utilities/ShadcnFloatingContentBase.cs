using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of a non-modal floating panel: the placement parameters every popup exposes. A panel with a
/// different default (a tooltip on top, a combobox aligned to the start) sets it in its constructor,
/// before Blazor assigns the consumer's parameters.
/// </summary>
public abstract class ShadcnFloatingContentBase : ShadcnDismissableBase
{
    /// <summary>Preferred side: <c>top</c>, <c>right</c>, <c>bottom</c> or <c>left</c>.</summary>
    [Parameter]
    public string Side { get; set; } = "bottom";

    /// <summary>Alignment against the trigger: <c>start</c>, <c>center</c> or <c>end</c>.</summary>
    [Parameter]
    public string Align { get; set; } = "center";

    /// <summary>Gap in pixels between the trigger and the panel.</summary>
    [Parameter]
    public double SideOffset { get; set; } = 4;
}
