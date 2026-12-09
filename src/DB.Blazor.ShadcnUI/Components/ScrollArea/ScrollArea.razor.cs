using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ScrollArea : ShadcnComponent
{
    /// <summary>Scrollable content.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Renders the (native-backed) scrollbar element, like shadcn does.</summary>
    [Parameter] public bool ShowScrollBar { get; set; } = true;

    /// <summary>Scrollbar orientation.</summary>
    [Parameter] public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Vertical;

    /// <summary>
    /// Accessible name of the scroll viewport. When <c>null</c> (the default) the localized
    /// "Scroll area" string is used.
    /// </summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>ARIA role of the scroll viewport, <c>region</c> by default.</summary>
    [Parameter] public string Role { get; set; } = "region";

    private string? Classes => MergeClass("cn-scroll-area relative");

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Scroll area");
}
