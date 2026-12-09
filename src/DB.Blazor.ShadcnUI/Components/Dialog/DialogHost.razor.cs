using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DialogHost
{
    private bool _disposed;

    /// <inheritdoc />
    protected override void OnInitialized() => Service.Changed += OnChanged;

    private void OnChanged()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _ = InvokeAsync(StateHasChanged);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            // The renderer is already gone; nothing to refresh.
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// A disposed host can no longer render: settle every still-pending request with <c>null</c> so
    /// no caller's <c>await</c> hangs (for example when the circuit or the layout goes away).
    /// </remarks>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Service.Changed -= OnChanged;

        foreach (var request in Service.Requests.ToArray())
        {
            request.Dialog.ResolveCancel();
        }
    }
}
