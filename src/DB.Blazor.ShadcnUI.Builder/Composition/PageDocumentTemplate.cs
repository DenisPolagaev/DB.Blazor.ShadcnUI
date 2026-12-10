namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>
/// The starter page the builder opens with: the marketing blocks, plus one row of cards built from
/// the single components so the nesting model is visible from the first screen.
/// </summary>
/// <remarks>
/// A blank canvas is a bad first impression and a worse demo. The template is built from the
/// catalog, so it only ever contains entries the catalog actually ships - a custom catalog gets a
/// shorter or empty starter page instead of a broken one.
/// </remarks>
public static class PageDocumentTemplate
{
    private static readonly string[] Slugs =
    [
        "hero-01",
        "metrics-01",
        "feature-01",
        "pricing-01",
        "faq-01",
        "cta-01",
        "footer-01",
    ];

    /// <summary>Builds the starter page.</summary>
    /// <param name="catalog">The catalog to pick nodes from; the shipped one when omitted.</param>
    /// <param name="title">The page title.</param>
    public static PageDocument Create(BlockCatalog? catalog = null, string title = "Landing page")
    {
        var blocks = catalog ?? BlockCatalog.Default;
        var document = new PageDocument { Title = title };

        foreach (var slug in Slugs)
        {
            if (blocks.Find(slug) is not null)
            {
                document.Sections.Add(blocks.CreateSection(slug));
            }
        }

        if (CreateComponentRow(blocks) is { } row)
        {
            document.Sections.Insert(Math.Min(2, document.Sections.Count), row);
        }

        return document;
    }

    /// <summary>An empty page.</summary>
    /// <param name="title">The page title.</param>
    public static PageDocument Empty(string title = "Untitled page") => new() { Title = title };

    /// <summary>Two cards in a two-column grid, built from the single components.</summary>
    private static PageSection? CreateComponentRow(BlockCatalog catalog)
    {
        if (catalog.Find("layout:columns") is not { } columns)
        {
            return null;
        }

        var row = columns.CreateSection(catalog);
        row.Props["Columns"] = 2;

        if (Card(catalog, "Composed, not coded", "Every node is a real Blazor component with real parameters.") is { } first)
        {
            row.Children.Add(first);
        }

        if (Card(catalog, "Drop anything", "Blocks, components and layout containers nest freely.") is { } second)
        {
            row.Children.Add(second);
        }

        return row.Children.Count > 0 ? row : null;
    }

    private static PageSection? Card(BlockCatalog catalog, string title, string description)
    {
        if (catalog.Find("component:card") is not { } card)
        {
            return null;
        }

        // The Card preset already carries its header, title, description, content and footer; the
        // template only renames the copy it inserts.
        var node = card.CreateSection(catalog);

        SetText(node, "component:card-title", title);
        SetText(node, "component:card-description", description);

        return node;
    }

    private static void SetText(PageSection node, string slug, string text)
    {
        var target = Flatten(node).FirstOrDefault(child => string.Equals(child.Block, slug, StringComparison.Ordinal));

        if (target is not null)
        {
            target.Props["Text"] = text;
        }
    }

    private static IEnumerable<PageSection> Flatten(PageSection node)
    {
        yield return node;

        foreach (var child in node.Children)
        {
            foreach (var descendant in Flatten(child))
            {
                yield return descendant;
            }
        }
    }
}
