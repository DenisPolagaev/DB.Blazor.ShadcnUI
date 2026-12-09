using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Marker : ShadcnPart
{
    /// <summary><c>default</c>, <c>separator</c> or <c>border</c>.</summary>
    [Parameter] public MarkerVariant Variant { get; set; } = MarkerVariant.Default;

    /// <summary>When set the marker renders as a link (shadcn's <c>asChild</c>).</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>When set the marker renders as a <c>&lt;button type="button"&gt;</c> (shadcn's <c>asChild</c>).</summary>
    [Parameter] public bool Button { get; set; }

    private string? Classes => MergeClass(MarkerVariants.Get(Variant));
}
