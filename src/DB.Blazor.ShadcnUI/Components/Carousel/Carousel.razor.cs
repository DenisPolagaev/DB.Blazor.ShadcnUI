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
/// Options without a native equivalent (<c>dragFree</c>, <c>duration</c>, <c>skipSnaps</c>,
/// <c>containScroll</c>, …) and the plugin system (autoplay, wheel gestures, …) are not ported:
/// they describe embla's own drag physics. <see cref="Loop"/> is supported without slide cloning —
/// next on the last snap wraps to the first slide and prev on the first wraps to the last with one
/// smooth programmatic scroll. embla's seamless wrap-around (cloned slides) is therefore not
/// reproduced; the API behaviour (wrapping, edge flags) is.
/// </para>
/// <para>
/// <see cref="Align"/> is expressed with the Tailwind snap utilities on the slides
/// (<c>snap-start</c>/<c>snap-center</c>/<c>snap-end</c>) — the dependency-free equivalent of
/// embla's <c>align</c> option. The module aligns every programmatic scroll exactly on its own; a
/// host that also wants the browser to snap can set a <c>scroll-snap-type</c> rule on the
/// <see cref="CarouselContent"/> viewport. embla's drag physics is not reproduced: the arrows and
/// the arrow/Home/End keys are the interaction surface.
/// </para>
/// </remarks>
public partial class Carousel : ShadcnComponent, IAsyncDisposable
{
    /// <summary>The carousel module; the library has no single JS entry point for it.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-carousel.js";

    private readonly List<CarouselItem> _items = [];
    private readonly List<int> _scrollSnaps = [];
    private (ShadcnOrientation Orientation, CarouselAlign Align, bool Loop, int SlidesToScroll)? _boundOptions;
    private ElementReference _viewport;
    private bool _hasViewport;
    private bool _needsBind = true;
    private bool _disposed;
    private int _selectedIndex;
    private bool _canScrollPrev;
    private bool _canScrollNext;
    private IJSObjectReference? _module;
    private DotNetObjectReference<Carousel>? _self;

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

    /// <summary>Raised when the selected slide changes (the embla <c>select</c> event).</summary>
    [Parameter]
    public EventCallback<int> SelectedIndexChanged { get; set; }

    /// <summary><see cref="CarouselContent"/> and the arrow buttons.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Index of the slide currently aligned with the viewport, 0 based.</summary>
    public int SelectedIndex => _selectedIndex;

    /// <summary>True while the carousel can scroll towards the first slide.</summary>
    public bool CanScrollPrev => _canScrollPrev;

    /// <summary>True while the carousel can scroll towards the last slide.</summary>
    public bool CanScrollNext => _canScrollNext;

    /// <summary>
    /// One snap index per rendered slide, in DOM order (the embla <c>scrollSnapList()</c>
    /// equivalent the API example reads). embla may report fewer entries when a partially visible
    /// slide cannot be aligned; the module always lands on the nearest reachable item.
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

        var current = (Orientation, Align, Loop, SlidesToScroll: EffectiveSlidesToScroll);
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
            _module ??= await Js.InvokeAsync<IJSObjectReference>("import", ModulePath);
            if (_module is null)
            {
                // A hand-written JS runtime mock can answer the import with null: the markup is
                // still correct, only the scroll behaviour is missing.
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await _module.InvokeVoidAsync("bindCarousel", _viewport, _self, CreateOptions());
            _boundOptions = (Orientation, Align, Loop, EffectiveSlidesToScroll);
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

        if (_module is null)
        {
            return;
        }

        try
        {
            await _module.InvokeVoidAsync("unbindCarousel", viewport);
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
            if (_hasViewport)
            {
                try
                {
                    await _module.InvokeVoidAsync("unbindCarousel", _viewport);
                }
                catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
                {
                }
            }

            try
            {
                await _module.DisposeAsync();
            }
            catch (Exception exception) when (exception is JSException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        _self?.Dispose();
        StateChanged = null;
        GC.SuppressFinalize(this);
    }

    /// <summary>The positive slide count the module should advance by.</summary>
    private int EffectiveSlidesToScroll => SlidesToScroll < 1 ? 1 : SlidesToScroll;

    private object CreateOptions() => new
    {
        orientation = Orientation.ToDataValue(),
        align = Align.ToDataValue(),
        loop = Loop,
        slidesToScroll = EffectiveSlidesToScroll,
    };

    private async Task InvokeModuleAsync(string method, object?[] arguments)
    {
        if (_disposed || !_hasViewport || _module is null)
        {
            return;
        }

        try
        {
            await _module.InvokeVoidAsync(method, [_viewport, .. arguments, CreateOptions()]);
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
}
