using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the Carousel family: the shadcn/ui markup contract (slots, ARIA, class lists, snap
/// utilities) and the bridge to <c>wwwroot/dp-carousel.js</c> that replaces embla-carousel.
/// </summary>
public class CarouselTests : BunitContext
{
    private const string CarouselModulePath = "./_content/DB.Blazor.ShadcnUI/dp-carousel.js";

    public CarouselTests()
    {
        // Components import their module in OnAfterRender; loose mode records the calls instead of
        // failing, and tests that assert the invocations add a module setup of their own.
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Carousel_RendersTheRegionContract()
    {
        var cut = RenderCarousel();

        var root = cut.Find("[data-slot='carousel']");
        Assert.Equal("region", root.GetAttribute("role"));
        Assert.Equal("carousel", root.GetAttribute("aria-roledescription"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        // The tsx class list of the root is only `relative`; nothing invented is added.
        Assert.Equal("relative", root.ClassName);
    }

    [Fact]
    public void Carousel_ReportsTheVerticalOrientation()
    {
        var cut = RenderCarousel(ShadcnOrientation.Vertical);

        Assert.Equal("vertical", cut.Find("[data-slot='carousel']").GetAttribute("data-orientation"));
    }

    [Theory]
    [InlineData(ShadcnOrientation.Horizontal, "flex -ml-4", "pl-4")]
    [InlineData(ShadcnOrientation.Vertical, "flex -mt-4 flex-col", "pt-4")]
    public void CarouselContent_RendersTheViewportAndTheTrack(
        ShadcnOrientation orientation,
        string trackClasses,
        string itemSpacing)
    {
        var cut = RenderCarousel(orientation);

        var viewport = cut.Find("[data-slot='carousel-content']");
        Assert.Equal("overflow-hidden", viewport.ClassName);

        var track = viewport.QuerySelector("div");
        Assert.NotNull(track);
        Assert.Equal(trackClasses, track!.ClassName);

        var item = cut.Find("[data-slot='carousel-item']");
        Assert.Contains(itemSpacing, item.ClassName!.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    [Theory]
    [InlineData(CarouselAlign.Start, "snap-start")]
    [InlineData(CarouselAlign.Center, "snap-center")]
    [InlineData(CarouselAlign.End, "snap-end")]
    public void CarouselItem_RendersTheSlideContractAndSnapAlignment(CarouselAlign align, string snap)
    {
        var cut = RenderCarousel(align: align);

        var item = cut.Find("[data-slot='carousel-item']");
        Assert.Equal("group", item.GetAttribute("role"));
        Assert.Equal("slide", item.GetAttribute("aria-roledescription"));

        var classes = item.ClassName!.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains("min-w-0", classes);
        Assert.Contains("shrink-0", classes);
        Assert.Contains("grow-0", classes);
        Assert.Contains("basis-full", classes);
        Assert.Contains("pl-4", classes);
        // The Tailwind snap utility is the no-embla equivalent of the `align` option.
        Assert.Contains(snap, classes);
    }

    [Fact]
    public void CarouselButtons_RenderTheOutlineIconSmContract()
    {
        var cut = RenderCarousel();

        var previous = cut.Find("button[data-slot='carousel-previous']");
        Assert.Equal("outline", previous.GetAttribute("data-variant"));
        Assert.Equal("icon-sm", previous.GetAttribute("data-size"));
        Assert.Contains("cn-button", previous.ClassName);
        Assert.Contains("cn-carousel-previous", previous.ClassName);
        Assert.Contains("absolute", previous.ClassName);
        Assert.Contains("touch-manipulation", previous.ClassName);
        Assert.Contains("-left-12", previous.ClassName);
        Assert.Contains("cn-rtl-flip", previous.QuerySelector("svg")!.ClassName);
        Assert.Equal("Previous slide", previous.QuerySelector("span.sr-only")!.TextContent.Trim());

        var next = cut.Find("button[data-slot='carousel-next']");
        Assert.Equal("outline", next.GetAttribute("data-variant"));
        Assert.Equal("icon-sm", next.GetAttribute("data-size"));
        Assert.Contains("cn-carousel-next", next.ClassName);
        Assert.Contains("-right-12", next.ClassName);
        Assert.Contains("cn-rtl-flip", next.QuerySelector("svg")!.ClassName);
        Assert.Equal("Next slide", next.QuerySelector("span.sr-only")!.TextContent.Trim());
    }

    [Fact]
    public void CarouselButtons_AreDisabledUntilTheModuleReportsAnEdge()
    {
        var cut = RenderCarousel();

        // The module has not reported yet (no JS in bUnit), so both edges are closed.
        Assert.True(cut.Find("button[data-slot='carousel-previous']").HasAttribute("disabled"));
        Assert.True(cut.Find("button[data-slot='carousel-next']").HasAttribute("disabled"));
    }

    [Fact]
    public void CarouselButtons_FollowTheVerticalOrientation()
    {
        var cut = RenderCarousel(ShadcnOrientation.Vertical);

        Assert.Contains("-top-12", cut.Find("button[data-slot='carousel-previous']").ClassName);
        Assert.Contains("rotate-90", cut.Find("button[data-slot='carousel-previous']").ClassName);
        Assert.Contains("-bottom-12", cut.Find("button[data-slot='carousel-next']").ClassName);
        Assert.Contains("rotate-90", cut.Find("button[data-slot='carousel-next']").ClassName);
    }

    [Fact]
    public async Task Carousel_MirrorsTheStateTheModuleReports()
    {
        var reported = new List<int>();
        var cut = RenderCarousel(selectedIndexChanged: index => reported.Add(index));

        Assert.Equal(new[] { 0, 1, 2 }, cut.Instance.ScrollSnaps.ToArray());

        await cut.InvokeAsync(() => cut.Instance.OnScrollState(2, true, false));

        Assert.Equal(2, cut.Instance.SelectedIndex);
        Assert.True(cut.Instance.CanScrollPrev);
        Assert.False(cut.Instance.CanScrollNext);
        Assert.Equal(new[] { 2 }, reported.ToArray());
        Assert.False(cut.Find("button[data-slot='carousel-previous']").HasAttribute("disabled"));
        Assert.True(cut.Find("button[data-slot='carousel-next']").HasAttribute("disabled"));

        // The same state again is not a change: no second SelectedIndexChanged.
        await cut.InvokeAsync(() => cut.Instance.OnScrollState(2, true, false));
        Assert.Equal(new[] { 2 }, reported.ToArray());
    }

    [Fact]
    public async Task Carousel_ForwardsSettleAndDragCallbacks()
    {
        var settled = new List<int>();
        var dragStarts = 0;
        var dragEnds = 0;
        var cut = Render<Carousel>(parameters => parameters
            .Add(p => p.Settled, (int index) => settled.Add(index))
            .Add(p => p.DragStarted, () => dragStarts++)
            .Add(p => p.DragEnded, () => dragEnds++)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<CarouselContent>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(content =>
                {
                    content.OpenComponent<CarouselItem>(0);
                    content.AddAttribute(1, "ChildContent", (RenderFragment)(item => item.AddContent(0, "One")));
                    content.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        await cut.InvokeAsync(() => cut.Instance.OnDragStart());
        await cut.InvokeAsync(() => cut.Instance.OnDragEnd());
        await cut.InvokeAsync(() => cut.Instance.OnSettled(2));

        Assert.Equal(1, dragStarts);
        Assert.Equal(1, dragEnds);
        Assert.Equal(new[] { 2 }, settled.ToArray());
    }

    [Fact]
    public void Carousel_ImportsTheModuleAndBindsTheViewport()
    {
        var module = JSInterop.SetupModule(CarouselModulePath);
        module.SetupVoid("bindCarousel");

        var cut = RenderCarousel(loop: true, slidesToScroll: 2);
        Assert.NotEmpty(cut.FindAll("[data-slot='carousel-item']"));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCarousel"]));

        var imports = JSInterop.Invocations["import"];
        Assert.Single(imports);
        Assert.Equal(CarouselModulePath, imports[0].Arguments[0]);

        var bind = Assert.Single(module.Invocations["bindCarousel"]);
        Assert.Equal(3, bind.Arguments.Count);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<Carousel>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        var type = options.GetType();
        Assert.Equal("horizontal", (string?)type.GetProperty("orientation")!.GetValue(options));
        Assert.Equal("start", (string?)type.GetProperty("align")!.GetValue(options));
        Assert.True((bool)type.GetProperty("loop")!.GetValue(options)!);
        Assert.Equal(2, (int)type.GetProperty("slidesToScroll")!.GetValue(options)!);
    }

    [Fact]
    public void Carousel_ForwardsTheEmblaOptionsAndTheAutoplayPlugin()
    {
        var module = JSInterop.SetupModule(CarouselModulePath);
        module.SetupVoid("bindCarousel");

        var cut = RenderCarousel(
            dragFree: true,
            duration: 450,
            skipSnaps: false,
            containScroll: CarouselContainScroll.KeepSnaps,
            autoPlay: true,
            autoPlayDelay: 1500,
            stopAutoPlayOnInteraction: false,
            stopAutoPlayOnMouseEnter: true);

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCarousel"]));

        var options = module.Invocations["bindCarousel"][0].Arguments[2]!;
        var type = options.GetType();
        Assert.True((bool)type.GetProperty("dragFree")!.GetValue(options)!);
        Assert.Equal(450, (int)type.GetProperty("duration")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("skipSnaps")!.GetValue(options)!);
        Assert.Equal("keepSnaps", (string?)type.GetProperty("containScroll")!.GetValue(options));
        Assert.True((bool)type.GetProperty("autoPlay")!.GetValue(options)!);
        Assert.Equal(1500, (int)type.GetProperty("autoPlayDelay")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("stopOnInteraction")!.GetValue(options)!);
        Assert.True((bool)type.GetProperty("stopOnMouseEnter")!.GetValue(options)!);
    }

    [Fact]
    public void Carousel_UsesTheEmblaDefaultsForTheNewOptions()
    {
        var module = JSInterop.SetupModule(CarouselModulePath);
        module.SetupVoid("bindCarousel");

        var cut = RenderCarousel();

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCarousel"]));

        var options = module.Invocations["bindCarousel"][0].Arguments[2]!;
        var type = options.GetType();
        Assert.False((bool)type.GetProperty("dragFree")!.GetValue(options)!);
        Assert.Null(type.GetProperty("duration")!.GetValue(options));
        // The port skips clamped duplicate snaps so an arrow click always visibly moves.
        Assert.True((bool)type.GetProperty("skipSnaps")!.GetValue(options)!);
        Assert.Equal("trimSnaps", (string?)type.GetProperty("containScroll")!.GetValue(options));
        Assert.False((bool)type.GetProperty("autoPlay")!.GetValue(options)!);
        Assert.Equal(4000, (int)type.GetProperty("autoPlayDelay")!.GetValue(options)!);
        Assert.True((bool)type.GetProperty("stopOnInteraction")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("stopOnMouseEnter")!.GetValue(options)!);
    }

    [Fact]
    public void Carousel_ClampsANonPositiveAutoplayDelay()
    {
        var module = JSInterop.SetupModule(CarouselModulePath);
        module.SetupVoid("bindCarousel");

        var cut = RenderCarousel(autoPlay: true, autoPlayDelay: 0);

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCarousel"]));

        var options = module.Invocations["bindCarousel"][0].Arguments[2]!;
        Assert.Equal(4000, (int)options.GetType().GetProperty("autoPlayDelay")!.GetValue(options)!);
    }

    [Fact]
    public void Carousel_RebindsWhenAnOptionChanges()
    {
        var module = JSInterop.SetupModule(CarouselModulePath);
        module.SetupVoid("bindCarousel");

        var cut = RenderCarousel(autoPlay: false);
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCarousel"]));

        cut.Render(parameters =>
        {
            parameters
                .Add(p => p.AutoPlay, true)
                .Add(p => p.AutoPlayDelay, 500)
                .Add(p => p.Loop, true);
            AddContent(parameters);
        });

        cut.WaitForAssertion(() => Assert.Equal(2, module.Invocations["bindCarousel"].Count));
        var options = module.Invocations["bindCarousel"][1].Arguments[2]!;
        var type = options.GetType();
        Assert.True((bool)type.GetProperty("autoPlay")!.GetValue(options)!);
        Assert.Equal(500, (int)type.GetProperty("autoPlayDelay")!.GetValue(options)!);
        Assert.True((bool)type.GetProperty("loop")!.GetValue(options)!);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Carousel_DragFreeDropsTheSnapUtility(bool dragFree, bool hasSnap)
    {
        var cut = RenderCarousel(dragFree: dragFree);

        var classes = cut.Find("[data-slot='carousel-item']").ClassName!.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(hasSnap, classes.Contains("snap-start"));
        // Free mode is the only thing that changes the slide contract.
        Assert.Contains("basis-full", classes);
        Assert.Contains("pl-4", classes);
    }

    [Fact]
    public void Carousel_ReportsTheTrimmedSnapListFromTheModule()
    {
        var cut = RenderCarousel(containScroll: CarouselContainScroll.TrimSnaps);

        Assert.Equal(new[] { 0, 1, 2 }, cut.Instance.ScrollSnaps.ToArray());

        cut.Instance.OnScrollSnaps([0, 2]);

        Assert.Equal(new[] { 0, 2 }, cut.Instance.ScrollSnaps.ToArray());

        // An empty report (nothing measured) falls back to one snap per rendered slide.
        cut.Instance.OnScrollSnaps([]);
        Assert.Equal(new[] { 0, 1, 2 }, cut.Instance.ScrollSnaps.ToArray());
    }

    [Fact]
    public void Carousel_IgnoresNegativeSnapIndices()
    {
        var cut = RenderCarousel();

        cut.Instance.OnScrollSnaps([0, -1, 1]);

        Assert.Equal(new[] { 0, 1 }, cut.Instance.ScrollSnaps.ToArray());
    }

    [Fact]
    public async Task Carousel_UnbindsWithTheInstanceReference()
    {
        var module = JSInterop.SetupModule(CarouselModulePath);
        module.SetupVoid("bindCarousel");
        module.SetupVoid("unbindCarousel");

        var cut = RenderCarousel();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCarousel"]));

        await cut.Instance.DisposeAsync();

        // The module ignores a stale unbind from an older instance on the same reused DOM node, so
        // the reference must travel with the unbind call.
        var unbind = Assert.Single(module.Invocations["unbindCarousel"]);
        Assert.Equal(2, unbind.Arguments.Count);
        Assert.IsType<DotNetObjectReference<Carousel>>(unbind.Arguments[1]);
    }

    [Fact]
    public async Task CarouselNext_ClickInvokesTheModule()
    {
        var module = JSInterop.SetupModule(CarouselModulePath);
        module.SetupVoid("scrollCarousel");

        var cut = RenderCarousel();
        await cut.InvokeAsync(() => cut.Instance.OnScrollState(0, true, true));

        cut.Find("button[data-slot='carousel-next']").Click();
        cut.Find("button[data-slot='carousel-previous']").Click();

        cut.WaitForAssertion(() => Assert.Equal(2, module.Invocations["scrollCarousel"].Count));

        var calls = module.Invocations["scrollCarousel"];
        Assert.Equal("next", calls[0].Arguments[1]);
        Assert.Equal("prev", calls[1].Arguments[1]);
    }

    [Fact]
    public async Task Carousel_RootHandlesTheArrowKeysAndHomeEnd()
    {
        var module = JSInterop.SetupModule(CarouselModulePath);
        module.SetupVoid("scrollCarousel");
        module.SetupVoid("scrollCarouselTo");

        var cut = RenderCarousel();
        await cut.InvokeAsync(() => cut.Instance.OnScrollState(0, true, true));

        var root = cut.Find("[data-slot='carousel']");
        await root.TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "ArrowRight" });
        await root.TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "ArrowLeft" });
        await root.TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "Home" });
        await root.TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "End" });

        var paging = module.Invocations["scrollCarousel"];
        Assert.Equal(2, paging.Count);
        Assert.Equal("next", paging[0].Arguments[1]);
        Assert.Equal("prev", paging[1].Arguments[1]);

        var jumps = module.Invocations["scrollCarouselTo"];
        Assert.Equal(2, jumps.Count);
        Assert.Equal(0, jumps[0].Arguments[1]);
        Assert.Equal(2, jumps[1].Arguments[1]);
    }

    [Fact]
    public void Carousel_ConsumerClassesMergeIntoTheRightElements()
    {
        var cut = RenderCarousel(
            rootClass: "w-full max-w-xs",
            contentClass: "-ml-2",
            itemClass: "basis-1/2",
            previousClass: "hidden sm:inline-flex",
            nextClass: "hidden sm:inline-flex");

        var root = cut.Find("[data-slot='carousel']");
        Assert.Contains("relative", root.ClassName);
        Assert.Contains("w-full", root.ClassName);
        Assert.Contains("max-w-xs", root.ClassName);

        var track = cut.Find("[data-slot='carousel-content'] div");
        Assert.Contains("-ml-2", track.ClassName);
        Assert.DoesNotContain("-ml-4", track.ClassName);

        var item = cut.Find("[data-slot='carousel-item']");
        Assert.Contains("basis-1/2", item.ClassName);
        Assert.DoesNotContain("basis-full", item.ClassName);

        Assert.Contains("hidden", cut.Find("button[data-slot='carousel-previous']").ClassName);
        Assert.Contains("sm:inline-flex", cut.Find("button[data-slot='carousel-next']").ClassName);
    }

    [Fact]
    public void CarouselPrevious_AcceptsVariantAndSizeOverrides()
    {
        var previous = Render<CarouselPrevious>(parameters => parameters
            .Add(p => p.Variant, ButtonVariant.Ghost)
            .Add(p => p.Size, ButtonSize.IconLg));

        var previousButton = previous.Find("button[data-slot='carousel-previous']");
        Assert.Equal("ghost", previousButton.GetAttribute("data-variant"));
        Assert.Equal("icon-lg", previousButton.GetAttribute("data-size"));
        Assert.Contains("cn-button-variant-ghost", previousButton.ClassName);
        Assert.Contains("cn-button-size-icon-lg", previousButton.ClassName);

        var next = Render<CarouselNext>(parameters => parameters
            .Add(p => p.Variant, ButtonVariant.Secondary)
            .Add(p => p.Size, ButtonSize.Icon));

        var nextButton = next.Find("button[data-slot='carousel-next']");
        Assert.Equal("secondary", nextButton.GetAttribute("data-variant"));
        Assert.Equal("icon", nextButton.GetAttribute("data-size"));
        Assert.Contains("cn-button-variant-secondary", nextButton.ClassName);
        Assert.Contains("cn-button-size-icon", nextButton.ClassName);
    }

    private IRenderedComponent<Carousel> RenderCarousel(
        ShadcnOrientation orientation = ShadcnOrientation.Horizontal,
        CarouselAlign align = CarouselAlign.Start,
        bool loop = false,
        int slidesToScroll = 1,
        bool dragFree = false,
        int? duration = null,
        bool skipSnaps = true,
        CarouselContainScroll containScroll = CarouselContainScroll.TrimSnaps,
        bool autoPlay = false,
        int autoPlayDelay = 4000,
        bool stopAutoPlayOnInteraction = true,
        bool stopAutoPlayOnMouseEnter = false,
        string? rootClass = null,
        string? contentClass = null,
        string? itemClass = null,
        string? previousClass = null,
        string? nextClass = null,
        Action<int>? selectedIndexChanged = null)
    {
        return Render<Carousel>(parameters =>
        {
            parameters
                .Add(p => p.Orientation, orientation)
                .Add(p => p.Align, align)
                .Add(p => p.Loop, loop)
                .Add(p => p.SlidesToScroll, slidesToScroll)
                .Add(p => p.DragFree, dragFree)
                .Add(p => p.Duration, duration)
                .Add(p => p.SkipSnaps, skipSnaps)
                .Add(p => p.ContainScroll, containScroll)
                .Add(p => p.AutoPlay, autoPlay)
                .Add(p => p.AutoPlayDelay, autoPlayDelay)
                .Add(p => p.StopAutoPlayOnInteraction, stopAutoPlayOnInteraction)
                .Add(p => p.StopAutoPlayOnMouseEnter, stopAutoPlayOnMouseEnter);

            if (rootClass is not null)
            {
                parameters.Add(p => p.Class, rootClass);
            }

            if (selectedIndexChanged is not null)
            {
                parameters.Add(p => p.SelectedIndexChanged,
                    EventCallback.Factory.Create<int>(this, selectedIndexChanged));
            }

            AddContent(parameters, contentClass, itemClass, previousClass, nextClass);
        });
    }

    /// <summary>The content, three slides and the two arrows, as every carousel render needs them.</summary>
    private static void AddContent(
        ComponentParameterCollectionBuilder<Carousel> parameters,
        string? contentClass = null,
        string? itemClass = null,
        string? previousClass = null,
        string? nextClass = null)
    {
        parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<CarouselContent>(0);
            if (contentClass is not null)
            {
                builder.AddAttribute(1, "Class", contentClass);
            }

            builder.AddAttribute(2, "ChildContent", (RenderFragment)(content =>
            {
                for (var index = 0; index < 3; index++)
                {
                    content.OpenComponent<CarouselItem>(index * 4);
                    if (itemClass is not null)
                    {
                        content.AddAttribute((index * 4) + 1, "Class", itemClass);
                    }

                    content.AddAttribute((index * 4) + 3, "ChildContent",
                        (RenderFragment)(slide => slide.AddContent(0, $"Slide {index + 1}")));
                    content.CloseComponent();
                }
            }));
            builder.CloseComponent();

            builder.OpenComponent<CarouselPrevious>(20);
            if (previousClass is not null)
            {
                builder.AddAttribute(21, "Class", previousClass);
            }

            builder.CloseComponent();

            builder.OpenComponent<CarouselNext>(30);
            if (nextClass is not null)
            {
                builder.AddAttribute(31, "Class", nextClass);
            }

            builder.CloseComponent();
        });
    }
}
