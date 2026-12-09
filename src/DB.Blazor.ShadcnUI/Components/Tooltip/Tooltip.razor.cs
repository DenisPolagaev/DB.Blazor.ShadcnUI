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
    /// <summary>
    /// Prevents the trigger from opening the tooltip; a tooltip opened programmatically is closed
    /// on the next parameter update.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Renders the little arrow on the panel; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool Arrow { get; set; } = true;

    /// <summary>
    /// Keeps the tooltip open while the pointer travels to the content. When
    /// <see langword="false"/>, leaving the trigger closes it at once.
    /// </summary>
    [Parameter]
    public bool Interactive { get; set; } = true;

    /// <summary>
    /// Accessible name of the panel. The trigger references the content through
    /// <c>aria-describedby</c> when it is set.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>True while the pointer is over the tooltip content.</summary>
    public bool ContentHovered { get; private set; }

    /// <summary>Records the pointer entering/leaving the content (called from the hover bridge).</summary>
    public void SetContentHovered(bool hovered) => ContentHovered = hovered;

    /// <summary>The pointer left the trigger: stay open only while the content is hoverable and hovered.</summary>
    public Task HandleTriggerLeaveAsync() =>
        (Interactive && ContentHovered) ? Task.CompletedTask : CloseAsync();

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        // Disabling a tooltip that is already visible closes it instead of leaving a stale panel.
        if (Disabled && IsOpen)
        {
            _ = CloseAsync();
        }
    }
}
