using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarMenuSubItem : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
