namespace DB.Blazor.ShadcnUI.Icons;

/// <summary>
/// The Phosphor set with its whole glyph library. The components keep rendering the normalized
/// slots; <c>&lt;ShadcnIcon Name="..." /&gt;</c> also resolves Phosphor's own icon names.
/// </summary>
public static class ShadcnPhosphorIcons
{
    /// <summary>The full Phosphor set; pass it to <c>IconLibraryProvider.Set</c>.</summary>
    public static ShadcnLibraryIconSet All { get; } = new(
        ShadcnIconLibrary.Phosphor,
        typeof(ShadcnPhosphorIcons).Assembly,
        "DB.Blazor.ShadcnUI.Icons.Phosphor.Resources.phosphor.dat");
}