namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The handle of one open dialog. The dialog component receives it as its <c>Dialog</c> parameter
/// and settles the waiting <see cref="IShadcnDialogService.ShowAsync{TDialog,TResult}"/> by calling
/// <see cref="Close(object?)"/> (a result) or <see cref="Cancel"/> (no result).
/// </summary>
/// <remarks>
/// Closing is idempotent: only the first call settles the result. Closing through the UI — Escape,
/// the overlay, the close button — calls <see cref="ResolveCancel"/> from the host, so the awaiting
/// caller always resumes instead of hanging.
/// </remarks>
public class DialogInstance
{
    private readonly TaskCompletionSource<object?> _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Raised by <see cref="Close(object?)"/> and <see cref="Cancel"/>: the host closes the panel.</summary>
    internal event Action? CloseRequested;

    /// <summary>
    /// The presentation options the dialog was opened with. The service fills this before the
    /// component is rendered, so a dialog can read its own size/side/close flags.
    /// </summary>
    public DialogOptions Options { get; internal set; } = new();

    /// <summary>True once the dialog has a result (including a cancellation).</summary>
    public bool IsClosed => _completion.Task.IsCompleted;

    /// <summary>The task the service awaits; completes with the result or <c>null</c>.</summary>
    internal Task<object?> WhenClosed => _completion.Task;

    /// <summary>Closes the dialog and returns <paramref name="result"/> to the caller.</summary>
    /// <param name="result">The result, <c>null</c> behaves like a cancellation.</param>
    public void Close(object? result) => Finish(result, requestClose: true);

    /// <summary>Closes the dialog without a result; the caller receives <c>null</c>.</summary>
    public void Cancel() => Finish(null, requestClose: true);

    /// <summary>
    /// Settles a still-pending dialog with <c>null</c> without asking the host to close it. Called
    /// when the panel closes through the UI or the host is disposed.
    /// </summary>
    internal void ResolveCancel() => Finish(null, requestClose: false);

    private void Finish(object? result, bool requestClose)
    {
        if (!_completion.TrySetResult(result))
        {
            return;
        }

        if (requestClose)
        {
            CloseRequested?.Invoke();
        }
    }
}

/// <summary>The typed handle of a dialog opened with <typeparamref name="TResult"/>.</summary>
/// <typeparam name="TResult">The result type the caller awaits.</typeparam>
public sealed class DialogInstance<TResult> : DialogInstance
{
    /// <summary>Closes the dialog and returns <paramref name="result"/> to the caller.</summary>
    /// <param name="result">The typed result.</param>
    public void Close(TResult result) => base.Close(result);

    /// <summary>Waits for the dialog to settle and returns the typed result.</summary>
    internal async Task<TResult?> GetResultAsync()
    {
        var result = await WhenClosed.ConfigureAwait(false);
        return result is TResult typed ? typed : default;
    }
}
