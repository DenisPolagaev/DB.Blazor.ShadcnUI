using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The settings <see cref="MessageScrollerProvider"/> cascades: the primitive's provider props
/// (<c>autoScroll</c>, <c>defaultScrollPosition</c>, <c>scrollEdgeThreshold</c>,
/// <c>scrollPreviousItemPeek</c>, <c>scrollMargin</c>) with the primitive's defaults.
/// </summary>
/// <param name="AutoScroll">Follow new content at the bottom while the viewport is already there.</param>
/// <param name="DefaultScrollPosition">Opening position on the first non-empty render, applied once.</param>
/// <param name="ScrollEdgeThreshold">Distance from an edge that still counts as at-the-edge, in pixels.</param>
/// <param name="ScrollPreviousItemPeek">Previous-item peek kept above an anchored turn, in pixels.</param>
/// <param name="ScrollMargin">Margin on the aligned edge for programmatic jumps, in pixels.</param>
public sealed record MessageScrollerSettings(
    bool AutoScroll = true,
    MessageScrollerDefaultScrollPosition DefaultScrollPosition = MessageScrollerDefaultScrollPosition.End,
    double ScrollEdgeThreshold = 8,
    double ScrollPreviousItemPeek = 64,
    double ScrollMargin = 0);

/// <summary>The observable snapshot of a <see cref="MessageScroller"/>: the scroll flags and visibility state.</summary>
/// <param name="IsScrollable">True when the transcript overflows the viewport.</param>
/// <param name="IsAtStart">True when the oldest visible content is the first row.</param>
/// <param name="IsAtEnd">True when the newest visible content is the last row.</param>
/// <param name="Visibility">The visible message ids and current anchor.</param>
public sealed record MessageScrollerState(
    bool IsScrollable,
    bool IsAtStart,
    bool IsAtEnd,
    MessageScrollerVisibility Visibility);

/// <summary>
/// shadcn/ui <c>MessageScroller</c>: the styled frame that owns the scroll state of a chat
/// transcript and lays out the viewport, content and controls.
/// </summary>
/// <remarks>
/// The primitive is a React hook; here the state lives on this component. <c>dp-message-scroller.js</c>
/// measures the viewport (overflow, at-start, at-end, follow-the-live-edge) and calls
/// <see cref="OnScrollState"/> only when the snapshot changes, so scrolling never re-renders the
/// transcript rows. <see cref="IsScrollable"/>, <see cref="IsAtStart"/> and <see cref="IsAtEnd"/>
/// are safe before the module binds: nothing has overflowed yet, so the buttons start inactive.
/// </remarks>
public partial class MessageScroller : ShadcnPart, IAsyncDisposable
{
    /// <summary>Razor-class-library asset path of the scroll module; resolved against the host's base href.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-message-scroller.js";

    private ElementReference _root;
    private ElementReference _viewport;
    private bool _hasViewport;
    private bool _bound;
    private bool _binding;
    private bool _disposed;
    private bool _pendingScroll;
    private bool _scrollable;
    private bool _atStart = true;
    private bool _atEnd = true;
    private bool _defaultScrollApplied;
    private bool _visibilityTracking;
    private MessageScrollerVisibility _visibility = MessageScrollerVisibility.Empty;
    private (string MessageId, MessageScrollerScrollOptions Options)? _pendingScrollToMessage;
    private IJSObjectReference? _module;
    private DotNetObjectReference<MessageScroller>? _self;

    /// <summary>Injected JS runtime.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The settings cascaded by a <see cref="MessageScrollerProvider"/>, when there is one.</summary>
    [CascadingParameter]
    private MessageScrollerSettings? Settings { get; set; }

    /// <summary>Overrides the provider's <c>autoScroll</c> for this frame.</summary>
    [Parameter]
    public bool? AutoScroll { get; set; }

    /// <summary>Overrides the provider's <c>defaultScrollPosition</c> for this frame.</summary>
    [Parameter]
    public MessageScrollerDefaultScrollPosition? DefaultScrollPosition { get; set; }

    /// <summary>Overrides the provider's <c>scrollEdgeThreshold</c> for this frame.</summary>
    [Parameter]
    public double? ScrollEdgeThreshold { get; set; }

    /// <summary>Overrides the provider's <c>scrollPreviousItemPeek</c> for this frame.</summary>
    [Parameter]
    public double? ScrollPreviousItemPeek { get; set; }

    /// <summary>Overrides the provider's <c>scrollMargin</c> for this frame.</summary>
    [Parameter]
    public double? ScrollMargin { get; set; }

    /// <summary>
    /// Raised with the primitive's visibility snapshot (<c>useMessageScrollerVisibility</c>): the
    /// visible <c>MessageId</c>s and the current anchor. Tracking starts only while this callback
    /// has a delegate, exactly like the lazy store subscription upstream.
    /// </summary>
    [Parameter]
    public EventCallback<MessageScrollerVisibility> VisibilityChanged { get; set; }

    /// <summary>True when the transcript overflows the viewport in either direction.</summary>
    public bool IsScrollable => _scrollable;

    /// <summary>True when the oldest visible content is the first row (nothing hidden above).</summary>
    public bool IsAtStart => _atStart;

    /// <summary>True when the newest visible content is the last row (nothing hidden below).</summary>
    public bool IsAtEnd => _atEnd;

    /// <summary>The latest visibility snapshot, <see cref="MessageScrollerVisibility.Empty"/> until tracked.</summary>
    public MessageScrollerVisibility Visibility => _visibility;

    /// <summary>The complete public scroll state snapshot, safe to read from external controls.</summary>
    public MessageScrollerState State => new(_scrollable, _atStart, _atEnd, _visibility);

    /// <summary>True when the transcript can be scrolled toward the first message.</summary>
    public bool CanScrollToStart => !_atStart;

    /// <summary>True when the transcript can be scrolled toward the latest message.</summary>
    public bool CanScrollToEnd => !_atEnd;

    /// <summary>
    /// Raised with the new <see cref="MessageScrollerState"/> whenever the scroll flags change, so
    /// external controls can bind without subscribing to internal events.
    /// </summary>
    [Parameter]
    public EventCallback<MessageScrollerState> ScrollStateChanged { get; set; }

    /// <summary>True until the opening position has been applied by the module.</summary>
    internal bool PendingScroll => _pendingScroll;

    /// <summary>Raised after <see cref="OnScrollState"/> changed the snapshot; the buttons re-render.</summary>
    internal event Action? StateChanged;

    /// <summary>The resolved <c>autoScroll</c>: frame override, then provider, then the port's default.</summary>
    internal bool EffectiveAutoScroll => AutoScroll ?? Settings?.AutoScroll ?? true;

    private MessageScrollerDefaultScrollPosition EffectiveDefaultScrollPosition =>
        DefaultScrollPosition ?? Settings?.DefaultScrollPosition ?? MessageScrollerDefaultScrollPosition.End;

    private double EffectiveScrollEdgeThreshold => ScrollEdgeThreshold ?? Settings?.ScrollEdgeThreshold ?? 8;

    private double EffectiveScrollPreviousItemPeek => ScrollPreviousItemPeek ?? Settings?.ScrollPreviousItemPeek ?? 64;

    private double EffectiveScrollMargin => ScrollMargin ?? Settings?.ScrollMargin ?? 0;

    private string? Classes => MergeClass(
        "cn-message-scroller group/message-scroller relative flex size-full min-h-0 flex-col overflow-hidden");

    /// <summary>True when the viewport has something to scroll toward <paramref name="direction"/>.</summary>
    internal bool IsDirectionActive(MessageScrollerDirection direction) =>
        direction == MessageScrollerDirection.Start ? !_atStart : !_atEnd;

    /// <summary>True when scrolling toward <paramref name="direction"/> has somewhere to go.</summary>
    /// <param name="direction">The target edge.</param>
    public bool CanScroll(MessageScrollerDirection direction) => IsDirectionActive(direction);

    /// <inheritdoc />
    protected override void OnInitialized() =>
        // The primitive marks `data-pending-scroll` until the opening position applies; "start"
        // opens where the browser already is, so it never needs the hold.
        _pendingScroll = EffectiveDefaultScrollPosition != MessageScrollerDefaultScrollPosition.Start;

    /// <summary>Scrolls the viewport to the latest message, smoothly unless motion is reduced.</summary>
    /// <param name="options">Optional alignment, behavior and margin (the primitive's scroll options).</param>
    public Task ScrollToEndAsync(MessageScrollerScrollOptions? options = null) =>
        ScrollAsync(MessageScrollerDirection.End, options);

    /// <summary>Scrolls the viewport to the first message, smoothly unless motion is reduced.</summary>
    /// <param name="options">Optional alignment, behavior and margin (the primitive's scroll options).</param>
    public Task ScrollToStartAsync(MessageScrollerScrollOptions? options = null) =>
        ScrollAsync(MessageScrollerDirection.Start, options);

    /// <summary>
    /// Scrolls to the row with <paramref name="messageId"/> (the primitive's <c>scrollToMessage</c>).
    /// When the row has not rendered yet the request is queued in the module and flushed as soon as
    /// the row registers; while the frame itself is not bound the queue is kept here instead.
    /// </summary>
    /// <param name="messageId">The row's <see cref="MessageScrollerItem.MessageId"/>.</param>
    /// <param name="options">Optional alignment, behavior and margin (the primitive's scroll options).</param>
    public Task ScrollToMessageAsync(string messageId, MessageScrollerScrollOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(messageId);

        if (_disposed)
        {
            return Task.CompletedTask;
        }

        if (!_bound || _module is null || !_hasViewport)
        {
            // Nothing to scroll yet: replay the request once the viewport binds (the same hold the
            // primitive keeps when the target row is not mounted).
            _pendingScrollToMessage = (messageId, options ?? new MessageScrollerScrollOptions());
            return Task.CompletedTask;
        }

        return InvokeModuleAsync(
            "scrollMessageScrollerToMessage",
            [_root, _viewport, messageId, CreateScrollOptions(options)]);
    }

    /// <summary>Called by <c>dp-message-scroller.js</c> when the scroll snapshot changed.</summary>
    /// <param name="scrollable">True when the transcript overflows the viewport.</param>
    /// <param name="atStart">True when the viewport is at the first row.</param>
    /// <param name="atEnd">True when the viewport is at the latest message.</param>
    [JSInvokable]
    public async Task OnScrollState(bool scrollable, bool atStart, bool atEnd)
    {
        _scrollable = scrollable;
        _atStart = atStart;
        _atEnd = atEnd;
        StateChanged?.Invoke();
        if (ScrollStateChanged.HasDelegate)
        {
            await ScrollStateChanged.InvokeAsync(State);
        }
    }

    /// <summary>
    /// Called by <c>dp-message-scroller.js</c> when the visibility snapshot changed (only while
    /// <see cref="VisibilityChanged"/> has a delegate).
    /// </summary>
    /// <param name="currentAnchorId">The anchor turn at the reading line, or <c>null</c>.</param>
    /// <param name="visibleMessageIds">The visible <c>MessageId</c> values, in document order.</param>
    [JSInvokable]
    public async Task OnVisibilityState(string? currentAnchorId, string[]? visibleMessageIds)
    {
        if (_disposed)
        {
            return;
        }

        _visibility = new MessageScrollerVisibility(
            string.IsNullOrEmpty(currentAnchorId) ? null : currentAnchorId,
            visibleMessageIds ?? []);

        await InvokeAsync(StateHasChanged);
        await VisibilityChanged.InvokeAsync(_visibility);
    }

    /// <summary>
    /// Called by <c>dp-message-scroller.js</c> once the opening position is applied, so the frame
    /// stops rendering <c>data-pending-scroll</c>.
    /// </summary>
    [JSInvokable]
    public async Task OnDefaultScrollApplied()
    {
        if (_disposed || _defaultScrollApplied)
        {
            return;
        }

        _defaultScrollApplied = true;
        _pendingScroll = false;

        if (_hasViewport && _pendingScrollToMessage is { } pending && _module is not null)
        {
            _pendingScrollToMessage = null;
            await InvokeModuleAsync(
                "scrollMessageScrollerToMessage",
                [_root, _viewport, pending.MessageId, CreateScrollOptions(pending.Options)]);
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Binds the scroll module to the viewport that just rendered. Called by
    /// <see cref="MessageScrollerViewport"/>, so the binding never depends on parent/child lifecycle
    /// ordering; a no-op once the binding is in place.
    /// </summary>
    internal async Task AttachViewportAsync(ElementReference viewport)
    {
        if (_disposed)
        {
            return;
        }

        var changed = !_hasViewport || !_viewport.Equals(viewport);
        _viewport = viewport;
        _hasViewport = true;

        if (_binding || (!changed && _bound))
        {
            return;
        }

        _binding = true;
        try
        {
            await BindAsyncCore();
        }
        finally
        {
            _binding = false;
        }
    }

    /// <summary>Disconnects the module from a viewport that is leaving the render tree.</summary>
    internal async Task UnbindViewportAsync(ElementReference viewport)
    {
        if (!_hasViewport || !_viewport.Equals(viewport))
        {
            return;
        }

        _hasViewport = false;
        _bound = false;

        if (_module is null || _self is null)
        {
            return;
        }

        try
        {
            // The reference identifies this instance: a stale unbind must not tear down a binding a
            // newer component instance owns on the same reused DOM element (the InteractiveAuto
            // server -> WASM switch and tab switches reuse nodes).
            await ShadcnJs.InvokeVoidAsync(_module, "unbindMessageScroller", _root, _self);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The visibility store is lazy upstream: it only tracks while a component subscribes. The
        // frame mirrors that by enabling tracking only while VisibilityChanged has a delegate.
        var tracking = VisibilityChanged.HasDelegate;
        if (!_bound || _module is null || tracking == _visibilityTracking)
        {
            return;
        }

        _visibilityTracking = tracking;
        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "setMessageScrollerVisibilityTracking", _root, tracking);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            _visibilityTracking = !tracking;
        }
    }

    /// <summary>
    /// Forwards the viewport's <c>PreserveScrollOnPrepend</c> setting to the module. Called by
    /// <see cref="MessageScrollerViewport"/> after it renders; a no-op until the frame is bound.
    /// </summary>
    internal async Task SetPrependPreservationAsync(ElementReference viewport, bool preserve)
    {
        if (_disposed || !_bound || _module is null || !_hasViewport || !_viewport.Equals(viewport))
        {
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "setMessageScrollerPrependPreservation", _root, preserve);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    private async Task BindAsyncCore()
    {
        try
        {
            // The shared per-runtime module cache (ShadcnJs): importing per component instance is a
            // separate interop round trip on Blazor Server, exactly like the overlays.
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // bUnit loose mode without a module setup: the markup is still correct.
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            _visibilityTracking = VisibilityChanged.HasDelegate;
            await ShadcnJs.InvokeVoidAsync(_module, "bindMessageScroller", _root, _viewport, _self, new
            {
                autoScroll = EffectiveAutoScroll,
                defaultScrollPosition = EffectiveDefaultScrollPosition.ToDataValue(),
                scrollEdgeThreshold = EffectiveScrollEdgeThreshold,
                scrollMargin = EffectiveScrollMargin,
                scrollPreviousItemPeek = EffectiveScrollPreviousItemPeek,
                trackVisibility = _visibilityTracking,
            });
            _bound = true;

            // A request made before the viewport existed is replayed as soon as it can scroll.
            if (_pendingScrollToMessage is { } pending)
            {
                _pendingScrollToMessage = null;
                await InvokeModuleAsync(
                    "scrollMessageScrollerToMessage",
                    [_root, _viewport, pending.MessageId, CreateScrollOptions(pending.Options)]);
            }
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    private async Task ScrollAsync(MessageScrollerDirection direction, MessageScrollerScrollOptions? options)
    {
        if (_disposed || !_bound || _module is null || !_hasViewport)
        {
            return;
        }

        await InvokeModuleAsync(
            "scrollMessageScroller",
            [_root, _viewport, direction.ToDataValue(), CreateScrollOptions(options)]);
    }

    private async Task InvokeModuleAsync(string method, object?[] arguments)
    {
        if (_disposed || _module is null)
        {
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, method, arguments);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    private static object CreateScrollOptions(MessageScrollerScrollOptions? options)
    {
        var resolved = options ?? new MessageScrollerScrollOptions();
        return new
        {
            align = resolved.Align.ToDataValue(),
            behavior = resolved.Behavior.ToDataValue(),
            scrollMargin = resolved.ScrollMargin,
        };
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_bound && _module is not null && _self is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "unbindMessageScroller", _root, _self);
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        _self?.Dispose();

        GC.SuppressFinalize(this);
    }
}
