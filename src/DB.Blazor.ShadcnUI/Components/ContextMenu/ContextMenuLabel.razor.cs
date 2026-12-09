using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ContextMenuLabel : ShadcnComponent
{
    /// <summary>Indents the label like an item with an indicator.</summary>
    [Parameter] public bool Inset { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-context-menu-label");
}
