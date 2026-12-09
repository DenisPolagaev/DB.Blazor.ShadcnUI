using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphFunnel : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private double _max = 1d;
    private double _head = 1d;
    private (string Empty, string Mid, string Fill) _marks = ("-", "░", "█");

    /// <summary>The stages, top to bottom.</summary>
    [Parameter] public IReadOnlyList<GraphFunnelStep> Steps { get; set; } = [];

    /// <summary>The number of cells in a track.</summary>
    [Parameter] public int Ticks { get; set; } = 20;

    /// <summary>Highlight one stage and dim the Mid.</summary>
    [Parameter] public string? Stage { get; set; }

    [Parameter] public GraphGlyphSet? Glyphs { get; set; }

    [Parameter] public IReadOnlyList<string>? CustomGlyphs { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    protected override void OnParametersSet()
    {
        _marks = GraphGlyphs.TrackMarks(
            Glyphs is null ? CustomGlyphs : GraphGlyphs.Resolve(Glyphs.Value, CustomGlyphs),
            ("-", "░", "█"));
        _max = Math.Max(Steps.Select(step => step.Value).DefaultIfEmpty(1d).Max(), 1d);
        _head = Steps.Count > 0 && Steps[0].Value != 0 ? Steps[0].Value : 1d;
    }

    private string FilledClass(int index) => Palette == GraphPalette.Mono
        ? GraphClasses.Tone(GraphTone.Primary, Palette)
        : GraphClasses.Series(Palette, index);
}
