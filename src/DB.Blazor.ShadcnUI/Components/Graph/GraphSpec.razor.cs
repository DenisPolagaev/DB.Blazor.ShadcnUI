using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphSpec : GraphComponentBase
{
    /// <summary>The label/value rows.</summary>
    [Parameter] public IReadOnlyList<GraphSpecRow> Rows { get; set; } = [];
}
