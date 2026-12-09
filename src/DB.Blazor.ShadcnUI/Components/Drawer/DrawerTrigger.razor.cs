using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DrawerTrigger : ShadcnComponent
{
    [CascadingParameter] private Drawer? Root { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private Task OpenAsync() => Root?.ShowAsync() ?? Task.CompletedTask;
}
