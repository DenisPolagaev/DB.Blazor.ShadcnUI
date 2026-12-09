using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphKpi : GraphGlyphComponentBase
{
    private IReadOnlyList<string> _points = [];

    /// <summary>The big value.</summary>
    [Parameter] public string Value { get; set; } = string.Empty;

    /// <summary>The label under the value.</summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>The muted hint beside the label, usually a delta.</summary>
    [Parameter] public string? Hint { get; set; }

    /// <summary>The sparkline values.</summary>
    [Parameter] public IReadOnlyList<double> Values { get; set; } = [];

    protected override void OnParametersSet()
    {
        var ramp = GraphGlyphs.Resolve(Glyphs ?? GraphGlyphSet.Spark, CustomGlyphs);
        var max = Values.DefaultIfEmpty(0d).Max();
        max = Math.Max(max, 1d);
        _points = Values.Select(value => GraphGlyphs.At(value, max, ramp)).ToArray();
    }
}
