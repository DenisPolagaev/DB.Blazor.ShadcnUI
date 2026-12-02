namespace DB.Blazor.ShadcnUI.Icons;

/// <summary>
/// The Remixicon set with its whole glyph library. The components keep rendering the normalized
/// slots; <c>&lt;ShadcnIcon Name="..." /&gt;</c> also resolves Remixicon's own icon names.
/// </summary>
public static class ShadcnRemixiconIcons
{
    /// <summary>The full Remixicon set; pass it to <c>IconLibraryProvider.Set</c>.</summary>
    public static ShadcnLibraryIconSet All { get; } = new(
        ShadcnIconLibrary.Remixicon,
        typeof(ShadcnRemixiconIcons).Assembly,
        "DB.Blazor.ShadcnUI.Icons.Remixicon.Resources.remixicon.dat");
}