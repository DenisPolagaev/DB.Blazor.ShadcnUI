using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Shared open state of a floating root (popover, tooltip, dropdown menu): controlled through
/// <c>Open</c>/<c>OpenChanged</c> (<c>@bind-Open</c>), uncontrolled with <c>DefaultOpen</c>.
/// </summary>
/// <remarks>
/// The controlled/uncontrolled state and the two-phase close live in <see cref="ShadcnOpenRoot"/>;
/// this type adds the anchor a floating panel can be positioned against and a shorter exit
/// animation (100 ms) than the modal default.
/// </remarks>
public abstract class ShadcnFloatingRoot : ShadcnOpenRoot
{
    /// <summary>
    /// The id of an explicit anchor element (<see cref="Components.PopoverAnchor"/>). When set the
    /// panel is positioned against it instead of the trigger, like Radix's <c>Popover.Anchor</c>.
    /// </summary>
    /// <remarks>
    /// Parameter so a programmatic host (<see cref="Components.TooltipService"/>) can point a
    /// tooltip at an existing page element without rendering a trigger of its own.
    /// </remarks>
    [Parameter]
    public string? AnchorId { get; set; }

    /// <summary>
    /// Sets the anchor from a part that owns the element (for example <c>PopoverAnchor</c> or a
    /// composition such as Cascader). Using a method keeps the parameter assignable from markup
    /// without BL0005 when a nested component updates it at runtime.
    /// </summary>
    /// <param name="anchorId">The anchor element id, or <c>null</c> to fall back to the trigger.</param>
    public void SetAnchorId(string? anchorId) => AnchorId = anchorId;

    /// <summary>How long the exit animation runs before the panel is removed (nova uses 100 ms).</summary>
    protected override int CloseAnimationMilliseconds => 100;
}
