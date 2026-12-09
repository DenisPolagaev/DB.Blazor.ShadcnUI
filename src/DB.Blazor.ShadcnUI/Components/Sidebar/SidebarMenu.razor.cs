using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarMenu : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
