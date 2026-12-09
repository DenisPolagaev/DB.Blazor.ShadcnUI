using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Popover</c> root. It owns the open state and the panel options shared by the
/// trigger and the content.
/// </summary>
public partial class Popover : ShadcnFloatingRoot
{
    /// <summary>
    /// Treats the panel as modal: the page scroll is locked while it is open and the panel exposes
    /// <c>aria-modal="true"</c>. Off by default, matching Radix's popover.
    /// </summary>
    [Parameter]
    public bool Modal { get; set; }

    /// <summary>
    /// Moves focus into the panel when it opens. On by default, matching the previous behaviour.
    /// </summary>
    [Parameter]
    public bool AutoFocus { get; set; } = true;

    /// <summary>Closes the panel on Escape; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool CloseOnEscape { get; set; } = true;

    /// <summary>Closes the panel when the pointer is pressed outside it; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool CloseOnOverlayClick { get; set; } = true;

    /// <summary>Inline <c>z-index</c> of the panel; 50 by default (the preset's <c>z-50</c>).</summary>
    [Parameter]
    public int ZIndex { get; set; } = 50;

    /// <summary>
    /// Prevents the trigger from opening the panel. The panel itself may still be opened
    /// programmatically through <see cref="ShadcnFloatingRoot.ShowAsync"/>.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Accessible name of the panel. When set, the content renders <c>role="dialog"</c> and
    /// <c>aria-label</c>.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }
}
