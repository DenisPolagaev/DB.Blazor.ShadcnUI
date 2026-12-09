using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarHeader : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
