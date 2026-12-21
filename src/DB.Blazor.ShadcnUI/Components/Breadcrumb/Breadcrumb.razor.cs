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

    /// <summary>Data-driven entries rendered instead of <see cref="ShadcnPart.ChildContent"/>.</summary>
    [Parameter] public IReadOnlyList<BreadcrumbEntry>? Items { get; set; }

    /// <summary>Replaces the default label rendering of each <see cref="Items"/> entry.</summary>
    [Parameter] public RenderFragment<BreadcrumbEntry>? ItemTemplate { get; set; }

    /// <summary>Renders a separator between <see cref="Items"/> entries (<see langword="true"/> by default).</summary>
    [Parameter] public bool ShowSeparators { get; set; } = true;

    /// <summary>Optional custom separator content used between <see cref="Items"/> entries.</summary>
    [Parameter] public RenderFragment? SeparatorTemplate { get; set; }

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("BreadcrumbNav");
}
