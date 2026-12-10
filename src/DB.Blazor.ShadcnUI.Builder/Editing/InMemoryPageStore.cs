namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>Keeps the page in memory: tests, previews and hosts without JavaScript.</summary>
public sealed class InMemoryPageStore : IPageStore
{
    private string? _json;

    /// <summary>Creates an empty store.</summary>
    public InMemoryPageStore()
    {
    }

    /// <summary>Creates a store seeded with <paramref name="document"/>.</summary>
    /// <param name="document">The page to start from.</param>
    public InMemoryPageStore(PageDocument document)
    {
        _json = PageDocumentJson.Serialize(document ?? throw new ArgumentNullException(nameof(document)));
    }

    /// <summary>The number of saves, useful to assert a snapshot was written.</summary>
    public int SaveCount { get; private set; }

    /// <inheritdoc />
    public ValueTask<PageDocument?> LoadAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(PageDocumentJson.TryDeserialize(_json, out var document) ? document : null);

    /// <inheritdoc />
    public ValueTask SaveAsync(PageDocument document, CancellationToken cancellationToken = default)
    {
        _json = PageDocumentJson.Serialize(document ?? throw new ArgumentNullException(nameof(document)));
        SaveCount++;
        return ValueTask.CompletedTask;
    }
}
