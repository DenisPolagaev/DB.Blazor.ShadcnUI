using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A submenu inside a dropdown: owns its open state, the hover timer that closes it when the
/// pointer leaves both the sub-trigger and the sub-content, and the two-phase close that lets the
/// exit animation run.
/// </summary>
public partial class DropdownMenuSub : ShadcnComponent
{
    private bool _open;
    private bool _closing;
    private bool _disposed;
    private int _closeVersion;
    private CancellationTokenSource? _close;

    /// <summary><see cref="DropdownMenuSubTrigger"/> and <see cref="DropdownMenuSubContent"/>.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>True when the submenu is open.</summary>
    public bool IsOpen => _open;

    /// <summary>True while the submenu is rendered — open, or playing its exit animation.</summary>
    public bool IsVisible => _open || _closing;

    /// <summary>The id of the renderless sub-trigger wrapper.</summary>
    public string TriggerId { get; private set; } = string.Empty;

    /// <summary>The id of the submenu panel.</summary>
    public string ContentId { get; private set; } = string.Empty;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        TriggerId = $"{ElementId}-trigger";
        ContentId = $"{ElementId}-content";
    }

    /// <summary>Opens the submenu.</summary>
    public Task ShowAsync()
    {
        CancelClose();
        if (_open && !_closing)
        {
            return Task.CompletedTask;
        }

        // Invalidates an in-flight CloseAsync so its delayed tail cannot close the reopened menu.
        _closeVersion++;
        _closing = false;
        _open = true;
        return InvokeAsync(StateHasChanged);
    }

    /// <summary>Closes the submenu with its exit animation.</summary>
    public async Task CloseAsync()
    {
        CancelClose();
        if (!_open || _closing)
        {
            return;
        }

        // `_open` goes false immediately so the panel renders data-state="closed" while
        // `_closing` keeps it mounted for the animation.
        var version = ++_closeVersion;
        _open = false;
        _closing = true;
        await InvokeAsync(StateHasChanged);
        await Task.Delay(150);
        if (version != _closeVersion || _disposed)
        {
            return;
        }

        _closing = false;
        try
        {
            await InvokeAsync(StateHasChanged);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>Flips the submenu.</summary>
    public Task ToggleAsync() => _open ? CloseAsync() : ShowAsync();

    /// <summary>Closes the submenu after the hover grace period.</summary>
    public void ScheduleClose()
    {
        _close?.Cancel();
        _close?.Dispose();
        _close = new CancellationTokenSource();
        _ = CloseAfterAsync(_close.Token);
    }

    /// <summary>Cancels a scheduled close (the pointer entered the submenu).</summary>
    public void CancelClose()
    {
        _close?.Cancel();
        _close?.Dispose();
        _close = null;
    }

    private async Task CloseAfterAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(150, token);
            if (!token.IsCancellationRequested)
            {
                await CloseAsync();
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        _close?.Cancel();
        _close?.Dispose();
    }
}
