using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ContextMenuPortal
{
    /// <summary>The portalled content.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }
}
