using System.Collections.Concurrent;
using System.Text;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// The C# equivalent of shadcn/ui's <c>cn()</c> helper: <c>clsx</c> (join, drop empties)
/// followed by <c>tailwind-merge</c> (the last class of a conflicting group wins).
/// </summary>
/// <remarks>
/// Every component merges its shadcn class list with the consumer's <c>Class</c> through this
/// helper, so <c>&lt;Button Class="h-12 px-8" /&gt;</c> really replaces the default height and
/// padding instead of appending a second, order-dependent declaration.
/// </remarks>
public static class Cn
{
    /// <summary>
    /// Upper bound of the merge memo. A component's own class list is a compile-time constant and
    /// the consumer's <c>Class</c> is either <see langword="null"/> or one of a handful of literals,
    /// so the working set is tiny; the cap only guards against a caller that builds a unique class
    /// string per row.
    /// </summary>
    private const int MergeCacheLimit = 4096;

    private static readonly ConcurrentDictionary<(string? Base, string? Class), string?> MergeCache = new();

    private static readonly ConcurrentDictionary<string, string?> BaseMergeCache = new(StringComparer.Ordinal);

    /// <summary>Joins the non-empty values with a single space (clsx semantics).</summary>
    /// <remarks>
    /// The single-value case returns the trimmed input directly (and <see cref="string.Trim()"/>
    /// returns the same instance when there is nothing to trim), so <c>Cx(constant, null)</c> — the
    /// shape of almost every inner-element class in a row/cell loop — allocates nothing. The
    /// previous implementation always built a <see cref="StringBuilder"/> and a new string.
    /// </remarks>
    public static string? Join(params string?[] values)
    {
        var first = -1;
        for (var index = 0; index < values.Length; index++)
        {
            if (!string.IsNullOrWhiteSpace(values[index]))
            {
                first = index;
                break;
            }
        }

        if (first < 0)
        {
            return null;
        }

        var hasMore = false;
        for (var index = first + 1; index < values.Length; index++)
        {
            if (!string.IsNullOrWhiteSpace(values[index]))
            {
                hasMore = true;
                break;
            }
        }

        if (!hasMore)
        {
            return values[first]!.Trim();
        }

        var builder = new StringBuilder(values[first]!.Length + 16);
        builder.Append(values[first]!.Trim());
        for (var index = first + 1; index < values.Length; index++)
        {
            var value = values[index];
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            builder.Append(' ').Append(value.Trim());
        }

        return builder.ToString();
    }

    /// <summary>Joins and then resolves Tailwind conflicts, last declaration wins.</summary>
    public static string? Merge(params string?[] values) => TwMerge.Merge(Join(values));

    /// <summary>
    /// Joins the base class list with the consumer's <paramref name="className"/> and resolves the
    /// conflicts.
    /// </summary>
    /// <remarks>
    /// The join + tailwind-merge pair is memoized: a component recomputes its class list on every
    /// render (the <c>Classes</c> property in the markup), while the input is stable for the
    /// lifetime of the app. Without the memo the table/svg internals spend microseconds and tens of
    /// kilobytes of garbage per instance per render; with it a repeat render costs a dictionary
    /// probe and allocates nothing.
    /// </remarks>
    public static string? Merge(string? baseClasses, string? className)
    {
        if (baseClasses is null && className is null)
        {
            return null;
        }

        if (className is null)
        {
            return MergeBase(baseClasses);
        }

        if (MergeCache.TryGetValue((baseClasses, className), out var cached))
        {
            return cached;
        }

        if (MergeCache.Count >= MergeCacheLimit)
        {
            MergeCache.Clear();
        }

        var merged = TwMerge.Merge(Join(baseClasses, className));
        MergeCache[(baseClasses, className)] = merged;
        return merged;
    }

    private static string? MergeBase(string? baseClasses)
    {
        if (baseClasses is null)
        {
            return null;
        }

        if (BaseMergeCache.TryGetValue(baseClasses, out var cached))
        {
            return cached;
        }

        if (BaseMergeCache.Count >= MergeCacheLimit)
        {
            BaseMergeCache.Clear();
        }

        var merged = TwMerge.Merge(Join(baseClasses, null));
        BaseMergeCache[baseClasses] = merged;
        return merged;
    }
}
