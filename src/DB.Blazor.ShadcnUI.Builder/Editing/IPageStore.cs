namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>Where the builder keeps the page between visits.</summary>
/// <remarks>
/// The interface is deliberately tiny: the builder only needs "read the last page" and "write the
/// current one". An application stores the document wherever it already keeps data - a table, a
/// file, blob storage - and the studio does not care.
/// </remarks>
public interface IPageStore
{
    /// <summary>Reads the saved page.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page, or <c>null</c> when nothing was saved yet.</returns>
    ValueTask<PageDocument?> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>Writes the page.</summary>
    /// <param name="document">The page to save.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    ValueTask SaveAsync(PageDocument document, CancellationToken cancellationToken = default);
}
