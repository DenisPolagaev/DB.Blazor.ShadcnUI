namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Text direction of a subtree (<c>ltr</c> or <c>rtl</c>).</summary>
public enum ShadcnDirection
{
    /// <summary><c>ltr</c> (the default)</summary>
    Ltr,

    /// <summary><c>rtl</c></summary>
    Rtl,
}

/// <summary>Maps <see cref="ShadcnDirection"/> onto the exact strings shadcn/ui renders.</summary>
public static class DirectionNames
{
    /// <summary><c>ShadcnDirection</c> → <c>dir</c>.</summary>
    public static string ToDataValue(this ShadcnDirection value) => value == ShadcnDirection.Rtl ? "rtl" : "ltr";

    /// <summary>Parses a <c>dir</c> string; anything but <c>rtl</c> is <c>ltr</c>.</summary>
    public static ShadcnDirection ToDirection(this string? value) =>
        string.Equals(value, "rtl", StringComparison.OrdinalIgnoreCase) ? ShadcnDirection.Rtl : ShadcnDirection.Ltr;
}
