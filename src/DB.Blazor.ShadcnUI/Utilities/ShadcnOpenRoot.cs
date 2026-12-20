using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Shared controlled/uncontrolled open state of a floating or modal root (popover, menu, tooltip,
/// dialog, sheet): <c>Open</c>/<c>OpenChanged</c> for a controlled root, <c>DefaultOpen</c> for an
/// uncontrolled one.
/// </summary>
/// <remarks>
/// <para>
/// Closing is two-phase so the exit animation can play: the panel stays rendered with
/// <c>data-state="closed"</c> for <see cref="CloseAnimationMilliseconds"/> and only then is it
/// removed — the same lifecycle Radix gets from Presence.
/// </para>
/// <para>
/// A root notifies its parts through <see cref="StateChanged"/>. The parts rendered by the root
/// itself (the generated trigger/content of <c>Select</c> and <c>Combobox</c>) have no parameters
/// of their own, and Blazor skips a child component whose parameters did not change; the event is
/// what makes an open/close reach them.
/// </para>
/// </remarks>
public abstract class ShadcnOpenRoot : ShadcnComponent, IDisposable
{
    private bool _internalOpen;
    private bool _closing;
    private bool _wasOpen;
    private bool _portalSpecified;
    private bool _disposed;
    private CancellationTokenSource? _closeCancellation;

    /// <summary>Controlled open state (<c>@bind-Open</c>).</summary>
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
    /// renders; <see langword="false"/> by default, which keeps the in-place markup. A root whose
    /// <see cref="PortalByDefault"/> is <see langword="true"/> portals unless this is explicitly
    /// <see langword="false"/>.
    /// </summary>
    /// <remarks>
    /// Opt-in and best-effort: only a panel whose content component calls the shared
    /// <c>portalToBody</c>/<c>restorePortal</c> module is moved. Placement, outside-click handling
    /// and Escape continue to work wherever the panel lives in the DOM.
    /// </remarks>
    [Parameter]
    public bool Portal { get; set; }

    /// <summary>
    /// Whether this root portals its panel when the consumer did not specify <see cref="Portal"/>.
    /// Most roots stay in place; a drawer, like vaul, portals by default.
    /// </summary>
    protected virtual bool PortalByDefault => false;

    /// <summary>
    /// True when the panel should be moved to <see cref="Container"/> (or <c>document.body</c>):
    /// the explicit <see cref="Portal"/> value when supplied, otherwise <see cref="PortalByDefault"/>.
    /// </summary>
    public bool ShouldPortal => _portalSpecified ? Portal : PortalByDefault;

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

    /// <summary>Raised after every open/visible state change so the root's parts can re-render.</summary>
    public event Action? StateChanged;

    /// <summary>Notifies <see cref="StateChanged"/>; a subclass can forward it to its own typed event.</summary>
    protected virtual void OnStateChanged() => StateChanged?.Invoke();

    /// <summary>How long the exit animation runs before the panel is removed (200 ms by default).</summary>
    protected virtual int CloseAnimationMilliseconds => 200;

    /// <summary>The id of the renderless trigger wrapper.</summary>
    public string TriggerId { get; private set; } = string.Empty;

    /// <summary>The id of the panel.</summary>
    public string ContentId { get; private set; } = string.Empty;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _internalOpen = DefaultOpen;
        TriggerId = $"{ElementId}-trigger";
        ContentId = $"{ElementId}-content";
    }

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (parameters.TryGetValue<bool>(nameof(Portal), out _))
        {
            _portalSpecified = true;
        }

        return base.SetParametersAsync(parameters);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var open = IsOpen;
        if (_wasOpen == open)
        {
            return;
        }

        _wasOpen = open;

        // A controlled parent can set `Open = false` directly; start the same two-phase close so
        // the exit animation plays instead of the panel disappearing in one frame.
        if (!open && !_closing)
        {
            _closing = true;
            StartCloseAnimation();
        }

        OnStateChanged();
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
        OnStateChanged();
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
            _wasOpen = true;
            if (OpenChanged.HasDelegate)
            {
                Open = true;
            }

            await OpenChanged.InvokeAsync(true);
            OnStateChanged();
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
        OnStateChanged();
        await InvokeAsync(StateHasChanged);

        _closeCancellation?.Cancel();
        _closeCancellation?.Dispose();
        _closeCancellation = new CancellationTokenSource();
        await CompleteCloseAsync(_closeCancellation.Token);
    }
}
