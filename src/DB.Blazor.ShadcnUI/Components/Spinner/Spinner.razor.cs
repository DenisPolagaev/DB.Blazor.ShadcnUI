using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Spinner : ShadcnComponent
{
    /// <summary>
    /// Accessible name of the busy indicator. When <c>null</c> (the default) the localized
    /// "Loading" string is used.
    /// </summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>ARIA role of the indicator, <c>status</c> by default.</summary>
    [Parameter] public string Role { get; set; } = "status";

    private string? Classes => MergeClass("size-4 animate-spin");

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("SpinnerLoading");
}
