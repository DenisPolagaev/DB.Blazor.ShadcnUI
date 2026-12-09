using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TableCell : ShadcnComponent
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Suppresses the browser's context menu on the cell. Used by <c>DataTable</c> when a
    /// <c>CellContextMenu</c> handler is attached; <c>false</c> by default, so an ordinary table
    /// cell keeps the native menu.
    /// </summary>
    [Parameter] public bool PreventContextMenu { get; set; }

    private string? Classes => MergeClass("cn-table-cell");
}
