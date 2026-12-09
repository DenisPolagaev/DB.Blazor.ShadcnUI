namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Opt-in host for <see cref="TooltipService"/>: renders the current programmatic tooltip anchored
/// to the element id supplied by the service. Render it once in a layout next to the other hosts.
/// </summary>
public partial class TooltipHost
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
