using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Radix's <c>ContextMenu</c>: a menu opened at the pointer position on right click. The panel is
/// placed from the click coordinates (no JS), so it works inside any container.
/// </summary>
public partial class ContextMenu : ShadcnFloatingRoot
{
    private double _x;
    private double _y;

    /// <summary>Panel offset from the pointer, Radix's <c>sideOffset</c> (0 by default).</summary>
    [Parameter]
    public double Offset { get; set; }

    /// <summary>
    /// Treats the panel as modal: the page scroll is locked while it is open. Off by default,
    /// matching Radix's context menu.
    /// </summary>
    [Parameter]
    public bool Modal { get; set; }

    /// <summary>
    /// Wraps arrow-key navigation from the last item to the first and back; <see langword="true"/>
    /// by default, matching Radix and the previous behaviour.
    /// </summary>
    [Parameter]
    public bool Loop { get; set; } = true;

    /// <summary>Text direction of the panel: <c>ltr</c>, <c>rtl</c> or <see langword="null"/> for the document default.</summary>
    [Parameter]
    public string? Dir { get; set; }

    /// <summary>Prevents the trigger from opening the menu.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Accessible name of the menu panel, rendered as <c>aria-label</c>.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Left coordinate of the panel, in pixels.</summary>
    public double Left => _x + Offset;

    /// <summary>Top coordinate of the panel, in pixels.</summary>
    public double Top => _y + Offset;

    /// <summary>Opens the menu at the pointer position.</summary>
    /// <remarks>When the menu is already open the coordinates are updated and the panel re-renders.</remarks>
    public Task OpenAtAsync(double x, double y)
    {
        _x = x;
        _y = y;
        return IsOpen ? InvokeAsync(StateHasChanged) : ShowAsync();
    }
}
