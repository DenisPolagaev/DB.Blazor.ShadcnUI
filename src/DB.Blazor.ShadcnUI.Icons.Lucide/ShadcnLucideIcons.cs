namespace DB.Blazor.ShadcnUI.Icons;

/// <summary>
/// The Lucide set with its whole glyph library. The components keep rendering the normalized
/// slots; <c>&lt;ShadcnIcon Name="..." /&gt;</c> also resolves Lucide's own icon names.
/// </summary>
public static class ShadcnLucideIcons
{
    /// <summary>The full Lucide set; pass it to <c>IconLibraryProvider.Set</c>.</summary>
    public static ShadcnLibraryIconSet All { get; } = new(
        ShadcnIconLibrary.Lucide,
        typeof(ShadcnLucideIcons).Assembly,
        "DB.Blazor.ShadcnUI.Icons.Lucide.Resources.lucide.dat");
}