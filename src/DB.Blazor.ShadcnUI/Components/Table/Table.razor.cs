using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Table : ShadcnPart
{
    /// <summary>
    /// Extra classes of the scroll wrapper (<c>table-container</c>), such as <c>overflow-visible</c>
    /// when a parent owns the scroll container. The <c>Class</c> parameter still lands on the table.
    /// </summary>
    [Parameter]
    public string? ContainerClass { get; set; }

    /// <summary>Inline style of the scroll wrapper (<c>table-container</c>), such as a max height.</summary>
    [Parameter]
    public string? ContainerStyle { get; set; }

    private string? Classes => MergeClass("cn-table");

    private string? ContainerClasses => Cx("cn-table-container", ContainerClass);
}
