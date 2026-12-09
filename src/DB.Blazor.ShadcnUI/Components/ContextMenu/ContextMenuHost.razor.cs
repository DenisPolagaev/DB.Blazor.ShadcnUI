namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Opt-in host for <see cref="ContextMenuService"/>: renders the current programmatic context menu at
/// the coordinates supplied by the service. Render it once in a layout next to the other hosts.
/// </summary>
public partial class ContextMenuHost
{


    private ContextMenu? _menu;
    private ContextMenuRequest? _lastRequest;
    private bool _disposed;

    /// <inheritdoc />
    protected override void OnInitialized() => Service.Changed += OnChanged;

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var menu = _menu;
        if (_disposed || menu is null || Service.Current is not { } request)
        {
            return;
        }

        // The root renders before it knows the coordinates; applying them after the render also
        // covers a second request while the menu is already open.
        if (ReferenceEquals(_lastRequest, request))
        {
            return;
        }

        _lastRequest = request;
        try
        {
            await menu.OpenAtAsync(request.X, request.Y);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            // The service hid the menu while the render was finishing.
        }
    }

    private void OnChanged()
    {
        if (_disposed)
        {
            return;
        }

        _lastRequest = null;
        try
        {
            _ = InvokeAsync(StateHasChanged);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            // The renderer is already gone; nothing to refresh.
        }
    }

    private async Task RunAsync(ContextMenuEntry entry)
    {
        if (entry.OnClick is { } onClick)
        {
            await onClick();
        }
    }

    /// <summary>An outside click or Escape closes the panel; mirror it into the service.</summary>
    private Task OnOpenChanged(bool open) => open ? Task.CompletedTask : Service.HideAsync();

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Service.Changed -= OnChanged;
    }

}
