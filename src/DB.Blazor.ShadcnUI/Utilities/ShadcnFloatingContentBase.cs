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

    /// <summary>
    /// Flips the panel to the opposite side and shifts it along the cross axis when the preferred
    /// placement would leave the viewport; <see langword="true"/> by default.
    /// </summary>
    [Parameter]
    public bool AvoidCollisions { get; set; } = true;

    /// <summary>Minimum distance in pixels kept between the panel and the viewport edge (8 by default).</summary>
    [Parameter]
    public double CollisionPadding { get; set; } = 8;

    /// <summary>
    /// Keeps the panel pinned inside the viewport with <see cref="CollisionPadding"/> when the
    /// anchor scrolls away instead of letting it leave the screen (off by default).
    /// </summary>
    [Parameter]
    public bool Sticky { get; set; }
}
