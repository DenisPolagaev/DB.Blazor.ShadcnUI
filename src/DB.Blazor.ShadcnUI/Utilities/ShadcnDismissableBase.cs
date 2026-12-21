using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of the non-modal floating panels (popover, dropdown menu): places the panel next to its
/// trigger, closes on Escape or an outside pointer press, and gives menus their arrow-key
/// navigation.
/// </summary>
/// <remarks>
/// The content component stays alive while its root is closed (only the markup is conditional), so
/// the JS state is attached from <see cref="SyncAsync"/> on every render rather than from
/// <c>OnAfterRenderAsync(firstRender)</c> — at first render a popover is closed and has no element.
/// </remarks>
public abstract class ShadcnDismissableBase : ShadcnPart, IAsyncDisposable
{
    private IJSObjectReference? _module;
    private DotNetObjectReference<ShadcnDismissableBase>? _self;
    private ElementReference _panel;
    private bool _attached;
    private bool _disposed;

    private string? _triggerId;
    private string? _contentId;
    private string _side = "bottom";
    private string _align = "center";
    private double _sideOffset = 4;
    private string? _originVar;
    private string? _availableHeightVar;
    private string? _anchorWidthVar;
    private string? _availableWidthVar;
    private double _alignOffset;
    private bool _avoidCollisions = true;
    private double _collisionPadding = 8;
    private bool _sticky;
    private string? _anchorSelector;
    private string _focus = "first";
    private bool _listbox;
    private bool _itemAligned;
    private bool _fixedPosition;
    private bool _loop = true;
    private bool _modal;
    private bool _closeOnEscape = true;
    private bool _closeOnOverlayClick = true;
    private bool _autoFocus = true;
    private bool _interactive = true;
    private bool _portalApplied;
    private ElementReference _portalHost;

    /// <summary>
    /// Moves the panel's host element into <see cref="Container"/> (or <c>document.body</c>) after
    /// it renders; <see langword="false"/> by default, which keeps the in-place markup.
    /// </summary>
    /// <remarks>
    /// Opt-in. The content components that support it call the shared
    /// <c>portalToBody</c>/<c>restorePortal</c> module; floating placement and dismissal continue
    /// to work because they resolve the panel by element, not by its place in the tree.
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

    /// <summary>Injected JS runtime.</summary>
    [Inject]
    protected IJSRuntime Js { get; set; } = default!;

    /// <summary>Called by the browser on Escape or an outside click.</summary>
    [JSInvokable]
    public Task DismissAsync() => RequestDismissAsync();

    /// <summary>Closes the panel (implemented by the panel: it asks its root to close).</summary>
    protected abstract Task RequestDismissAsync();

    /// <summary>Sets the placement used the next time the panel is shown.</summary>
    protected void ConfigurePosition(
        string? triggerId,
        string side = "bottom",
        string align = "center",
        double sideOffset = 4,
        string? originVar = null,
        string? availableHeightVar = null,
        string? anchorWidthVar = null,
        string? availableWidthVar = null,
        double alignOffset = 0,
        string focus = "first",
        string? contentId = null,
        bool listbox = false,
        bool itemAligned = false,
        bool fixedPosition = false,
        bool loop = true,
        bool modal = false,
        bool closeOnEscape = true,
        bool closeOnOverlayClick = true,
        bool autoFocus = true,
        bool interactive = true,
        bool? avoidCollisions = null,
        double? collisionPadding = null,
        bool? sticky = null,
        string? anchorSelector = null)
    {
        _triggerId = triggerId;
        _side = side;
        _align = align;
        _sideOffset = sideOffset;
        _originVar = originVar;
        _availableHeightVar = availableHeightVar;
        _anchorWidthVar = anchorWidthVar;
        _availableWidthVar = availableWidthVar;
        _alignOffset = alignOffset;
        _focus = focus;
        _contentId = contentId;
        _listbox = listbox;
        _itemAligned = itemAligned;
        _fixedPosition = fixedPosition;
        _loop = loop;
        _modal = modal;
        _closeOnEscape = closeOnEscape;
        _closeOnOverlayClick = closeOnOverlayClick;
        _autoFocus = autoFocus;
        _interactive = interactive;
        _avoidCollisions = avoidCollisions ?? (this is ShadcnFloatingContentBase floating ? floating.AvoidCollisions : true);
        _collisionPadding = collisionPadding ?? (this is ShadcnFloatingContentBase padded ? padded.CollisionPadding : 8);
        _sticky = sticky ?? (this is ShadcnFloatingContentBase stickyBase && stickyBase.Sticky);
        _anchorSelector = anchorSelector;
    }

    /// <summary>Attaches the panel while <paramref name="open"/> is true, detaches it otherwise.</summary>
    protected Task SyncAsync(ElementReference panel, bool open) => open ? ShowAsync(panel) : HideAsync();

    private async Task ShowAsync(ElementReference panel)
    {
        if (_attached || _disposed)
        {
            return;
        }

        _panel = panel;

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "openDismissable", panel, _self, new
            {
                triggerId = _triggerId,
                side = _side,
                align = _align,
                sideOffset = _sideOffset,
                originVar = _originVar,
                availableHeightVar = _availableHeightVar,
                anchorWidthVar = _anchorWidthVar,
                availableWidthVar = _availableWidthVar,
                alignOffset = _alignOffset,
                focus = _focus,
                listbox = _listbox,
                itemAligned = _itemAligned,
                fixedPosition = _fixedPosition,
                loop = _loop,
                modal = _modal,
                closeOnEscape = _closeOnEscape,
                closeOnOverlayClick = _closeOnOverlayClick,
                autoFocus = _autoFocus,
                interactive = _interactive,
                avoidCollisions = _avoidCollisions,
                collisionPadding = _collisionPadding,
                sticky = _sticky,
                anchor = _anchorSelector,
            });
            // Only a completed open may short-circuit the next render: a failed interop (the
            // circuit is not ready yet, the module is still loading) must be retried, otherwise
            // the panel stays at its pre-render `visibility: hidden` forever.
            _attached = true;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            _attached = false;
        }
    }

    private async Task HideAsync()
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
                await ShadcnJs.InvokeVoidAsync(_module, "closeDismissable", _contentId);
            }
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <summary>
    /// Moves the panel's stable host element into the portal target when <paramref name="portal"/>
    /// is true, or returns it to its original parent otherwise. Idempotent across renders; a
    /// prerender/disconnected circuit is ignored.
    /// </summary>
    /// <param name="host">The always-rendered host wrapper of the panel.</param>
    /// <param name="portal">Whether the panel should be portalled.</param>
    /// <param name="container">CSS selector of the target; <see langword="null"/> uses <c>document.body</c>.</param>
    protected async Task SyncPortalAsync(ElementReference host, bool portal, string? container)
    {
        if (!portal)
        {
            await RestorePortalAsync(host);
            return;
        }

        if (_disposed)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            _portalHost = host;
            await ShadcnJs.InvokeVoidAsync(_module, "portalToBody", host, container);
            _portalApplied = true;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException or OperationCanceledException)
        {
            // Prerender or a disconnected circuit: retry on the next render.
            _portalApplied = false;
        }
    }

    /// <summary>Returns a portalled host to its original parent; a no-op when it was never moved.</summary>
    /// <param name="host">The host wrapper passed to <see cref="SyncPortalAsync"/>.</param>
    protected async Task RestorePortalAsync(ElementReference host)
    {
        if (!_portalApplied)
        {
            return;
        }

        _portalApplied = false;
        try
        {
            if (_module is not null)
            {
                await ShadcnJs.InvokeVoidAsync(_module, "restorePortal", host);
            }
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // The node went away with the renderer: nothing left to restore.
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
        await RestorePortalAsync(_portalHost);
        await HideAsync();
        _self?.Dispose();


        GC.SuppressFinalize(this);
    }
}

