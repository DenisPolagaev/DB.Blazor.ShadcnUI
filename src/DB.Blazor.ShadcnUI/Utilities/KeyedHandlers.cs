using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Caches one delegate per key for repeated elements whose handler depends on the element's data
/// (a calendar day, a table row, a pivot node). A lambda in markup allocates a closure on every
/// render, and Blazor cannot reuse the previous <c>EventCallback</c> when the delegate identity
/// changes. Building the handler once per key keeps a re-render allocation free.
/// </summary>
internal sealed class KeyedHandlers<TKey, TArgs>
    where TKey : notnull
{
    private readonly Dictionary<TKey, Action<TArgs>> _actions;
    private readonly Dictionary<TKey, Func<TArgs, Task>> _asyncHandlers;
    private Delegate? _actionHandler;
    private Delegate? _asyncHandler;

    /// <summary>Creates a cache using <paramref name="comparer"/> (or the default key comparer).</summary>
    public KeyedHandlers(IEqualityComparer<TKey>? comparer = null)
    {
        comparer ??= EqualityComparer<TKey>.Default;
        _actions = new Dictionary<TKey, Action<TArgs>>(comparer);
        _asyncHandlers = new Dictionary<TKey, Func<TArgs, Task>>(comparer);
    }

    /// <summary>A cached <see cref="Action{T}"/> that forwards the key and args to <paramref name="handler"/>.</summary>
    public Action<TArgs> ForAction(TKey key, Action<TKey, TArgs> handler)
    {
        if (!ReferenceEquals(_actionHandler, handler))
        {
            _actions.Clear();
            _actionHandler = handler;
        }

        if (_actions.TryGetValue(key, out var existing))
        {
            return existing;
        }

        Action<TArgs> created = args => handler(key, args);
        _actions[key] = created;
        return created;
    }

    /// <summary>A cached async callback that forwards the key and args to <paramref name="handler"/>.</summary>
    public Func<TArgs, Task> ForAsync(TKey key, Func<TKey, TArgs, Task> handler)
    {
        if (!ReferenceEquals(_asyncHandler, handler))
        {
            _asyncHandlers.Clear();
            _asyncHandler = handler;
        }

        if (_asyncHandlers.TryGetValue(key, out var existing))
        {
            return existing;
        }

        Func<TArgs, Task> created = args => handler(key, args);
        _asyncHandlers[key] = created;
        return created;
    }

    /// <summary>Drops every cached handler; call when the keyed item objects are replaced.</summary>
    public void Clear()
    {
        _actions.Clear();
        _asyncHandlers.Clear();
        _actionHandler = null;
        _asyncHandler = null;
    }
}

/// <summary>
/// Caches one <see cref="EventCallback{TValue}"/> per key for component parameters such as
/// <c>Button.OnClick</c>, where the callback has to be created through
/// <see cref="EventCallback.Factory"/>.
/// </summary>
internal sealed class KeyedEventCallbacks<TKey, TArgs>
    where TKey : notnull
{
    private readonly object _receiver;
    private readonly Dictionary<TKey, EventCallback<TArgs>> _callbacks;
    private readonly Dictionary<TKey, EventCallback<TArgs>> _asyncCallbacks;
    private Delegate? _handler;
    private Delegate? _asyncHandler;

    /// <summary>Creates the cache for callbacks owned by <paramref name="receiver"/>.</summary>
    public KeyedEventCallbacks(object receiver, IEqualityComparer<TKey>? comparer = null)
    {
        _receiver = receiver;
        comparer ??= EqualityComparer<TKey>.Default;
        _callbacks = new Dictionary<TKey, EventCallback<TArgs>>(comparer);
        _asyncCallbacks = new Dictionary<TKey, EventCallback<TArgs>>(comparer);
    }

    /// <summary>A cached callback that invokes the synchronous <paramref name="handler"/>.</summary>
    public EventCallback<TArgs> For(TKey key, Action<TKey, TArgs> handler)
    {
        if (!ReferenceEquals(_handler, handler))
        {
            _callbacks.Clear();
            _handler = handler;
        }

        if (_callbacks.TryGetValue(key, out var existing))
        {
            return existing;
        }

        EventCallback<TArgs> created = EventCallback.Factory.Create<TArgs>(
            _receiver,
            (Action<TArgs>)(args => handler(key, args)));
        _callbacks[key] = created;
        return created;
    }

    /// <summary>A cached callback that awaits the asynchronous <paramref name="handler"/>.</summary>
    public EventCallback<TArgs> ForAsync(TKey key, Func<TKey, TArgs, Task> handler)
    {
        if (!ReferenceEquals(_asyncHandler, handler))
        {
            _asyncCallbacks.Clear();
            _asyncHandler = handler;
        }

        if (_asyncCallbacks.TryGetValue(key, out var existing))
        {
            return existing;
        }

        EventCallback<TArgs> created = EventCallback.Factory.Create<TArgs>(
            _receiver,
            (Func<TArgs, Task>)(args => handler(key, args)));
        _asyncCallbacks[key] = created;
        return created;
    }

    /// <summary>Drops every cached callback; call when the keyed item objects are replaced.</summary>
    public void Clear()
    {
        _callbacks.Clear();
        _asyncCallbacks.Clear();
        _handler = null;
        _asyncHandler = null;
    }
}

/// <summary>Reference equality for class keys whose record value equality would be too expensive.</summary>
internal sealed class ReferenceComparer<T> : IEqualityComparer<T>
    where T : class
{
    /// <summary>The shared comparer instance.</summary>
    public static readonly ReferenceComparer<T> Instance = new();

    /// <inheritdoc />
    public bool Equals(T? x, T? y) => ReferenceEquals(x, y);

    /// <inheritdoc />
    public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
}

/// <summary>Reference equality for a pair of class keys (for example a row and a column).</summary>
internal sealed class ReferencePairComparer<TFirst, TSecond> : IEqualityComparer<(TFirst First, TSecond Second)>
    where TFirst : class
    where TSecond : class
{
    /// <summary>The shared comparer instance.</summary>
    public static readonly ReferencePairComparer<TFirst, TSecond> Instance = new();

    /// <inheritdoc />
    public bool Equals((TFirst First, TSecond Second) x, (TFirst First, TSecond Second) y) =>
        ReferenceEquals(x.First, y.First) && ReferenceEquals(x.Second, y.Second);

    /// <inheritdoc />
    public int GetHashCode((TFirst First, TSecond Second) obj) =>
        HashCode.Combine(
            RuntimeHelpers.GetHashCode(obj.First),
            RuntimeHelpers.GetHashCode(obj.Second));
}
