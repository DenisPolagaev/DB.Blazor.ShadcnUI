using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Drawer</c> root: a modal panel docked to an edge. The Blazor port reuses
/// <see cref="ShadcnModalRoot"/> for the open state, exposes the direction to the content and
/// lets the panel be swiped away in the direction it opened from.
/// </summary>
public partial class Drawer : ShadcnModalRoot
{
    /// <summary>The drawer is portalled by default, matching vaul.</summary>
    protected override bool PortalByDefault => true;

    /// <summary>Edge the drawer slides from (bottom by default).</summary>
    [Parameter]
    public DrawerDirection Direction { get; set; } = DrawerDirection.Bottom;

    /// <summary>
    /// Renders the grab handle the drawer can be swiped by; <see langword="true"/> by default to
    /// keep the handle earlier versions always showed on the bottom drawer.
    /// </summary>
    [Parameter]
    public bool ShowSwipeHandle { get; set; } = true;

    /// <summary>
    /// Optional snap points for a bottom drawer, as fractions of the viewport (values up to 1) or
    /// pixels (values above 1), matching Base UI's <c>snapPoints</c>. The first point is the initial
    /// height; dragging the handle up moves through the list and a <c>1</c> point opens the drawer
    /// to the full page.
    /// </summary>
    [Parameter]
    public IReadOnlyList<double>? SnapPoints { get; set; }

    /// <summary>The snap point the drawer opens at; the first <see cref="SnapPoints"/> entry by default.</summary>
    [Parameter]
    public double? DefaultSnapPoint { get; set; }

    /// <summary>
    /// When <see langword="true"/>, a drag moves to the adjacent snap point instead of letting the
    /// release velocity skip points (Base UI's <c>snapToSequentialPoints</c>).
    /// </summary>
    [Parameter]
    public bool SnapToSequentialPoints { get; set; }

    /// <summary>Raised when a drag settles on a different snap point.</summary>
    [Parameter]
    public EventCallback<double?> SnapPointChanged { get; set; }

    /// <summary>True when this drawer has snap points; only bottom drawers can expand upward.</summary>
    public bool HasSnapPoints =>
        Direction == DrawerDirection.Bottom && SnapPoints is { Count: > 0 };

    /// <summary><c>data-vaul-drawer-direction</c> value for the panel.</summary>
    public string DirectionValue => Direction switch
    {
        DrawerDirection.Top => "top",
        DrawerDirection.Right => "right",
        DrawerDirection.Left => "left",
        _ => "bottom",
    };

    /// <summary><c>data-swipe-direction</c> value: the direction the drawer is dismissed in.</summary>
    public string SwipeDirectionValue => Direction switch
    {
        DrawerDirection.Top => "up",
        DrawerDirection.Right => "right",
        DrawerDirection.Left => "left",
        _ => "down",
    };

    /// <summary><c>data-swipe-axis</c> value: <c>y</c> for top/bottom, <c>x</c> for the sides.</summary>
    public string SwipeAxisValue => Direction is DrawerDirection.Top or DrawerDirection.Bottom ? "y" : "x";

    /// <summary>Forwards a settled snap point to the consumer.</summary>
    internal Task NotifySnapPointChanged(double? value) => SnapPointChanged.InvokeAsync(value);
}
