using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ContextMenuTrigger : ShadcnComponent
{
    [CascadingParameter] private ContextMenu? Root { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private Task HandleContextMenuAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs args) =>
        Root is null || Root.Disabled
            ? Task.CompletedTask
            : Root.OpenAtAsync(args.ClientX, args.ClientY);
}
