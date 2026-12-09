using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphCheckRow
{
    [Parameter, EditorRequired] public GraphCheckItem Entry { get; set; } = default!;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public bool Nested { get; set; }

    [Parameter] public int Delay { get; set; }
}
