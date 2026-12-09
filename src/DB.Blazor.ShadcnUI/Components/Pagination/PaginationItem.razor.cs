using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PaginationItem : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
