using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DrawerClose : ShadcnComponent
{
    [CascadingParameter] private Drawer? Root { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private Task CloseAsync() => Root?.CloseAsync() ?? Task.CompletedTask;
}
