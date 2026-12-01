namespace DB.Blazor.ShadcnUI.Demo.Client.Docs;

/// <summary>
/// Looks up the public types a component page documents. The slug map itself is generated from the
/// library folder layout (<c>ComponentFamilies.g.cs</c>, see
/// <c>scripts/build-component-families.mjs</c>), so a page can never list a part that does not ship.
/// </summary>
public static partial class ComponentFamilies
{
    /// <summary>The family of <paramref name="slug"/>, root component first; empty when unknown.</summary>
    public static IReadOnlyList<Type> Resolve(string? slug) =>
        slug is not null && BySlug.TryGetValue(slug, out var types) ? types : [];
}
