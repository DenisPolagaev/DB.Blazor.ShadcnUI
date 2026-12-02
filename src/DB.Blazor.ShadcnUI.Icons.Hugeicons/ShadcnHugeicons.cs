namespace DB.Blazor.ShadcnUI.Icons;

/// <summary>
/// The Hugeicons set with its whole glyph library. The components keep rendering the normalized
/// slots; <c>&lt;ShadcnIcon Name="..." /&gt;</c> also resolves Hugeicons's own icon names.
/// </summary>
public static class ShadcnHugeicons
{
    /// <summary>The full Hugeicons set; pass it to <c>IconLibraryProvider.Set</c>.</summary>
    public static ShadcnLibraryIconSet All { get; } = new(
        ShadcnIconLibrary.Hugeicons,
        typeof(ShadcnHugeicons).Assembly,
        "DB.Blazor.ShadcnUI.Icons.Hugeicons.Resources.hugeicons.dat");
}