using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Badge : ShadcnComponent
{
    /// <summary>The visual variant, <see cref="BadgeVariant.Default"/> by default.</summary>
    [Parameter] public BadgeVariant Variant { get; set; } = BadgeVariant.Default;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Presence of the subject; <c>null</c> renders the plain badge.</summary>
    [Parameter] public BadgeStatus? Status { get; set; }

    /// <summary>Render the coloured dot; only meaningful with <see cref="Status"/>.</summary>
    [Parameter] public bool Dot { get; set; } = true;

    /// <summary>Animate the dot (a slow <c>animate-pulse</c>), e.g. for a live connection.</summary>
    [Parameter] public bool Pulse { get; set; }

    private string? Classes => MergeClass(BadgeVariants.Get(Variant));

    private string? DotClasses => Cx("size-1.5 shrink-0 rounded-full", BadgeStatusNames.Dot(Status!.Value),
        Pulse ? "animate-pulse" : null);

    private string AriaLabel => Status!.Value.ToLabel();
}
