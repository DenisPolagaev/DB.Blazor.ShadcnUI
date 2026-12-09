using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphStat : GraphComponentBase
{
    private int _columns = 1;

    /// <summary>The statistics.</summary>
    [Parameter] public IReadOnlyList<GraphStatItem> Items { get; set; } = [];

    protected override void OnParametersSet() =>
        _columns = Math.Clamp(Items.Count, 1, 4);

    private static string ColumnsClass(int count) => count switch
    {
        2 => "sm:grid-cols-2",
        3 => "sm:grid-cols-3",
        4 => "sm:grid-cols-4",
        _ => "sm:grid-cols-1",
    };
}
