using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Breadcrumb : ShadcnPart
{
    /// <summary>
    /// Accessible name of the navigation landmark. When <c>null</c> (the default) the localized
    /// "Breadcrumb" string is used.
    /// </summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>ARIA role of the landmark, <c>navigation</c> by default.</summary>
    [Parameter] public string Role { get; set; } = "navigation";

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("BreadcrumbNav");
}
