using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphSpark : GraphGlyphComponentBase
{
    private IReadOnlyList<string> _points = [];

    /// <summary>The values, scaled to their maximum.</summary>
    [Parameter] public IReadOnlyList<double>? Values { get; set; }

    /// <summary>An alternative to <see cref="Values"/>: <c>"2 3 5 8"</c> or <c>"2,3,5,8"</c>.</summary>
    [Parameter] public string? ValuesText { get; set; }

    /// <summary>A caption under the strip.</summary>
    [Parameter] public string? Caption { get; set; }

    private IReadOnlyList<double> Data => Values ?? GraphData.Parse(ValuesText);

    protected override void OnParametersSet()
    {
        var data = Data;
        var ramps = GraphGlyphs.Resolve(Glyphs ?? GraphGlyphSet.Spark, CustomGlyphs);
        var max = data.Count == 0 ? 1d : Math.Max(data.Max(), 1d);
        _points = data.Select(value => GraphGlyphs.At(value, max, ramps)).ToArray();
    }

    private string ToneClass(int index)
    {
        var live = index == _points.Count - 1;
        return live
            ? GraphClasses.Tone(GraphTone.Primary, Palette)
            : GraphClasses.Tone(GraphTone.Secondary, Palette);
    }

    private string RevealStyle(int index)
    {
        var delay = Math.Min(index * 30, 280);
        var dim = Palette == GraphPalette.Mono && index != _points.Count - 1 ? "--graph-opacity:.4;" : null;
        return $"animation-delay:{delay}ms;{dim}";
    }
}
