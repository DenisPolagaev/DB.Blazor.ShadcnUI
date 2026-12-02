namespace DB.Blazor.ShadcnUI.Icons;

/// <summary>
/// The Tabler set with its whole glyph library. The components keep rendering the normalized
/// slots; <c>&lt;ShadcnIcon Name="..." /&gt;</c> also resolves Tabler's own icon names.
/// </summary>
public static class ShadcnTablerIcons
{
    /// <summary>The full Tabler set; pass it to <c>IconLibraryProvider.Set</c>.</summary>
    public static ShadcnLibraryIconSet All { get; } = new(
        ShadcnIconLibrary.Tabler,
        typeof(ShadcnTablerIcons).Assembly,
        "DB.Blazor.ShadcnUI.Icons.Tabler.Resources.tabler.dat");
}