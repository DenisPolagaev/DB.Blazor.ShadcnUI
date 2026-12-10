namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>
/// The registry the renderer and the palette work from: every block the builder can place.
/// </summary>
/// <remarks>
/// <see cref="Default"/> covers the blocks the library ships with editable content. An application
/// can pass its own catalog (for example to expose only the blocks a tenant may use) to
/// <see cref="PageRenderer"/> and <see cref="PageBuilder"/>; a section whose slug is missing from
/// the catalog renders a visible placeholder instead of breaking the page.
/// </remarks>
public sealed class BlockCatalog
{
    private static readonly Lazy<BlockCatalog> DefaultInstance = new(() => new BlockCatalog(
        DefaultBlocks.Create()
            .Concat(PageLayoutComponents.Create())
            .Concat(ComponentDescriptors.Create())));
    private readonly Dictionary<string, BlockDescriptor> _bySlug;

    /// <summary>Creates a catalog.</summary>
    /// <param name="blocks">The descriptors; slugs must be unique.</param>
    /// <exception cref="ArgumentException">A slug is declared twice.</exception>
    public BlockCatalog(IEnumerable<BlockDescriptor> blocks)
    {
        Blocks = blocks.ToArray();

        _bySlug = new Dictionary<string, BlockDescriptor>(Blocks.Count, StringComparer.Ordinal);

        foreach (var block in Blocks)
        {
            if (!_bySlug.TryAdd(block.Slug, block))
            {
                throw new ArgumentException($"The block slug '{block.Slug}' is declared twice.", nameof(blocks));
            }
        }

        Categories = Blocks.Select(block => block.Category).Distinct(StringComparer.Ordinal).ToArray();
    }

    /// <summary>The catalog of the shipped, editable blocks.</summary>
    public static BlockCatalog Default => DefaultInstance.Value;

    /// <summary>Every block, in catalog order.</summary>
    public IReadOnlyList<BlockDescriptor> Blocks { get; }

    /// <summary>The palette groups, in catalog order.</summary>
    public IReadOnlyList<string> Categories { get; }

    /// <summary>Finds a block by slug.</summary>
    /// <param name="slug">The slug stored in the page.</param>
    /// <returns>The descriptor, or <c>null</c> when the page references a block this catalog does not ship.</returns>
    public BlockDescriptor? Find(string? slug) =>
        string.IsNullOrEmpty(slug) ? null : _bySlug.GetValueOrDefault(slug);

    /// <summary>Finds a block by slug or throws.</summary>
    /// <param name="slug">The slug stored in the page.</param>
    /// <exception cref="KeyNotFoundException">No block has that slug.</exception>
    public BlockDescriptor Get(string slug) =>
        Find(slug) ?? throw new KeyNotFoundException($"The catalog has no block with the slug '{slug}'.");

    /// <summary>Creates the node (or the composite subtree) of <paramref name="slug"/>.</summary>
    /// <param name="slug">The block slug.</param>
    public PageSection CreateSection(string slug) => Get(slug).CreateSection(this);

    /// <summary>Filters the catalog for the palette search.</summary>
    /// <param name="query">Free text matched against the title, description, category and tags.</param>
    public IEnumerable<BlockDescriptor> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Blocks;
        }

        var term = query.Trim();

        return Blocks.Where(block =>
            block.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            block.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            block.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            block.Slug.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            block.Tags.Any(tag => tag.Contains(term, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Reports descriptor mistakes; see <see cref="BlockDescriptor.Validate"/>.</summary>
    public IReadOnlyList<string> Validate() => Blocks.SelectMany(block => block.Validate()).ToArray();
}
