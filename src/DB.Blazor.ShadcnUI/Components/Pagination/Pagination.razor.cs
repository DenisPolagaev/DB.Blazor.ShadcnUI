using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Pagination : ShadcnComponent
{
    /// <summary>Pagination links and items.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Accessible name of the pagination landmark. When <c>null</c> (the default) the localized
    /// "pagination" string is used.
    /// </summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>ARIA role of the landmark, <c>navigation</c> by default.</summary>
    [Parameter] public string Role { get; set; } = "navigation";

    private string? Classes => MergeClass("cn-pagination mx-auto flex w-full justify-center");

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("pagination");
}
