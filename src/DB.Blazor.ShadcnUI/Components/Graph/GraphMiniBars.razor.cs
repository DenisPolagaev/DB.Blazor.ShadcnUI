using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphMiniBars : ShadcnComponent
{
    private double _max = 1d;

    /// <summary>The column values.</summary>
    [Parameter] public IReadOnlyList<double> Values { get; set; } = [];

    /// <summary>The number of rows in each column.</summary>
    [Parameter] public int Height { get; set; } = 5;

    /// <summary>The tone of the filled cells.</summary>
    [Parameter] public GraphTone Tone { get; set; } = GraphTone.Primary;

    /// <summary>The fill glyph.</summary>
    [Parameter] public string Fill { get; set; } = "█";

    /// <summary>A base animation delay, in milliseconds.</summary>
    [Parameter] public int Delay { get; set; }

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    protected override void OnParametersSet() =>
        _max = Math.Max(Values.DefaultIfEmpty(1d).Max(), 1d);
}
