using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarInset : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
