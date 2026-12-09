using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Shared open state of a floating root (popover, tooltip, dropdown menu): controlled through
/// <c>Open</c>/<c>OpenChanged</c> (<c>@bind-Open</c>), uncontrolled with <c>DefaultOpen</c>.
/// </summary>
/// <remarks>
/// Like <see cref="ShadcnModalRoot"/>, closing is two-phase: the panel stays rendered with
/// <c>data-state="closed"</c> for the exit animation, then is removed.
/// </remarks>
public abstract class ShadcnFloatingRoot : ShadcnComponent, IDisposable
{
    private bool _internalOpen;
    private bool _closing;
    private bool _wasOpen;
    private bool _disposed;
    private CancellationTokenSource? _closeCancellation;

    /// <summary>Controlled open state.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Open change callback; when absent the root is uncontrolled.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Initial state of an uncontrolled root.</summary>
    [Parameter]
    public bool DefaultOpen { get; set; }

    /// <summary>
    /// Moves the rendered panel into <see cref="Container"/> (or <c>document.body</c>) after it
    /// renders; <see langword="false"/> by default, which keeps the in-place markup.
    /// </summary>
    /// <remarks>
    /// Opt-in and best-effort: the panel's content component calls the shared
    /// <c>portalToBody</c>/<c>restorePortal</c> module, so the flag only has an effect on panels
    /// wired for it (currently <c>TooltipContent</c> and <c>ContextMenuContent</c>;
    /// <c>PopoverContent</c> remains in place). The floating placement, outside-click handling and
    /// Escape continue to work wherever the panel lives in the DOM.
    /// </remarks>
    [Parameter]
    public bool Portal { get; set; }

    /// <summary>
    /// CSS selector of the portal target; <see langword="null"/> (the default) uses
    /// <c>document.body</c>. Ignored unless <see cref="Portal"/> is <see langword="true"/>; an
    /// unknown selector falls back to <c>document.body</c>.
    /// </summary>
    [Parameter]
    public string? Container { get; set; }

    /// <summary>Trigger + content.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>True when the panel is open.</summary>
    public bool IsOpen => OpenChanged.HasDelegate ? Open : _internalOpen;

    /// <summary>True while the panel is rendered — open, or playing its exit animation.</summary>
    public bool IsVisible => IsOpen || _closing;

    /// <summary>How long the exit animation runs before the panel is removed (nova uses 100 ms).</summary>
    protected virtual int CloseAnimationMilliseconds => 100;

    /// <summary>The id of the renderless trigger wrapper.</summary>
    public string TriggerId { get; private set; } = string.Empty;

    /// <summary>The id of the panel.</summary>
    public string ContentId { get; private set; } = string.Empty;

    /// <summary>
    /// The id of an explicit anchor element (<see cref="Components.PopoverAnchor"/>). When set the
    /// panel is positioned against it instead of the trigger, like Radix's <c>Popover.Anchor</c>.
    /// </summary>
    /// <remarks>
    /// Parameter so a programmatic host (<see cref="Components.TooltipService"/>) can point a
    /// tooltip at an existing page element without rendering a trigger of its own.
    /// </remarks>
    [Parameter]
    public string? AnchorId { get; set; }

    /// <summary>
    /// Sets the anchor from a part that owns the element (for example <c>PopoverAnchor</c> or a
    /// composition such as Cascader). Using a method keeps the parameter assignable from markup
    /// without BL0005 when a nested component updates it at runtime.
    /// </summary>
    /// <param name="anchorId">The anchor element id, or <c>null</c> to fall back to the trigger.</param>
    public void SetAnchorId(string? anchorId) => AnchorId = anchorId;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _internalOpen = DefaultOpen;
        TriggerId = $"{ElementId}-trigger";
        ContentId = $"{ElementId}-content";
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var open = IsOpen;
        // A controlled parent can set `Open = false` directly; start the same two-phase close so
        // the exit animation plays instead of the panel disappearing in one frame.
        if (_wasOpen && !open && !_closing)
        {
            _closing = true;
            StartCloseAnimation();
        }

        _wasOpen = open;
    }

    private void StartCloseAnimation()
    {
        _closeCancellation?.Cancel();
        _closeCancellation?.Dispose();
        _closeCancellation = new CancellationTokenSource();
        _ = CompleteCloseAsync(_closeCancellation.Token);
    }

    private async Task CompleteCloseAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(CloseAnimationMilliseconds, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (_disposed)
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

    /// <summary>Cancels a pending removal; the component is gone.</summary>
    public virtual void Dispose()
    {
        _disposed = true;
        _closeCancellation?.Cancel();
        _closeCancellation?.Dispose();
        _closeCancellation = null;
        GC.SuppressFinalize(this);
    }

    /// <summary>Opens the panel.</summary>
    public Task ShowAsync() => SetOpenAsync(true);

    /// <summary>Closes the panel (with the exit animation).</summary>
    public Task CloseAsync() => SetOpenAsync(false);

    /// <summary>Flips the panel.</summary>
    public Task ToggleAsync() => SetOpenAsync(!IsOpen);

    /// <summary>Sets the open state and notifies the consumer.</summary>
    public async Task SetOpenAsync(bool value)
    {
        if (value)
        {
            if (IsOpen && !_closing)
            {
                return;
            }

            _closing = false;
            _closeCancellation?.Cancel();
            _internalOpen = true;
            if (OpenChanged.HasDelegate)
            {
                Open = true;
            }

            await OpenChanged.InvokeAsync(true);
            await InvokeAsync(StateHasChanged);
            return;
        }

        if (!IsOpen || _closing)
        {
            return;
        }

        // `IsOpen` goes false at once (data-state="closed", the exit animation runs) while
        // `IsVisible` keeps the panel mounted until the animation delay elapses.
        _closing = true;
        _internalOpen = false;
        _wasOpen = false;
        if (OpenChanged.HasDelegate)
        {
            Open = false;
        }

        await OpenChanged.InvokeAsync(false);
        await InvokeAsync(StateHasChanged);

        _closeCancellation?.Cancel();
        _closeCancellation?.Dispose();
        _closeCancellation = new CancellationTokenSource();
        await CompleteCloseAsync(_closeCancellation.Token);
    }
}

