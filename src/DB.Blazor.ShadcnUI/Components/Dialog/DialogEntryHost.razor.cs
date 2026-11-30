using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Renders one <see cref="DialogRequest"/> as a <see cref="ResponsiveDialog"/> and owns the
/// close/remove choreography of that request.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="DialogInstance.Close(object?)"/> and <see cref="DialogInstance.Cancel"/> raise
/// <see cref="DialogInstance.CloseRequested"/>, so the panel closes through
/// <see cref="ResponsiveDialog.CloseAsync"/> and plays the exit animation. A close that came from
/// the UI (Escape, overlay, close button) arrives through <c>OpenChanged(false)</c> instead.
/// </para>
/// <para>
/// Either path settles the caller immediately (<see cref="DialogInstance.ResolveCancel"/>) and only
/// then waits for the exit animation before removing the request, so the awaiting code resumes
/// without waiting for the animation.
/// </para>
/// </remarks>
public partial class DialogEntryHost : ComponentBase, IDisposable
{
    /// <summary>How long the panel may keep animating before the request is removed.</summary>
    private const int RemoveDelayMilliseconds = 160;

    private ResponsiveDialog? _dialog;
    private bool _open = true;
    private bool _completionScheduled;
    private bool _disposed;

    /// <summary>The request this host renders.</summary>
    [Parameter, EditorRequired]
    public DialogRequest Request { get; set; } = default!;

    /// <summary>The queue the request is removed from once the panel is gone.</summary>
    [Parameter, EditorRequired]
    public ShadcnDialogService Service { get; set; } = default!;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        Request.Dialog.CloseRequested += OnCloseRequested;

        // A request may be settled before it is ever rendered (a caller closing it in the same
        // tick); it still has to be removed, or it would stay in the queue forever.
        if (Request.Dialog.IsClosed)
        {
            _open = false;
            ScheduleCompletion();
        }
    }

    private void OnCloseRequested()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _ = InvokeAsync(CloseAnimatedAsync);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            // The renderer is already gone; Dispose settles the request.
        }
    }

    private async Task CloseAnimatedAsync()
    {
        if (_disposed || _dialog is null)
        {
            return;
        }

        try
        {
            await _dialog.CloseAsync();
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException or OperationCanceledException)
        {
            // The panel went away with the renderer; nothing left to animate.
        }
    }

    private Task OnOpenChangedAsync(bool open)
    {
        _open = open;
        if (!open)
        {
            ScheduleCompletion();
        }

        return Task.CompletedTask;
    }

    private void ScheduleCompletion()
    {
        if (_completionScheduled)
        {
            return;
        }

        _completionScheduled = true;
        _ = CompleteAsync();
    }

    private async Task CompleteAsync()
    {
        Request.Dialog.ResolveCancel();

        try
        {
            await Task.Delay(RemoveDelayMilliseconds);
        }
        catch (OperationCanceledException)
        {
            // There is no cancellation source; this only guards a torn-down host.
        }

        try
        {
            Service.Remove(Request);
        }
        catch (ObjectDisposedException)
        {
            // The circuit (and its scoped service) is gone.
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Request.Dialog.CloseRequested -= OnCloseRequested;

        // A request that never closed must not leave its caller awaiting forever.
        Request.Dialog.ResolveCancel();
        GC.SuppressFinalize(this);
    }
}
