using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>DropdownMenu</c> root. It owns the open state and the options shared by the
/// trigger and the panel.
/// </summary>
public partial class DropdownMenu : ShadcnFloatingRoot
{
    /// <summary>
    /// Treats the panel as modal: the page scroll is locked while it is open. Off by default,
    /// matching Radix's dropdown menu.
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
}
