using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The edge a <see cref="Dock"/> is aligned to. Bottom and top docks lay their icons out
/// horizontally; left and right docks lay them out vertically.
/// </summary>
public enum DockPosition
{
    /// <summary>A horizontal bar aligned to the bottom edge (the Magic UI default).</summary>
    Bottom,

    /// <summary>A horizontal bar aligned to the top edge.</summary>
    Top,

    /// <summary>A vertical bar aligned to the left edge.</summary>
    Left,

    /// <summary>A vertical bar aligned to the right edge.</summary>
    Right,
}

/// <summary>One icon of a <see cref="Dock"/>.</summary>
/// <param name="Id">A stable identifier rendered as <c>data-id</c>; generated when omitted.</param>
/// <param name="Label">The accessible name and the tooltip text.</param>
/// <param name="Icon">The icon glyph rendered inside the trigger.</param>
/// <param name="Href">When set, the trigger renders an <c>&lt;a&gt;</c> instead of a <c>&lt;button&gt;</c>.</param>
/// <param name="OnClick">Raised when the trigger is clicked.</param>
/// <param name="Active">Marks the current destination and renders the active dot.</param>
/// <param name="Badge">A short badge rendered on the icon corner (a count, a state, an emoji).</param>
public sealed record DockItem(
    string? Id = null,
    string? Label = null,
    RenderFragment? Icon = null,
    string? Href = null,
    EventCallback OnClick = default,
    bool Active = false,
    string? Badge = null);

/// <summary>Maps <see cref="DockPosition"/> onto the names used by the markup and <c>dp-dock.js</c>.</summary>
public static class DockNames
{
    /// <summary><c>bottom</c>, <c>top</c>, <c>left</c> or <c>right</c>.</summary>
    public static string ToDataValue(this DockPosition position) => position switch
    {
        DockPosition.Top => "top",
        DockPosition.Left => "left",
        DockPosition.Right => "right",
        _ => "bottom",
    };

    /// <summary>True for the two vertical edges, whose icons magnify along the y axis.</summary>
    public static bool IsVertical(this DockPosition position) =>
        position is DockPosition.Left or DockPosition.Right;
}
