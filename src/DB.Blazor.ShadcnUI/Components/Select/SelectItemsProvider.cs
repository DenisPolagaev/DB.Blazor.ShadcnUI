namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Loads options for a server-backed <see cref="Select{TItem}"/>. It has the same shape as
/// <see cref="ComboboxItemsProvider{TItem}"/> so an existing provider can be reused unchanged.
/// </summary>
/// <typeparam name="TItem">The option type.</typeparam>
/// <param name="query">Search text and page window.</param>
/// <param name="cancellationToken">Cancelled when a newer search replaces this request or the component is disposed.</param>
public delegate Task<ComboboxItemsResult<TItem>> SelectItemsProvider<TItem>(
    ComboboxItemsQuery query,
    CancellationToken cancellationToken);
