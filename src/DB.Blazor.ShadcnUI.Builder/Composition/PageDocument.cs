namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>
/// A composed page: a title and an ordered list of <see cref="PageSection"/>s.
/// </summary>
/// <remarks>
/// The document is the whole state of the builder. It is intentionally free of block types,
/// components and delegates, so it survives JSON, a database round-trip and a version bump of the
/// component library: unknown blocks render a visible placeholder instead of failing the page.
/// </remarks>
public sealed class PageDocument
{
    /// <summary>The format version written into every document.</summary>
    public const string FormatVersion = "1";

    /// <summary>The document format version.</summary>
    public string Version { get; set; } = FormatVersion;

    /// <summary>The page title (the browser title and the document name).</summary>
    public string Title { get; set; } = "Untitled page";

    /// <summary>The sections in render order.</summary>
    public List<PageSection> Sections { get; set; } = [];
}
