using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Lazy, thread-safe access to the full glyph libraries the <c>DB.Blazor.ShadcnUI.Icons.*</c>
/// packages embed as compressed resources. A set is parsed the first time an icon is looked up by a
/// name the normalized slot table does not have, so an app that only renders the glyphs its
/// components use never pays for the full data.
/// </summary>
internal static partial class ShadcnIconLibraryData
{
    private const char Separator = '\u001F';

    private static readonly IReadOnlyDictionary<string, Entry> None = new Dictionary<string, Entry>();

    private static readonly ConcurrentDictionary<Key, Lazy<IReadOnlyDictionary<string, Entry>>> Glyphs = new();

    /// <summary>
    /// Looks an icon up by the name its library uses (<c>activity</c>, <c>search-line</c>,
    /// <c>Activity01</c>), ignoring separators and case.
    /// </summary>
    internal static bool TryGet(
        Assembly assembly,
        string resourceName,
        ShadcnIconLibrary library,
        string name,
        [NotNullWhen(true)] out ShadcnGlyphData? data)
    {
        if (GlyphsFor(assembly, resourceName, library).TryGetValue(ShadcnIconNames.Normalize(name), out var entry))
        {
            data = entry.Data;
            return true;
        }

        data = null;
        return false;
    }

    /// <summary>The class list of an icon, or <see langword="null"/> for a name the resource does not have.</summary>
    internal static string? GetClassName(Assembly assembly, string resourceName, ShadcnIconLibrary library, string name) =>
        GlyphsFor(assembly, resourceName, library).TryGetValue(ShadcnIconNames.Normalize(name), out var entry)
            ? ClassName(library, entry.Name)
            : null;

    private static IReadOnlyDictionary<string, Entry> GlyphsFor(Assembly assembly, string resourceName, ShadcnIconLibrary library) =>
        Glyphs.GetOrAdd(
            new Key(assembly, resourceName),
            key => new Lazy<IReadOnlyDictionary<string, Entry>>(
                () => Load(key.Assembly, key.ResourceName, library),
                LazyThreadSafetyMode.ExecutionAndPublication)).Value;

    private static IReadOnlyDictionary<string, Entry> Load(Assembly assembly, string resourceName, ShadcnIconLibrary library)
    {
        var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return None;
        }

        var glyphs = new Dictionary<string, Entry>(StringComparer.Ordinal);
        using (stream)
        using (var compressed = new DeflateStream(stream, CompressionMode.Decompress))
        using (var reader = new StreamReader(compressed, Encoding.UTF8))
        {
            while (reader.ReadLine() is { Length: > 0 } line)
            {
                var fields = line.Split(Separator);
                if (fields.Length != 4)
                {
                    continue;
                }

                glyphs[fields[0]] = new Entry(fields[1], Attributes(library, fields[2], fields[3]));
            }
        }

        return glyphs;
    }

    private sealed record Entry(string Name, ShadcnGlyphData Data);

    private readonly record struct Key(Assembly Assembly, string ResourceName);
}
