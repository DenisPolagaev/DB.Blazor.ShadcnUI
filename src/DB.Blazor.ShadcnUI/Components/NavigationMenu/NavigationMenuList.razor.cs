using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NavigationMenuList : ShadcnPart
{
    [CascadingParameter] private INavigationMenuContext? Root { get; set; }

    private string? Classes =>
        MergeClass("cn-navigation-menu-list group flex flex-1 list-none items-center justify-center");
}
