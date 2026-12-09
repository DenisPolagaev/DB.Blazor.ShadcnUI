using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ContextMenuLabel : ShadcnPart
{
    /// <summary>Indents the label like an item with an indicator.</summary>
    [Parameter] public bool Inset { get; set; }

    private string? Classes => MergeClass("cn-context-menu-label");
}
