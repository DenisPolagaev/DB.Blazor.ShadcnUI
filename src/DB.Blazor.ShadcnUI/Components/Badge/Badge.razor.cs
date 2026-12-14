using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Badge : ShadcnPart
{
    /// <summary>The visual variant, <see cref="BadgeVariant.Default"/> by default.</summary>
    [Parameter] public BadgeVariant Variant { get; set; } = BadgeVariant.Default;

    /// <summary>Presence of the subject; <c>null</c> renders the plain badge.</summary>
    [Parameter] public BadgeStatus? Status { get; set; }

    /// <summary>Render the coloured dot; only meaningful with <see cref="Status"/>.</summary>
    [Parameter] public bool Dot { get; set; } = true;

    /// <summary>Animate the dot (a slow <c>animate-pulse</c>), e.g. for a live connection.</summary>
    [Parameter] public bool Pulse { get; set; }

    /// <summary>
    /// Renders a trailing remove button. The badge stays in the DOM: the handler updates the
    /// consumer's collection and the badge disappears when that collection no longer contains it.
    /// </summary>
    [Parameter] public bool Removable { get; set; }

    /// <summary>Raised when the remove button is clicked.</summary>
    [Parameter] public EventCallback OnRemove { get; set; }

    /// <summary>Accessible name of the remove button; <see langword="null"/> uses the localized "Remove".</summary>
    [Parameter] public string? RemoveLabel { get; set; }

    private string? Classes => MergeClass(BadgeVariants.Get(Variant));

    private string? StatusValue => Status?.ToDataValue();

    private string? DotClasses => Cx("size-1.5 shrink-0 rounded-full", BadgeStatusNames.Dot(Status!.Value),
        Pulse ? "animate-pulse" : null);

    private string? AriaLabel => Status?.ToLabel();

    private string EffectiveRemoveLabel => RemoveLabel ?? ShadcnLocalizer.Get("Remove");

    private Task HandleRemoveAsync() => OnRemove.InvokeAsync();
}
