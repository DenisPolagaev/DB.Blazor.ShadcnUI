using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NavigationMenuLink : ShadcnComponent
{
    [CascadingParameter] private INavigationMenuContext? Root { get; set; }

    /// <summary>Link target.</summary>
    [Parameter]
    public string? Href { get; set; }

    /// <summary>Marks the current page (Radix <c>active</c>): <c>data-active=""</c> + <c>aria-current="page"</c>.</summary>
    [Parameter]
    public bool Active { get; set; }

    /// <summary>The link label.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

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
