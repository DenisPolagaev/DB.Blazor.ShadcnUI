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
public partial class MessageScroller : ShadcnComponent, IAsyncDisposable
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

    /// <summary>The viewport, content and buttons.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>True when the transcript overflows the viewport in either direction.</summary>
    public bool IsScrollable => _scrollable;

    /// <summary>True when the oldest visible content is the first row (nothing hidden above).</summary>
    public bool IsAtStart => _atStart;

    /// <summary>True when the newest visible content is the last row (nothing hidden below).</summary>
    public bool IsAtEnd => _atEnd;

    /// <summary>Raised after <see cref="OnScrollState"/> changed the snapshot; the buttons re-render.</summary>
    internal event Action? StateChanged;

    /// <summary>The resolved <c>autoScroll</c>: frame override, then provider, then the port's default.</summary>
    internal bool EffectiveAutoScroll => AutoScroll ?? Settings?.AutoScroll ?? true;

    private MessageScrollerDefaultScrollPosition EffectiveDefaultScrollPosition =>
        DefaultScrollPosition ?? Settings?.DefaultScrollPosition ?? MessageScrollerDefaultScrollPosition.End;

    private double EffectiveScrollEdgeThreshold => ScrollEdgeThreshold ?? Settings?.ScrollEdgeThreshold ?? 8;

    private double EffectiveScrollPreviousItemPeek => ScrollPreviousItemPeek ?? Settings?.ScrollPreviousItemPeek ?? 64;

    private double EffectiveScrollMargin => ScrollMargin ?? Settings?.ScrollMargin ?? 0;

    /// <summary>True while the viewport waits for the opening position, so CSS can keep it hidden.</summary>
    internal bool PendingScroll => _pendingScroll;

    private string? Classes => MergeClass(
        "cn-message-scroller group/message-scroller relative flex size-full min-h-0 flex-col overflow-hidden");

    /// <summary>True when the viewport has something to scroll toward <paramref name="direction"/>.</summary>
    internal bool IsDirectionActive(MessageScrollerDirection direction) =>
        direction == MessageScrollerDirection.Start ? !_atStart : !_atEnd;

    /// <inheritdoc />
    protected override void OnInitialized() =>
        // The primitive marks `data-pending-scroll` until the opening position applies; "start"
        // opens where the browser already is, so it never needs the hold.
        _pendingScroll = EffectiveDefaultScrollPosition != MessageScrollerDefaultScrollPosition.Start;

    /// <summary>Scrolls the viewport to the latest message, smoothly unless motion is reduced.</summary>
    public Task ScrollToEndAsync() => ScrollAsync(MessageScrollerDirection.End);

    /// <summary>Scrolls the viewport to the first message, smoothly unless motion is reduced.</summary>
    public Task ScrollToStartAsync() => ScrollAsync(MessageScrollerDirection.Start);

    /// <summary>Called by <c>dp-message-scroller.js</c> when the scroll snapshot changed.</summary>
    /// <param name="scrollable">True when the transcript overflows the viewport.</param>
    /// <param name="atStart">True when the viewport is at the first row.</param>
    /// <param name="atEnd">True when the viewport is at the latest message.</param>
    [JSInvokable]
    public Task OnScrollState(bool scrollable, bool atStart, bool atEnd)
    {
        _scrollable = scrollable;
        _atStart = atStart;
        _atEnd = atEnd;
        StateChanged?.Invoke();
        return Task.CompletedTask;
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

        if (_module is null)
        {
            return;
        }

        try
        {
            await _module.InvokeVoidAsync("unbindMessageScroller", _root);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    private async Task BindAsyncCore()
    {
        try
        {
            _module ??= await Js.InvokeAsync<IJSObjectReference>("import", ModulePath);
            if (_module is null)
            {
                // bUnit loose mode without a module setup: the markup is still correct.
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await _module.InvokeVoidAsync("bindMessageScroller", _root, _viewport, _self, new
            {
                autoScroll = EffectiveAutoScroll,
                defaultScrollPosition = EffectiveDefaultScrollPosition.ToDataValue(),
                scrollEdgeThreshold = EffectiveScrollEdgeThreshold,
                scrollMargin = EffectiveScrollMargin,
                scrollPreviousItemPeek = EffectiveScrollPreviousItemPeek,
            });
            _bound = true;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    private async Task ScrollAsync(MessageScrollerDirection direction)
    {
        if (_disposed || !_bound || _module is null || !_hasViewport)
        {
            return;
        }

        try
        {
            await _module.InvokeVoidAsync("scrollMessageScroller", _root, _viewport, direction.ToDataValue());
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
        if (_bound && _module is not null)
        {
            try
            {
                await _module.InvokeVoidAsync("unbindMessageScroller", _root);
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        _self?.Dispose();
        if (_module is not null)
        {
            try
            {
                await _module.DisposeAsync();
            }
            catch (Exception exception) when (exception is JSException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        GC.SuppressFinalize(this);
    }
}
