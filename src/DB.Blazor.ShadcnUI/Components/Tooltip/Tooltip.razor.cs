using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Tooltip</c>. Radix keeps a tooltip open while the pointer is over the trigger or
/// over the content, and lets the pointer travel between the two through a grace area.
/// </summary>
/// <remarks>
/// The grace area is geometry, so it lives in <c>dp-shadcn.js</c>; the only state the root has to
/// keep is whether the pointer is currently over the content, which decides whether a pointer that
/// left the trigger may close the tooltip.
/// </remarks>
public partial class Tooltip : ShadcnFloatingRoot
{
    /// <summary>True while the pointer is over the tooltip content.</summary>
    public bool ContentHovered { get; private set; }

    /// <summary>Records the pointer entering/leaving the content (called from the hover bridge).</summary>
    public void SetContentHovered(bool hovered) => ContentHovered = hovered;

    /// <summary>The pointer left the trigger: stay open while the content is hovered.</summary>
    public Task HandleTriggerLeaveAsync() => ContentHovered ? Task.CompletedTask : CloseAsync();
}
