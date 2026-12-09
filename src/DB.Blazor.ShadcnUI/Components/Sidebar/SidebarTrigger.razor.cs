using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarTrigger : ShadcnComponent
{
    [CascadingParameter] private SidebarProvider? Root { get; set; }

    /// <summary>Runs before the sidebar is toggled.</summary>
    [Parameter] public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> OnClick { get; set; }

    private async Task HandleClickAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs args)
    {
        await OnClick.InvokeAsync(args);
        if (Root is not null)
        {
            await Root.ToggleSidebarAsync();
        }
    }
}
