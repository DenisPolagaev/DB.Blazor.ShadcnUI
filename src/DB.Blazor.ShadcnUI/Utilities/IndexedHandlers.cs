namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Caches one event handler per index for the repeated elements a component renders in a loop
/// (<c>@onmouseover="() =&gt; Activate(index)"</c>).
/// </summary>
/// <remarks>
/// A lambda in markup allocates a closure per element on every render, and Blazor cannot reuse the
/// previous <c>EventCallback</c> because the delegate identity changes - the ASP.NET Core rendering
/// performance guidance lists this as a top cost for "many repeated elements". Building the
/// handlers once, and only rebuilding them when the item count changes, makes a re-render
/// allocation free while keeping the same behaviour.
/// </remarks>
internal sealed class IndexedHandlers
{
    private Action[] _handlers = Array.Empty<Action>();
    private Action<int>? _handler;
    private int _count = -1;

    /// <summary>The handlers for <paramref name="count"/> items, rebuilt only when needed.</summary>
    /// <param name="count">The number of repeated elements in the current render.</param>
    /// <param name="handler">The method each handler forwards its index to.</param>
    public Action[] For(int count, Action<int> handler)
    {
        if (_count == count && _handlers.Length == count && ReferenceEquals(_handler, handler))
        {
            return _handlers;
        }

        _count = count;
        _handler = handler;

        var handlers = count <= 0 ? Array.Empty<Action>() : new Action[count];
        for (var index = 0; index < handlers.Length; index++)
        {
            var captured = index;
            handlers[index] = () => handler(captured);
        }

        _handlers = handlers;
        return handlers;
    }
}
