using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Base of the graph parts: the frame, corner, palette and body class every part in the graph family
/// renders with. The root <see cref="Graph"/> sets the values; a part can override them locally.
/// </summary>
public abstract class GraphComponentBase : ShadcnComponent
{
    /// <summary>The title, drawn as <c>[ TITLE ]</c> on the top edge. Empty drops it.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>The character drawn in the four corners.</summary>
    [Parameter]
    public string Corner { get; set; } = "+";

    /// <summary>The frame style.</summary>
    [Parameter]
    public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    /// <summary>The palette the part resolves its tones with.</summary>
    [Parameter]
    public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    /// <summary>Extra classes for the padded body, merged after the frame-aware padding.</summary>
    [Parameter]
    public string? BodyClass { get; set; }
}

/// <summary>
/// Base of the glyph-based graph parts: the frame surface plus the glyph ramp (a named set and the
/// custom overrides).
/// </summary>
public abstract class GraphGlyphComponentBase : GraphComponentBase
{
    /// <summary>The named glyph ramp; the part's default when omitted.</summary>
    [Parameter]
    public GraphGlyphSet? Glyphs { get; set; }

    /// <summary>Explicit glyph characters that override the named ramp.</summary>
    [Parameter]
    public IReadOnlyList<string>? CustomGlyphs { get; set; }
}
