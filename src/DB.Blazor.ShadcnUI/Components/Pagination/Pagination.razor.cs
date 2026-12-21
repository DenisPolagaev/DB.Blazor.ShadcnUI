using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Pagination : ShadcnPart
{
    /// <summary>
    /// Accessible name of the pagination landmark. When <c>null</c> (the default) the localized
    /// "pagination" string is used.
    /// </summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>ARIA role of the landmark, <c>navigation</c> by default.</summary>
    [Parameter] public string Role { get; set; } = "navigation";

    /// <summary>Data-driven entries rendered instead of <see cref="ShadcnPart.ChildContent"/>.</summary>
    [Parameter] public IReadOnlyList<PaginationEntry>? Items { get; set; }

    /// <summary>Replaces the default link rendering of each <see cref="Items"/> entry.</summary>
    [Parameter] public RenderFragment<PaginationEntry>? ItemTemplate { get; set; }

    /// <summary>Raised with the <see cref="PaginationEntry.Page"/> of a clicked entry that has a page number.</summary>
    [Parameter] public EventCallback<int> PageChanged { get; set; }

    private string? Classes => MergeClass("cn-pagination mx-auto flex w-full justify-center");

    private Task HandleEntryClickAsync(PaginationEntry entry) =>
        entry.Disabled || entry.Page is not { } page ? Task.CompletedTask : PageChanged.InvokeAsync(page);

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("pagination");
}
