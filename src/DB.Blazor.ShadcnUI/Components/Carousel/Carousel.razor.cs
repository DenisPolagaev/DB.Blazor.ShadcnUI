using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Carousel</c> root. It keeps the exact markup and the public surface of the React
/// component (previous/next, <c>scrollTo</c>, the selected snap and the edge flags), but replaces
/// embla-carousel with the browser's own scrolling.
/// </summary>
/// <remarks>
/// <para>
/// shadcn/ui builds its carousel on <c>embla-carousel-react</c>. A Blazor component library cannot
/// ship a React-only dependency, so the port lets the browser do the work: the
/// <see cref="CarouselContent"/> viewport is a real scroll container, the small
/// <c>wwwroot/dp-carousel.js</c> ES module pages it with <c>scrollTo</c> and derives the selected
/// slide from item geometry. <see cref="CarouselPrevious"/>, <see cref="CarouselNext"/>, the
/// keyboard shortcuts and the methods below all go through that module.
/// </para>
/// <para>
/// The embla API is mapped onto ordinary Blazor members: <see cref="SelectedIndex"/> (an
/// <c>EventCallback&lt;int&gt;</c> refresh), <see cref="CanScrollPrev"/>,
/// <see cref="CanScrollNext"/>, <see cref="ScrollSnaps"/>,
/// <see cref="ScrollPrevAsync"/>, <see cref="ScrollNextAsync"/> and
/// <see cref="ScrollToAsync"/>. The module pushes the state back through
/// <see cref="OnScrollState"/> only when it actually changed, exactly like embla's
/// <c>select</c>/<c>reInit</c> events.
/// </para>
/// <para>
/// The embla options without a CSS equivalent are ported in the module itself:
/// </para>
/// <list type="bullet">
/// <item><description>
/// <see cref="Align"/> is expressed with the Tailwind snap utilities on the slides
/// (<c>snap-start</c>/<c>snap-center</c>/<c>snap-end</c>) — the dependency-free equivalent of
/// embla's <c>align</c> option. The module aligns every programmatic scroll exactly on its own; a
/// host that also wants the browser to snap can set a <c>scroll-snap-type</c> rule on the
/// <see cref="CarouselContent"/> viewport.
/// </description></item>
/// <item><description>
/// <see cref="Loop"/> clones one full slide set on both sides of the track (the same technique
/// embla uses) and moves the rest position back onto the real set, so the wrap is one ordinary
/// slide instead of a jump across the whole track. Clones are <c>aria-hidden</c> and <c>inert</c>
/// and never enter Blazor's render tree.
/// </description></item>
/// <item><description>
/// <see cref="DragFree"/>, <see cref="SkipSnaps"/>, <see cref="Duration"/> and
/// <see cref="ContainScroll"/> mirror embla's drag physics options as far as a native scroller can:
/// free mode drops the snap utilities and stops on a clamped edge snap, <see cref="SkipSnaps"/>
/// skips snaps that cannot move, <see cref="Duration"/> is a requestAnimationFrame scroll
/// animation with embla's easing (milliseconds), and <see cref="ContainScroll"/> trims or keeps the
/// reported snapshot list.
/// </description></item>
/// <item><description>
/// <see cref="AutoPlay"/> is the <c>embla-carousel-autoplay</c> plugin: the delay, stop on
/// interaction, stop on pointer hover and the hidden-tab pause the plugin implements.
/// </description></item>
/// </list>
/// <para>
/// RTL and reduced motion: the module reads the document direction and measures real offsets, so
/// the scroll direction and the <c>cn-rtl-flip</c> icons follow the page <c>dir</c>; reduced motion
/// is honoured by the module, which jumps instead of animating. The arrow buttons themselves stay
/// positioned with physical left/right utilities (the upstream class list), so a host that needs
/// mirrored arrow placement should override their position with CSS; a JS-free component cannot
/// re-measure and mirror that geometry at render time.
/// </para>
/// </remarks>
public partial class Carousel : ShadcnPart, IAsyncDisposable
{
    /// <summary>The carousel module; the library has no single JS entry point for it.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-carousel.js";

    private readonly List<CarouselItem> _items = [];
    private readonly List<int> _scrollSnaps = [];
    private CarouselBindOptions? _boundOptions;
    private ElementReference _viewport;
    private bool _hasViewport;
    private bool _needsBind = true;
    private bool _disposed;
    private int _selectedIndex;
    private bool _canScrollPrev;
    private bool _canScrollNext;
    private IJSObjectReference? _module;
    private DotNetObjectReference<Carousel>? _self;

    /// <summary>Every option the module snapshots, compared to know when to rebind.</summary>
    private readonly record struct CarouselBindOptions(
        ShadcnOrientation Orientation,
        CarouselAlign Align,
        bool Loop,
        int SlidesToScroll,
        bool DragFree,
        int? Duration,
        bool SkipSnaps,
        CarouselContainScroll ContainScroll,
        bool AutoPlay,
        int AutoPlayDelay,
        bool StopOnInteraction,
        bool StopOnMouseEnter);

    /// <summary>Injected JS runtime; the module is imported on the first render.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>Scroll axis, <c>horizontal</c> by default.</summary>
    [Parameter]
    public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    /// <summary>Which slide edge meets the viewport edge, <c>start</c> by default.</summary>
    [Parameter]
    public CarouselAlign Align { get; set; } = CarouselAlign.Start;

    /// <summary>
    /// Wraps the paging at the ends instead of disabling it. No slide is cloned: the wrap is one
    /// smooth scroll between the two ends (see the type remarks).
    /// </summary>
    [Parameter]
    public bool Loop { get; set; }

    /// <summary>How many slides one prev/next step moves; <c>1</c> by default, values below 1 are treated as 1.</summary>
    [Parameter]
    public int SlidesToScroll { get; set; } = 1;

    /// <summary>
    /// embla's <c>dragFree</c>: free scrolling with no snap alignment. The items drop their snap
    /// utility, and a page step stops on the nearest (clamped) item instead of skipping a snap that
    /// cannot move the viewport.
    /// </summary>
    [Parameter]
    public bool DragFree { get; set; }

    /// <summary>
    /// Length of a programmatic scroll animation in milliseconds (embla's <c>duration</c>). When
    /// <c>null</c> (the default) the platform's smooth scrolling is used, and reduced motion always
    /// forces an instant move.
    /// </summary>
    [Parameter]
    public int? Duration { get; set; }

    /// <summary>
    /// Skip item snaps that cannot move the viewport (a partially visible first/last slide shares
    /// its clamped offset with its neighbour), so every arrow/key step is visible. On by default;
    /// embla's own default is off, but on a native scroller the untrimmed edge snap makes the arrow
    /// a no-op.
    /// </summary>
    [Parameter]
    public bool SkipSnaps { get; set; } = true;

    /// <summary>Trims (<see cref="CarouselContainScroll.TrimSnaps"/>) or keeps every slide's snap point.</summary>
    [Parameter]
    public CarouselContainScroll ContainScroll { get; set; } = CarouselContainScroll.TrimSnaps;

    /// <summary>Runs the <c>embla-carousel-autoplay</c> equivalent: advance one slide every <see cref="AutoPlayDelay"/> ms.</summary>
    [Parameter]
    public bool AutoPlay { get; set; }

    /// <summary>Autoplay interval in milliseconds, 4000 by default (the plugin default).</summary>
    [Parameter]
    public int AutoPlayDelay { get; set; } = 4000;

    /// <summary>
    /// Stop autoplay on the first deliberate gesture (pointer, wheel, touch or a paging key), like
    /// the plugin's <c>stopOnInteraction</c>.
    /// </summary>
    [Parameter]
    public bool StopAutoPlayOnInteraction { get; set; } = true;

    /// <summary>
    /// Pause autoplay while the pointer is over the carousel and resume when it leaves: the
    /// upstream plugin example's <c>onMouseEnter</c>/<c>onMouseLeave</c> stop/reset wiring, as a
    /// single component option (<c>stopOnMouseEnter</c>).
    /// </summary>
    [Parameter]
    public bool StopAutoPlayOnMouseEnter { get; set; }

    /// <summary>Raised when the selected slide changes (the embla <c>select</c> event).</summary>
    [Parameter]
    public EventCallback<int> SelectedIndexChanged { get; set; }

    /// <summary>Raised when scrolling comes to rest with the final real slide index (the embla <c>settle</c> event).</summary>
    [Parameter]
    public EventCallback<int> Settled { get; set; }

    /// <summary>Raised when a pointer drag starts over the carousel (the embla <c>pointerDown</c> event).</summary>
    [Parameter]
    public EventCallback DragStarted { get; set; }

    /// <summary>Raised when a pointer drag ends or is cancelled (the embla <c>pointerUp</c> event).</summary>
    [Parameter]
    public EventCallback DragEnded { get; set; }

    /// <summary>
    /// Accessible name of the carousel region. When <c>null</c> (the default) no <c>aria-label</c>
    /// is rendered and the region is described by its <c>aria-roledescription</c>.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Index of the slide currently aligned with the viewport, 0 based.</summary>
    public int SelectedIndex => _selectedIndex;

    /// <summary>True while the carousel can scroll towards the first slide.</summary>
    public bool CanScrollPrev => _canScrollPrev;

    /// <summary>True while the carousel can scroll towards the last slide.</summary>
    public bool CanScrollNext => _canScrollNext;

    /// <summary>
    /// One snap index per reachable rest position, in DOM order (the embla
    /// <c>scrollSnapList()</c> equivalent the API example reads). The module reports the list with
    /// <see cref="OnScrollSnaps"/>: <see cref="CarouselContainScroll.TrimSnaps"/> collapses slides
    /// that clamp to the same offset, <see cref="CarouselContainScroll.KeepSnaps"/> keeps one entry
    /// per slide, and a looping carousel reports the real slides once.
    /// </summary>
    public IReadOnlyList<int> ScrollSnaps => _scrollSnaps;

    /// <summary>
    /// Raised after every state change the module reports. The arrows read the root's
    /// <see cref="CanScrollPrev"/>/<see cref="CanScrollNext"/> at render time, and Blazor does not
    /// re-render a child whose parameters did not change, so they subscribe to this event.
    /// </summary>
    internal event Action? StateChanged;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        var current = CurrentOptions;
        if (_boundOptions is { } bound && bound != current)
        {
            // The browser holds a snapshot of these options: rebind after the next render.
            _needsBind = true;
        }
    }

    /// <summary>Scrolls to the previous slide (the previous arrow and ArrowLeft/ArrowUp).</summary>
    public Task ScrollPrevAsync() => InvokeModuleAsync("scrollCarousel", ["prev"]);

    /// <summary>Scrolls to the next slide (the next arrow and ArrowRight/ArrowDown).</summary>
    public Task ScrollNextAsync() => InvokeModuleAsync("scrollCarousel", ["next"]);

    /// <summary>Scrolls to <paramref name="index"/> (the embla <c>scrollTo</c>), clamped to the slide range.</summary>
    public Task ScrollToAsync(int index) => InvokeModuleAsync("scrollCarouselTo", [index]);

    /// <summary>Called by the carousel module whenever the snap or the edge flags change.</summary>
    /// <param name="index">The slide closest to the aligned edge.</param>
    /// <param name="canPrev">Whether the carousel can still scroll towards the first slide.</param>
    /// <param name="canNext">Whether the carousel can still scroll towards the last slide.</param>
    [JSInvokable]
    public async Task OnScrollState(int index, bool canPrev, bool canNext)
    {
        if (_disposed)
        {
            return;
        }

        var nextIndex = Math.Max(0, index);
        var indexChanged = nextIndex != _selectedIndex;
        var changed = indexChanged || canPrev != _canScrollPrev || canNext != _canScrollNext;

        _selectedIndex = nextIndex;
        _canScrollPrev = canPrev;
        _canScrollNext = canNext;

        if (!changed)
        {
            return;
        }

        StateChanged?.Invoke();
        await InvokeAsync(StateHasChanged);
        if (indexChanged)
        {
            await SelectedIndexChanged.InvokeAsync(_selectedIndex);
        }
    }

    /// <summary>Called by the carousel module when a scroll settles; forwards the real slide index.</summary>
    /// <param name="index">The settled slide index (inside the real set, never a loop clone).</param>
    [JSInvokable]
    public Task OnSettled(int index) => Settled.InvokeAsync(Math.Max(0, index));

    /// <summary>Called by the carousel module when a pointer drag begins.</summary>
    [JSInvokable]
    public Task OnDragStart() => DragStarted.InvokeAsync();

    /// <summary>Called by the carousel module when a pointer drag ends or is cancelled.</summary>
    [JSInvokable]
    public Task OnDragEnd() => DragEnded.InvokeAsync();

    /// <summary>Called by the carousel module when the trimmed snap list changed.</summary>
    /// <param name="snaps">The snap indices, one per reachable rest position (or per slide for <see cref="CarouselContainScroll.KeepSnaps"/>).</param>
    [JSInvokable]
    public void OnScrollSnaps(int[]? snaps)
    {
        if (_disposed)
        {
            return;
        }

        _scrollSnaps.Clear();
        if (snaps is null || snaps.Length == 0)
        {
            // Nothing measured yet: one snap per rendered slide, as before the module reported.
            for (var index = 0; index < _items.Count; index++)
            {
                _scrollSnaps.Add(index);
            }

            return;
        }

        foreach (var snap in snaps)
        {
            if (snap >= 0)
            {
                _scrollSnaps.Add(snap);
            }
        }
    }

    /// <summary>Registers a rendered slide so <see cref="ScrollSnaps"/> stays in sync.</summary>
    internal void Register(CarouselItem item)
    {
        if (_items.Contains(item))
        {
            return;
        }

        _items.Add(item);
        _scrollSnaps.Add(_scrollSnaps.Count);
    }

    /// <summary>Removes a slide that left the render tree.</summary>
    internal void Unregister(CarouselItem item)
    {
        if (!_items.Remove(item))
        {
            return;
        }

        _scrollSnaps.Clear();
        for (var index = 0; index < _items.Count; index++)
        {
            _scrollSnaps.Add(index);
        }
    }

    /// <summary>
    /// Binds the module to the content viewport. Called by <see cref="CarouselContent"/> after it
    /// rendered, so the binding never depends on parent/child lifecycle ordering.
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

        if (!changed && !_needsBind)
        {
            return;
        }

        _needsBind = false;
        try
        {
            // The shared per-runtime module cache (ShadcnJs): importing per component instance is a
            // separate interop round trip on Blazor Server, exactly like the overlays.
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // A hand-written JS runtime mock can answer the import with null: the markup is
                // still correct, only the scroll behaviour is missing.
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindCarousel", _viewport, _self, CreateOptions());
            _boundOptions = CurrentOptions;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // Prerender or a disconnected circuit: keep the request so a later render can retry.
            _needsBind = true;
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
        _needsBind = false;

        if (_module is null || _self is null)
        {
            return;
        }

        try
        {
            // The reference identifies this instance: a stale unbind must not tear down a binding a
            // newer component instance owns on the same reused DOM element.
            await ShadcnJs.InvokeVoidAsync(_module, "unbindCarousel", viewport, _self);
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

        if (_module is not null)
        {
            if (_hasViewport && _self is not null)
            {
                try
                {
                    await ShadcnJs.InvokeVoidAsync(_module, "unbindCarousel", _viewport, _self);
                }
                catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
                {
                }
            }
        }

        _self?.Dispose();
        StateChanged = null;
        GC.SuppressFinalize(this);
    }

    /// <summary>The positive slide count the module should advance by.</summary>
    private int EffectiveSlidesToScroll => SlidesToScroll < 1 ? 1 : SlidesToScroll;

    /// <summary>The autoplay interval the module should use; non-positive values fall back to 4000 ms.</summary>
    private int EffectiveAutoPlayDelay => AutoPlayDelay > 0 ? AutoPlayDelay : 4000;

    /// <summary>The option snapshot the module holds.</summary>
    private CarouselBindOptions CurrentOptions => new(
        Orientation,
        Align,
        Loop,
        EffectiveSlidesToScroll,
        DragFree,
        Duration,
        SkipSnaps,
        ContainScroll,
        AutoPlay,
        EffectiveAutoPlayDelay,
        StopAutoPlayOnInteraction,
        StopAutoPlayOnMouseEnter);

    private object CreateOptions() => new
    {
        orientation = Orientation.ToDataValue(),
        align = Align.ToDataValue(),
        loop = Loop,
        slidesToScroll = EffectiveSlidesToScroll,
        dragFree = DragFree,
        duration = Duration,
        skipSnaps = SkipSnaps,
        containScroll = ContainScroll.ToDataValue(),
        autoPlay = AutoPlay,
        autoPlayDelay = EffectiveAutoPlayDelay,
        stopOnInteraction = StopAutoPlayOnInteraction,
        stopOnMouseEnter = StopAutoPlayOnMouseEnter,
    };

    private async Task InvokeModuleAsync(string method, object?[] arguments)
    {
        if (_disposed || !_hasViewport || _module is null)
        {
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, method, [_viewport, .. arguments, CreateOptions()]);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // A baked page has no module and a closed circuit has no receiver: nothing to scroll.
        }
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        switch (args.Key)
        {
            case "ArrowLeft" when Orientation == ShadcnOrientation.Horizontal:
            case "ArrowUp" when Orientation == ShadcnOrientation.Vertical:
                await ScrollPrevAsync();
                break;
            case "ArrowRight" when Orientation == ShadcnOrientation.Horizontal:
            case "ArrowDown" when Orientation == ShadcnOrientation.Vertical:
                await ScrollNextAsync();
                break;
            case "Home":
                await ScrollToAsync(0);
                break;
            case "End":
                await ScrollToAsync(Math.Max(0, _items.Count - 1));
                break;
        }
    }


    private string? Classes => MergeClass(CarouselVariants.Root);

}
