using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NavigationMenuList : ShadcnComponent
{
    [CascadingParameter] private INavigationMenuContext? Root { get; set; }

    /// <summary>The <c>NavigationMenuItem</c> children.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private string? Classes =>
        MergeClass("cn-navigation-menu-list group flex flex-1 list-none items-center justify-center");
}
