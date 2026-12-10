using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>Keeps the page in the browser's <c>localStorage</c>.</summary>
/// <remarks>
/// The default store of the studio: no backend, no registration, and the page survives a reload.
/// The document is stored as the same JSON the export produces, so a saved page can always be read
/// by hand.
/// </remarks>
public sealed class LocalStoragePageStore : IPageStore
{
    /// <summary>The key the builder uses by default.</summary>
    public const string DefaultKey = "db.shadcn.builder.page";

    private readonly IJSRuntime _js;

    /// <summary>Creates the store.</summary>
    /// <param name="js">The JS runtime of the host.</param>
    /// <param name="key">The storage key; <see cref="DefaultKey"/> when omitted.</param>
    public LocalStoragePageStore(IJSRuntime js, string key = DefaultKey)
    {
        _js = js ?? throw new ArgumentNullException(nameof(js));

        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("The storage key is required.", nameof(key));
        }

        Key = key;
    }

    /// <summary>The storage key.</summary>
    public string Key { get; }

    /// <inheritdoc />
    public async ValueTask<PageDocument?> LoadAsync(CancellationToken cancellationToken = default)
    {
        var json = await _js.InvokeAsync<string?>("localStorage.getItem", cancellationToken, Key);

        return PageDocumentJson.TryDeserialize(json, out var document) ? document : null;
    }

    /// <inheritdoc />
    public ValueTask SaveAsync(PageDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        return new ValueTask(_js.InvokeVoidAsync(
            "localStorage.setItem", cancellationToken, Key, PageDocumentJson.Serialize(document)).AsTask());
    }
}
