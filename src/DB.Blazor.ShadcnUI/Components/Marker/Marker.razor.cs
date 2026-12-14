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

    /// <summary>
    /// Lifecycle of the marker: renders <c>data-status</c> and <c>aria-busy="true"</c> while
    /// <see cref="AiPartStatus.Running"/>. <see langword="null"/> (the default) renders neither.
    /// </summary>
    [Parameter] public AiPartStatus? Status { get; set; }

    private string? Classes => MergeClass(MarkerVariants.Get(Variant));
}
