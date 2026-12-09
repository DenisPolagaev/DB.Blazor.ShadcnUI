using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarContent : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
