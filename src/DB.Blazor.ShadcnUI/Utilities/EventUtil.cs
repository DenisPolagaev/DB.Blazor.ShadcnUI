using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Wraps an event handler in an <see cref="IHandleEvent"/> receiver so that invoking it does not
/// rerender the component.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="ComponentBase"/> calls <c>StateHasChanged</c> after every event handler it dispatches.
/// When a handler only performs a side effect (logging, a JS interop call, forwarding to a service)
/// the rerender is pure overhead - possibly the whole subtree. This is the utility the ASP.NET Core
/// rendering performance guidance recommends ("Avoid rerendering after handling events without
/// state changes"); the library itself keeps it for consumers because every handler in the port
/// does change state.
/// </para>
/// <para>
/// The delegates do not flow exceptions to <c>ErrorBoundary</c>: the exception is raised inside
/// <see cref="EventCallbackWorkItem.InvokeAsync"/> and never reaches
/// <c>ComponentBase.DispatchExceptionAsync</c> (see dotnet/aspnetcore#54543). Use the pattern for
/// handlers that cannot throw, or handle the exception inside the handler.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// &lt;button @onclick="EventUtil.AsNonRenderingEventHandler(LogClick)"&gt;Log&lt;/button&gt;
/// </code>
/// </example>
public static class EventUtil
{
    /// <summary>A handler that never rerenders the component, without event arguments.</summary>
    public static Action AsNonRenderingEventHandler(Action callback) =>
        new SyncReceiver(callback).Invoke;

    /// <summary>A handler that never rerenders the component, with event arguments.</summary>
    public static Action<TValue> AsNonRenderingEventHandler<TValue>(Action<TValue> callback) =>
        new SyncReceiver<TValue>(callback).Invoke;

    /// <summary>An async handler that never rerenders the component, without event arguments.</summary>
    public static Func<Task> AsNonRenderingEventHandler(Func<Task> callback) =>
        new AsyncReceiver(callback).Invoke;

    /// <summary>An async handler that never rerenders the component, with event arguments.</summary>
    public static Func<TValue, Task> AsNonRenderingEventHandler<TValue>(Func<TValue, Task> callback) =>
        new AsyncReceiver<TValue>(callback).Invoke;

    private abstract class ReceiverBase : IHandleEvent
    {
        /// <summary>Invokes the wrapped handler without calling <c>StateHasChanged</c>.</summary>
        public Task HandleEventAsync(EventCallbackWorkItem item, object? arg) => item.InvokeAsync(arg);
    }

    private sealed class SyncReceiver(Action callback) : ReceiverBase
    {
        public void Invoke() => callback();
    }

    private sealed class SyncReceiver<TValue>(Action<TValue> callback) : ReceiverBase
    {
        public void Invoke(TValue arg) => callback(arg);
    }

    private sealed class AsyncReceiver(Func<Task> callback) : ReceiverBase
    {
        public Task Invoke() => callback();
    }

    private sealed class AsyncReceiver<TValue>(Func<TValue, Task> callback) : ReceiverBase
    {
        public Task Invoke(TValue arg) => callback(arg);
    }
}
