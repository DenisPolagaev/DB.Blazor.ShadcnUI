using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// One source of icon glyphs: the glue between the glyph slots the components render and the SVG a
/// particular icon package ships. <see cref="Components.IconLibraryProvider"/> cascades a set down
/// the tree, so a consumer can point a subtree at any package — one of the five sets shadcn/ui
/// generates from (<see cref="ShadcnBuiltInIconSet"/>, and the <c>DB.Blazor.ShadcnUI.Icons.*</c>
/// packages that add each set's full glyph library) or their own.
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
/// One of the five icon libraries shadcn/ui generates components for, backed by an optional embedded
/// resource with the library's full glyph set. The normalized slots (<c>more-horizontal</c>,
/// <c>check</c>, …) always resolve from the port's own table, so a component renders the same glyph
/// in every set; a name the slots do not cover (<c>activity</c>, <c>Activity01</c>, <c>search-line</c>)
/// resolves from the resource when one is attached — that is what the
/// <c>DB.Blazor.ShadcnUI.Icons.*</c> packages provide.
/// </summary>
public class ShadcnLibraryIconSet : IShadcnIconSet
{
    private readonly Assembly? _assembly;

    private readonly string? _resourceName;

    /// <summary>A set that resolves the normalized slots only.</summary>
    /// <param name="library">The built-in library.</param>
    protected ShadcnLibraryIconSet(ShadcnIconLibrary library) => Library = library;

    /// <summary>A set that resolves the normalized slots and the full glyph library of <paramref name="assembly"/>.</summary>
    /// <param name="library">The built-in library.</param>
    /// <param name="assembly">The assembly that embeds the glyph resource.</param>
    /// <param name="resourceName">The manifest resource name of the compressed glyph library.</param>
    public ShadcnLibraryIconSet(ShadcnIconLibrary library, Assembly assembly, string resourceName)
        : this(library)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceName);
        _assembly = assembly;
        _resourceName = resourceName;
    }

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
    /// <remarks>
    /// A normalized slot keeps the class list the set uses for it (<c>tabler-icon-dots</c> for
    /// <c>more-horizontal</c>); any other name gets the class list of the library's own icon name.
    /// </remarks>
    public string? GetClassName(string glyph)
    {
        if (ShadcnIconNames.TryParse(glyph, out var slot))
        {
            return ShadcnIconData.ClassName(Library, slot);
        }

        return _assembly is null ? null : ShadcnIconLibraryData.GetClassName(_assembly, _resourceName!, Library, glyph);
    }

    /// <inheritdoc />
    public bool TryGet(string glyph, [NotNullWhen(true)] out ShadcnGlyphData? data)
    {
        if (ShadcnIconNames.TryParse(glyph, out var slot))
        {
            data = ShadcnIconData.Get(Library, slot);
            return true;
        }

        if (_assembly is not null)
        {
            return ShadcnIconLibraryData.TryGet(_assembly, _resourceName!, Library, glyph, out data);
        }

        data = null;
        return false;
    }
}

/// <summary>
/// The five icon sets shadcn/ui generates components for, exposed as <see cref="IShadcnIconSet"/>s:
/// Lucide, Tabler, Hugeicons, Phosphor and Remixicon. Each library is a singleton, so switching
/// libraries keeps the cascaded <see cref="ShadcnIconContext"/> stable. These carry the port's own
/// glyph table (the slots its components render); install a <c>DB.Blazor.ShadcnUI.Icons.*</c>
/// package and pass its <c>All</c> set to render the whole library by name.
/// </summary>
public sealed class ShadcnBuiltInIconSet : ShadcnLibraryIconSet
{
    private static readonly Dictionary<ShadcnIconLibrary, ShadcnBuiltInIconSet> Sets = CreateSets();

    private ShadcnBuiltInIconSet(ShadcnIconLibrary library)
        : base(library)
    {
    }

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
