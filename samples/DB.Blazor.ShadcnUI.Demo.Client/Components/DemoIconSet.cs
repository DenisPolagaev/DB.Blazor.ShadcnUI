using System.Diagnostics.CodeAnalysis;

namespace DB.Blazor.ShadcnUI.Demo.Client.Components;

/// <summary>
/// A documentation-only icon set. It proves <see cref="IShadcnIconSet"/> is the whole extension
/// point: 16×16 filled glyphs with its own class name, and only the slots it cares about — every
/// other glyph the components ask for falls back to Lucide.
/// </summary>
public sealed class DemoIconSet : IShadcnIconSet
{
    /// <summary>The instance the docs example passes to <c>IconLibraryProvider.Set</c>.</summary>
    public static readonly DemoIconSet Instance = new();

    /// <inheritdoc />
    public string Name => "demo";

    /// <inheritdoc />
    public string DefaultSize => "16";

    /// <inheritdoc />
    public string? GetClassName(string glyph) => TryGet(glyph, out _) ? "demo-icon" : null;

    /// <inheritdoc />
    public bool TryGet(string glyph, [NotNullWhen(true)] out ShadcnGlyphData? data)
    {
        data = glyph switch
        {
            "check" => new ShadcnGlyphData(
                "0 0 16 16",
                "currentColor",
                null,
                null,
                null,
                null,
                """<path d="M6.4 11.9 3 8.5l1.1-1.1 2.3 2.3 5.5-5.5L13 5.3z" />"""),
            "x" => new ShadcnGlyphData(
                "0 0 16 16",
                "currentColor",
                null,
                null,
                null,
                null,
                """<path d="M4 4l8 8m0-8-8 8" fill="none" stroke="currentColor" stroke-width="2" />"""),
            _ => null,
        };

        return data is not null;
    }
}
