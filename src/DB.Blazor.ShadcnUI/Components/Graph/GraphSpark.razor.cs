using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphSpark : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private IReadOnlyList<string> _points = [];

    /// <summary>The values, scaled to their maximum.</summary>
    [Parameter] public IReadOnlyList<double>? Values { get; set; }

    /// <summary>An alternative to <see cref="Values"/>: <c>"2 3 5 8"</c> or <c>"2,3,5,8"</c>.</summary>
    [Parameter] public string? ValuesText { get; set; }

    /// <summary>A caption under the strip.</summary>
    [Parameter] public string? Caption { get; set; }

    /// <summary>The glyph ramp. <see langword="null"/> uses the eight-level spark ramp.</summary>
    [Parameter] public GraphGlyphSet? Glyphs { get; set; }

    /// <summary>A custom ramp; wins over <see cref="Glyphs"/>.</summary>
    [Parameter] public IReadOnlyList<string>? CustomGlyphs { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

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
