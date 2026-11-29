namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Builds the precomputed class-list tables the <c>*Variants</c> classes expose.
/// </summary>
/// <remarks>
/// A variant getter is called from a component's <c>Classes</c> property, i.e. on every render of
/// every instance. Joining the base class list with the variant/size fragments there allocated a
/// <see cref="System.Text.StringBuilder"/> and a string per call; the table turns the whole thing
/// into one indexed array read. The table is built once, in the static constructor of the owner,
/// so the startup cost is a handful of joins.
/// </remarks>
internal static class VariantTable
{
    /// <summary>Builds a table of <c>factory(first, second)</c> results indexed by the enum values.</summary>
    public static string[,] Create<TFirst, TSecond>(Func<TFirst, TSecond, string> factory)
        where TFirst : struct, Enum
        where TSecond : struct, Enum
    {
        var firstValues = Enum.GetValues<TFirst>();
        var secondValues = Enum.GetValues<TSecond>();
        var table = new string[MaxIndex(firstValues) + 1, MaxIndex(secondValues) + 1];

        foreach (var first in firstValues)
        {
            foreach (var second in secondValues)
            {
                table[ToIndex(first), ToIndex(second)] = factory(first, second);
            }
        }

        return table;
    }

    /// <summary>Builds a table of <c>factory(value)</c> results indexed by the enum values.</summary>
    public static string[] Create<TValue>(Func<TValue, string> factory)
        where TValue : struct, Enum
    {
        var values = Enum.GetValues<TValue>();
        var table = new string[MaxIndex(values) + 1];

        foreach (var value in values)
        {
            table[ToIndex(value)] = factory(value);
        }

        return table;
    }

    /// <summary>
    /// Clamps an enum value onto a table bound. The guard keeps a cast such as
    /// <c>(ButtonSize)42</c> from throwing while staying branch-predictable and allocation free.
    /// </summary>
    public static int Index(int value, int length) => (uint)value < (uint)length ? value : 0;

    private static int MaxIndex<TValue>(TValue[] values)
        where TValue : struct, Enum
    {
        var max = 0;
        foreach (var value in values)
        {
            var index = ToIndex(value);
            if (index > max)
            {
                max = index;
            }
        }

        return max;
    }

    private static int ToIndex<TValue>(TValue value)
        where TValue : struct, Enum => (int)(object)value;
}
