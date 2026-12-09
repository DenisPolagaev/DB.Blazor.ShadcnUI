using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Shared open state of a modal root (dialog, alert dialog, sheet): controlled through
/// <c>Open</c>/<c>OpenChanged</c> (<c>@bind-Open</c>), uncontrolled with <c>DefaultOpen</c>.
/// </summary>
/// <remarks>
/// Closing is two-phase so the exit animation can play: the panel stays rendered with
/// <c>data-state="closed"</c> for <see cref="CloseAnimationMilliseconds"/>, and only then is it
/// removed (exactly what Radix's Presence does with the animation end event).
/// </remarks>
public abstract class ShadcnModalRoot : ShadcnComponent, IDisposable
{
    private bool _internalOpen;
    private bool _closing;
    private bool _wasOpen;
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
    /// renders; <see langword="false"/> by default, which keeps the in-place markup.
    /// </summary>
    /// <remarks>
    /// Opt-in and best-effort: the panel's own content component calls the shared
    /// <c>portalToBody</c>/<c>restorePortal</c> module, so the flag only has an effect on panels
    /// wired for it (currently <c>DialogContent</c>; <c>Sheet</c>/<c>AlertDialog</c> remain in
    /// place). Focus trapping, Escape and the scroll lock continue to operate on the panel wherever
    /// it lives in the DOM.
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

    /// <summary>Content of the root (trigger + content).</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Raised when the open/visible state changes. A panel rendered through a consumer's render
    /// fragment (nested dialogs, portals) subscribes so it re-renders when the root finishes its
    /// exit animation, even when the parent does not re-render that fragment.
    /// </summary>
    public event Action? Changed;

    private void NotifyChanged() => Changed?.Invoke();

    /// <summary>True when the panel is open (not closing).</summary>
    public bool IsOpen => OpenChanged.HasDelegate ? Open : _internalOpen;

    /// <summary>True while the panel is rendered — open, or playing its exit animation.</summary>
    public bool IsVisible => IsOpen || _closing;

    /// <summary>How long the exit animation runs before the panel is removed.</summary>
    protected virtual int CloseAnimationMilliseconds => 200;

    /// <summary>The id of the panel, used for <c>aria-controls</c> and the trigger wiring.</summary>
    public string ContentId { get; private set; } = string.Empty;

    /// <summary>The id of the title, used for <c>aria-labelledby</c>.</summary>
    public string TitleId { get; private set; } = string.Empty;

    /// <summary>The id of the description, used for <c>aria-describedby</c>.</summary>
    public string DescriptionId { get; private set; } = string.Empty;

    /// <summary>The id of the trigger wrapper.</summary>
    public string TriggerId { get; private set; } = string.Empty;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _internalOpen = DefaultOpen;
        ContentId = $"{ElementId}-content";
        TitleId = $"{ElementId}-title";
        DescriptionId = $"{ElementId}-description";
        TriggerId = $"{ElementId}-trigger";
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var open = IsOpen;
        // A controlled parent (including the dialog service) can write `Open = false` directly:
        // there is no SetOpenAsync call to start the exit animation then, so detect the transition
        // and keep the panel mounted for the closed phase.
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
        NotifyChanged();
        try
        {
            await InvokeAsync(StateHasChanged);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>Cancels a pending removal; the component is gone.</summary>
    public void Dispose()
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
            NotifyChanged();
            await InvokeAsync(StateHasChanged);
            return;
        }

        if (!IsOpen || _closing)
        {
            return;
        }

        // The panel stays mounted while `IsVisible` is true, but `IsOpen` goes false immediately:
        // the content renders data-state="closed" so `data-closed:animate-out` runs, and only
        // the end of the delay removes it (what Radix gets from Presence).
        _closing = true;
        _internalOpen = false;
        _wasOpen = false;
        if (OpenChanged.HasDelegate)
        {
            Open = false;
        }

        await OpenChanged.InvokeAsync(false);
        NotifyChanged();
        await InvokeAsync(StateHasChanged);

        _closeCancellation?.Cancel();
        _closeCancellation?.Dispose();
        _closeCancellation = new CancellationTokenSource();
        await CompleteCloseAsync(_closeCancellation.Token);
    }
}

