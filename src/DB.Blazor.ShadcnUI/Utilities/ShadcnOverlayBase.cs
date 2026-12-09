using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of every overlay panel (dialog, alert dialog, sheet). It owns the element reference, the
/// JS module and the <c>DismissAsync</c> callback the browser invokes on Escape.
/// </summary>
/// <remarks>
/// The component is disposed when the panel closes (<c>@if (root.IsOpen)</c>), so disposal is what
/// unlocks scrolling and restores focus — the same lifecycle Radix gets from unmounting the portal.
/// </remarks>
public abstract class ShadcnOverlayBase : ShadcnComponent, IAsyncDisposable
{
    private IJSObjectReference? _module;
    private DotNetObjectReference<ShadcnOverlayBase>? _self;
    private ElementReference _panel;
    private string? _panelId;
    private bool _attached;
    private bool _disposed;
    private bool _trapFocus = true;
    private bool _restoreFocus = true;

    /// <summary>Injected JS runtime.</summary>
    [Inject]
    protected IJSRuntime Js { get; set; } = default!;

    /// <summary>Called by the browser when Escape is pressed inside the modal.</summary>
    [JSInvokable]
    public Task DismissAsync() => RequestDismissAsync();

    /// <summary>Closes the overlay (implemented by the panel: it asks its root to close).</summary>
    protected abstract Task RequestDismissAsync();

    /// <summary>
    /// Releases component-specific JS bindings after the shared modal state is detached. A panel
    /// that imports its own module (for example the drag/resize module of <c>DialogContent</c>)
    /// overrides this instead of re-implementing <see cref="IAsyncDisposable"/>.
    /// </summary>
    protected virtual ValueTask DisposeOverlayAsync() => default;

    /// <summary>
    /// Keeps the JS state in sync with the render: attaches when the panel appears, detaches when
    /// the root closes. The content component itself stays alive while closed (only its markup is
    /// conditional), so <c>firstRender</c> is the wrong hook — this is called on every render.
    /// </summary>
    /// <param name="panel">The rendered panel.</param>
    /// <param name="panelId">The panel's DOM id, used to detach it after the DOM node is gone.</param>
    /// <param name="open">Whether the root is open.</param>
    /// <param name="trapFocus">Whether Tab is kept inside the panel (<c>true</c> by default).</param>
    /// <param name="restoreFocus">Whether focus returns to the opener on close (<c>true</c> by default).</param>
    protected Task SyncAsync(
        ElementReference panel,
        string? panelId,
        bool open,
        bool trapFocus = true,
        bool restoreFocus = true) =>
        open ? ShowModalAsync(panel, panelId, trapFocus, restoreFocus) : HideModalAsync();

    /// <summary>Registers the panel with the modal stack: focus trap, scroll lock, Escape.</summary>
    /// <param name="panel">The rendered panel.</param>
    /// <param name="panelId">The panel's DOM id.</param>
    /// <param name="trapFocus">Whether Tab is kept inside the panel.</param>
    /// <param name="restoreFocus">Whether focus returns to the opener on close.</param>
    protected async Task ShowModalAsync(
        ElementReference panel,
        string? panelId = null,
        bool trapFocus = true,
        bool restoreFocus = true)
    {
        if (_disposed)
        {
            return;
        }

        if (_attached && _trapFocus == trapFocus && _restoreFocus == restoreFocus)
        {
            return;
        }

        _panel = panel;
        _panelId = panelId;
        _trapFocus = trapFocus;
        _restoreFocus = restoreFocus;

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "openModal", panel, _self, new
            {
                trapFocus,
                restoreFocus,
            });
            // Only a completed open may short-circuit the next render: a failed interop (the module
            // is still loading, the circuit is not ready) must be retried, exactly like
            // ShadcnDismissableBase, otherwise the panel stays open with no focus trap.
            _attached = true;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // A prerendered page or a shut-down circuit has no DOM to attach to; the markup is
            // still correct, and the panel simply has no JS behaviour for that render.
            _attached = false;
        }
    }

    /// <summary>Releases the panel: scroll unlock, focus restore.</summary>
    protected async Task HideModalAsync()
    {
        if (!_attached)
        {
            return;
        }

        _attached = false;
        try
        {
            if (_module is not null)
            {
                // By id, not by ElementReference: the panel node is already gone when a closing
                // component detaches, and resolving a stale reference throws.
                await ShadcnJs.InvokeVoidAsync(_module, "closeModal", _panelId);
            }
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await HideModalAsync();
        await DisposeOverlayAsync();
        _self?.Dispose();


        GC.SuppressFinalize(this);
    }
}
