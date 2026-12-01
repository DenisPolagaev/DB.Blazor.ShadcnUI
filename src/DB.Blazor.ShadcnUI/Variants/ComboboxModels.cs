namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// How a <see cref="Combobox{TItem}"/> turns the typed text into the visible option list.
/// </summary>
public enum ComboboxFilterMode
{
    /// <summary>Filter the supplied <c>Items</c> locally by label (the default, no extra round trip).</summary>
    Client,

    /// <summary>The consumer owns filtering; the list renders <c>Items</c> as supplied and no local match runs.</summary>
    Manual,

    /// <summary>
    /// Ask <see cref="Combobox{TItem}.ItemsProvider"/> for every search term. The component debounces,
    /// cancels the previous request and ignores stale responses.
    /// </summary>
    Server,
}

/// <summary>A server-side combobox request (search text plus the page window).</summary>
/// <param name="Search">The current input text; empty when the list is opened before typing.</param>
/// <param name="Skip">Rows to skip; zero for the first page.</param>
/// <param name="Take">Maximum rows to return.</param>
public sealed record ComboboxItemsQuery(string Search, int Skip, int Take);

/// <summary>The result of <see cref="ComboboxItemsQuery"/>.</summary>
/// <typeparam name="TItem">The option type.</typeparam>
/// <param name="Items">The matching options, already in display order.</param>
/// <param name="TotalCount">Optional total number of matches; reserved for paging/“more” affordances.</param>
public sealed record ComboboxItemsResult<TItem>(IReadOnlyList<TItem> Items, int? TotalCount = null)
{
    /// <summary>An empty result.</summary>
    public static ComboboxItemsResult<TItem> Empty { get; } = new(Array.Empty<TItem>());
}

/// <summary>Loads options for a server-backed combobox.</summary>
/// <typeparam name="TItem">The option type.</typeparam>
/// <param name="query">Search text and page window.</param>
/// <param name="cancellationToken">Cancelled when a newer search replaces this request or the component is disposed.</param>
public delegate Task<ComboboxItemsResult<TItem>> ComboboxItemsProvider<TItem>(
    ComboboxItemsQuery query,
    CancellationToken cancellationToken);
