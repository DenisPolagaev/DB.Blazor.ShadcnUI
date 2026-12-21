using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NavigationMenuLink : ShadcnPart
{
    [CascadingParameter] private INavigationMenuContext? Root { get; set; }

    /// <summary>Link target.</summary>
    [Parameter]
    public string? Href { get; set; }

    /// <summary>Marks the current page (Radix <c>active</c>): <c>data-active=""</c> + <c>aria-current="page"</c>.</summary>
    [Parameter]
    public bool Active { get; set; }

    /// <summary>Renders a Blazor <c>NavLink</c> for <see cref="Href"/> and applies <see cref="ActiveClass"/> on the current route.</summary>
    [Parameter]
    public bool NavLink { get; set; }

    /// <summary>The active class applied by <c>NavLink</c>; <c>"active"</c> by default.</summary>
    [Parameter]
    public string? ActiveClass { get; set; } = "active";

    /// <summary>How <c>NavLink</c> matches the current route; prefix matching by default.</summary>
    [Parameter]
    public NavLinkMatch Match { get; set; } = NavLinkMatch.Prefix;

    /// <summary>Replaces the default anchor with an arbitrary element or component.</summary>
    [Parameter]
    public RenderFragment<ShadcnSlotContext>? SlotTemplate { get; set; }

    private ShadcnSlotContext Slot => new(Classes, Style, "navigation-menu-link", href: Href, active: Active);

    // Radix's NavigationMenuLink dispatches `navigationMenu.rootContentDismiss`, which closes the
    // open item unless the click was prevented or used a modifier key.
    private async Task HandleClickAsync(MouseEventArgs args)
    {
        if (Root is null || args.CtrlKey || args.MetaKey)
        {
            return;
        }

        await Root.DismissAsync();
    }

    private string? Classes => MergeClass("cn-navigation-menu-link");
}
