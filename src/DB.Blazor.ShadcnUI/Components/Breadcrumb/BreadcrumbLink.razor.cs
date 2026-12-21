using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BreadcrumbLink : ShadcnPart
{
    /// <summary>Link target.</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>Renders a Blazor <c>NavLink</c> for <see cref="Href"/>.</summary>
    [Parameter] public bool NavLink { get; set; }

    /// <summary>The active class applied by <c>NavLink</c>; <c>"active"</c> by default.</summary>
    [Parameter] public string? ActiveClass { get; set; } = "active";

    /// <summary>How <c>NavLink</c> matches the current route; prefix matching by default.</summary>
    [Parameter] public NavLinkMatch Match { get; set; } = NavLinkMatch.Prefix;

    /// <summary>Replaces the default anchor with an arbitrary element or component.</summary>
    [Parameter] public RenderFragment<ShadcnSlotContext>? SlotTemplate { get; set; }

    private ShadcnSlotContext Slot => new(Classes, Style, "breadcrumb-link", href: Href);

    private string? Classes => MergeClass("cn-breadcrumb-link");
}
