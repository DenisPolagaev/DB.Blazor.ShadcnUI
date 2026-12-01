using System.Diagnostics.CodeAnalysis;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// One source of icon glyphs: the glue between the glyph slots the components render and the SVG a
/// particular icon package ships. <see cref="Components.IconLibraryProvider"/> cascades a set down
/// the tree, so a consumer can point a subtree at any package — one of the five sets shadcn/ui
/// generates from (<see cref="ShadcnBuiltInIconSet"/>) or their own.
/// </summary>
/// <remarks>
/// Components ask by the kebab-case slot name (<c>chevron-down</c>, <c>check</c>, …) and fall back to
/// the built-in Lucide glyph when <see cref="TryGet"/> returns <see langword="false"/>, so a set only
/// has to implement the glyphs it actually wants to change.
/// </remarks>
public interface IShadcnIconSet
{
    /// <summary>The set's name, for diagnostics and documentation (for example <c>lucide</c>).</summary>
    string Name { get; }

    /// <summary>The <c>width</c>/<c>height</c> an icon of this set renders when <c>Size</c> is omitted.</summary>
    string DefaultSize { get; }

    /// <summary>The class list the set puts on the <c>&lt;svg&gt;</c> of <paramref name="glyph"/>, or <see langword="null"/>.</summary>
    /// <param name="glyph">The kebab-case slot name, for example <c>chevron-down</c>.</param>
    string? GetClassName(string glyph);

    /// <summary>Looks <paramref name="glyph"/> up in this set.</summary>
    /// <param name="glyph">The kebab-case slot name, for example <c>chevron-down</c>.</param>
    /// <param name="data">The glyph, when the set has it.</param>
    /// <returns><see langword="true"/> when the set can render the glyph.</returns>
    bool TryGet(string glyph, [NotNullWhen(true)] out ShadcnGlyphData? data);
}

/// <summary>
/// The five icon sets shadcn/ui generates components for, exposed as <see cref="IShadcnIconSet"/>s:
/// Lucide, Tabler, Hugeicons, Phosphor and Remixicon. Each library is a singleton, so switching
/// libraries keeps the cascaded <see cref="ShadcnIconContext"/> stable.
/// </summary>
public sealed class ShadcnBuiltInIconSet : IShadcnIconSet
{
    private static readonly Dictionary<ShadcnIconLibrary, ShadcnBuiltInIconSet> Sets = CreateSets();

    private ShadcnBuiltInIconSet(ShadcnIconLibrary library) => Library = library;

    /// <summary>The Lucide set, shadcn/ui's default.</summary>
    public static ShadcnBuiltInIconSet Lucide => For(ShadcnIconLibrary.Lucide);

    /// <summary>The Tabler set.</summary>
    public static ShadcnBuiltInIconSet Tabler => For(ShadcnIconLibrary.Tabler);

    /// <summary>The Hugeicons set.</summary>
    public static ShadcnBuiltInIconSet Hugeicons => For(ShadcnIconLibrary.Hugeicons);

    /// <summary>The Phosphor set.</summary>
    public static ShadcnBuiltInIconSet Phosphor => For(ShadcnIconLibrary.Phosphor);

    /// <summary>The Remixicon set.</summary>
    public static ShadcnBuiltInIconSet Remixicon => For(ShadcnIconLibrary.Remixicon);

    /// <summary>Every built-in set, one per <see cref="ShadcnIconLibrary"/> value.</summary>
    public static IReadOnlyCollection<ShadcnBuiltInIconSet> All => Sets.Values;

    /// <summary>The set of <paramref name="library"/>; Lucide for a value no set covers.</summary>
    /// <param name="library">The built-in library.</param>
    public static ShadcnBuiltInIconSet For(ShadcnIconLibrary library) =>
        Sets.TryGetValue(library, out var set) ? set : Sets[ShadcnIconLibrary.Lucide];

    /// <summary>The built-in library this set renders.</summary>
    public ShadcnIconLibrary Library { get; }

    /// <inheritdoc />
    public string Name => Library switch
    {
        ShadcnIconLibrary.Tabler => "tabler",
        ShadcnIconLibrary.Hugeicons => "hugeicons",
        ShadcnIconLibrary.Phosphor => "phosphor",
        ShadcnIconLibrary.Remixicon => "remixicon",
        _ => "lucide",
    };

    /// <inheritdoc />
    public string DefaultSize => ShadcnIconData.DefaultSize(Library);

    /// <inheritdoc />
    public string? GetClassName(string glyph) =>
        ShadcnIconNames.TryParse(glyph, out var slot) ? ShadcnIconData.ClassName(Library, slot) : null;

    /// <inheritdoc />
    public bool TryGet(string glyph, [NotNullWhen(true)] out ShadcnGlyphData? data)
    {
        if (ShadcnIconNames.TryParse(glyph, out var slot))
        {
            data = ShadcnIconData.Get(Library, slot);
            return true;
        }

        data = null;
        return false;
    }

    private static Dictionary<ShadcnIconLibrary, ShadcnBuiltInIconSet> CreateSets()
    {
        var sets = new Dictionary<ShadcnIconLibrary, ShadcnBuiltInIconSet>();
        foreach (var library in Enum.GetValues<ShadcnIconLibrary>())
        {
            sets[library] = new ShadcnBuiltInIconSet(library);
        }

        return sets;
    }
}

/// <summary>Maps a glyph slot to and from the names the upstream icon packages use.</summary>
public static class ShadcnIconNames
{
    private static readonly Dictionary<string, ShadcnGlyph> Slots = CreateSlots();

    /// <summary>The kebab-case name of <paramref name="glyph"/>, for example <c>chevron-down</c>.</summary>
    /// <param name="glyph">The glyph slot.</param>
    public static string Name(ShadcnGlyph glyph) => ShadcnIconData.Name(glyph);

    /// <summary>
    /// Resolves a slot by its kebab-case name (<c>chevron-down</c>), its C# name (<c>ChevronDown</c>) or
    /// either without separators, ignoring case.
    /// </summary>
    /// <param name="name">The name to resolve.</param>
    /// <param name="glyph">The slot, when <paramref name="name"/> matches one.</param>
    public static bool TryParse(string? name, out ShadcnGlyph glyph)
    {
        glyph = default;
        return name is not null && Slots.TryGetValue(Normalize(name), out glyph);
    }

    /// <summary>A glyph name with its separators and case removed, so <c>chevron-down</c> equals <c>ChevronDown</c>.</summary>
    /// <param name="name">The name to normalize.</param>
    public static string Normalize(string name)
    {
        var characters = new char[name.Length];
        var length = 0;
        foreach (var character in name)
        {
            if (char.IsLetterOrDigit(character))
            {
                characters[length++] = char.ToLowerInvariant(character);
            }
        }

        return new string(characters, 0, length);
    }

    private static Dictionary<string, ShadcnGlyph> CreateSlots()
    {
        var slots = new Dictionary<string, ShadcnGlyph>(StringComparer.Ordinal);
        foreach (var glyph in Enum.GetValues<ShadcnGlyph>())
        {
            slots[Normalize(ShadcnIconData.Name(glyph))] = glyph;
            slots[Normalize(glyph.ToString())] = glyph;
        }

        return slots;
    }
}
