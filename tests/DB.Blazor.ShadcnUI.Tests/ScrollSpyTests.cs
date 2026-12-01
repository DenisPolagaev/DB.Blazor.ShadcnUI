using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>ScrollSpy</c> contract: the nav/list markup, the controlled and uncontrolled active
/// value, the JS module bind options and the click/keyboard paths that must work without the
/// observer.
/// </summary>
public class ScrollSpyTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-scroll-spy.js";

    private static readonly ScrollSpyItem[] Items =
    [
        new("introduction", "Introduction"),
        new("getting-started", "Getting Started"),
        new("usage", "Usage"),
    ];

    private readonly BunitJSModuleInterop _module;

    public ScrollSpyTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _module = JSInterop.SetupModule(ModulePath);
        _module.SetupVoid("bindScrollSpy");
        _module.SetupVoid("unbindScrollSpy");
        _module.SetupVoid("scrollTo");
    }

    [Fact]
    public void ScrollSpy_RendersTheNavigationAndEveryItem()
    {
        var cut = RenderSpy();

        var root = cut.Find("[data-slot='scroll-spy']");
        Assert.Equal("nav", root.LocalName);
        Assert.Equal("navigation", root.GetAttribute("role"));
        Assert.Equal("On this page", root.GetAttribute("aria-label"));
        Assert.Equal("vertical", root.GetAttribute("data-orientation"));
        Assert.Contains("cn-scroll-spy", Tokens(root.ClassName));

        var links = cut.FindAll("[data-slot='scroll-spy-item']");
        Assert.Equal(3, links.Count);
        Assert.Equal("Introduction", links[0].TextContent.Trim());
        Assert.Equal("#introduction", links[0].GetAttribute("href"));
        Assert.Equal("inactive", links[0].GetAttribute("data-state"));
    }

    [Fact]
    public void ScrollSpy_ControlledActiveIdMarksOnlyTheCurrentItem()
    {
        var cut = RenderSpy(configure: parameters => parameters
            .Add(p => p.ActiveId, "getting-started")
            .Add(p => p.ActiveIdChanged, (string? _) => { }));

        var links = cut.FindAll("[data-slot='scroll-spy-item']");
        Assert.Equal("inactive", links[0].GetAttribute("data-state"));
        Assert.Equal("active", links[1].GetAttribute("data-state"));
        Assert.Equal("location", links[1].GetAttribute("aria-current"));
        Assert.Null(links[0].GetAttribute("aria-current"));
    }

    [Fact]
    public void ScrollSpy_ClickActivatesTheItemAndNotifies()
    {
        var changes = new List<string?>();
        var cut = RenderSpy(configure: parameters => parameters
            .Add(p => p.ActiveIdChanged, (string? value) => changes.Add(value)));

        cut.FindAll("[data-slot='scroll-spy-item']")[2].Click();

        Assert.Equal(new[] { "usage" }, changes);
        var links = cut.FindAll("[data-slot='scroll-spy-item']");
        Assert.Equal("active", links[2].GetAttribute("data-state"));
        Assert.Equal("location", links[2].GetAttribute("aria-current"));
        Assert.Null(links[2].GetAttribute("aria-disabled"));
    }

    [Fact]
    public async Task ScrollSpy_ObserverReportUpdatesTheActiveItem()
    {
        var changes = new List<string?>();
        var cut = RenderSpy(configure: parameters => parameters
            .Add(p => p.ActiveIdChanged, (string? value) => changes.Add(value)));

        await cut.InvokeAsync(() => cut.Instance.OnActiveIdChanged("usage"));

        Assert.Equal(new[] { "usage" }, changes);
        Assert.Equal("active", cut.FindAll("[data-slot='scroll-spy-item']")[2].GetAttribute("data-state"));
        Assert.Equal("usage", cut.Find("[data-slot='scroll-spy']").GetAttribute("data-active-id"));
    }

    [Fact]
    public void ScrollSpy_ClickScrollsTheSectionByItsId()
    {
        var items = new[]
        {
            new ScrollSpyItem("intro-section", "Introduction", Value: "intro"),
            new ScrollSpyItem("usage-section", "Usage", Value: "usage"),
        };

        var cut = RenderSpy(items: items);
        cut.WaitForAssertion(() => Assert.Single(_module.Invocations["bindScrollSpy"]));

        cut.FindAll("[data-slot='scroll-spy-item']")[1].Click();

        var scroll = Assert.Single(_module.Invocations["scrollTo"]);
        Assert.Equal(2, scroll.Arguments.Count);
        Assert.IsType<ElementReference>(scroll.Arguments[0]);
        Assert.Equal("usage-section", scroll.Arguments[1]);
    }

    [Fact]
    public void ScrollSpy_BindsTheItemTableAndTheObserverOptions()
    {
        var cut = RenderSpy(
            offset: 24,
            configure: parameters => parameters
                .Add(p => p.ContainerSelector, "#docs-viewport")
                .Add(p => p.RootMargin, "0px 0px -50% 0px")
                .Add(p => p.SmoothScroll, false));

        cut.WaitForAssertion(() => Assert.Single(_module.Invocations["bindScrollSpy"]));

        var imports = JSInterop.Invocations["import"];
        Assert.Equal(ModulePath, imports[0].Arguments[0]);

        var bind = Assert.Single(_module.Invocations["bindScrollSpy"]);
        Assert.Equal(3, bind.Arguments.Count);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<ScrollSpy>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        var type = options.GetType();
        Assert.Equal("#docs-viewport", (string?)type.GetProperty("containerSelector")!.GetValue(options));
        Assert.Equal(24, (int)type.GetProperty("offset")!.GetValue(options)!);
        Assert.Equal("0px 0px -50% 0px", (string?)type.GetProperty("rootMargin")!.GetValue(options));
        Assert.False((bool)type.GetProperty("smoothScroll")!.GetValue(options)!);

        var table = Assert.IsAssignableFrom<System.Collections.IEnumerable>(type.GetProperty("items")!.GetValue(options));
        var first = table.Cast<object>().First();
        var itemType = first.GetType();
        Assert.Equal("introduction", (string?)itemType.GetProperty("id")!.GetValue(first));
        Assert.Equal("introduction", (string?)itemType.GetProperty("value")!.GetValue(first));
        Assert.False((bool)itemType.GetProperty("disabled")!.GetValue(first)!);
    }

    [Fact]
    public void ScrollSpy_RebindsOnlyWhenAnOptionChanges()
    {
        var cut = RenderSpy();
        cut.WaitForAssertion(() => Assert.Single(_module.Invocations["bindScrollSpy"]));

        // Same parameters: no second interop round trip.
        cut.Render(SpyParameters(items: Items));
        Assert.Single(_module.Invocations["bindScrollSpy"]);

        cut.Render(SpyParameters(items: Items, offset: 32));
        cut.WaitForAssertion(() => Assert.Equal(2, _module.Invocations["bindScrollSpy"].Count));
    }

    [Fact]
    public async Task ScrollSpy_DisposeUnbindsTheObserver()
    {
        var cut = RenderSpy();
        cut.WaitForAssertion(() => Assert.Single(_module.Invocations["bindScrollSpy"]));

        await cut.Instance.DisposeAsync();

        var unbind = Assert.Single(_module.Invocations["unbindScrollSpy"]);
        Assert.IsType<ElementReference>(unbind.Arguments[0]);
    }

    [Fact]
    public void ScrollSpy_DisabledRendersInertMarkupAndDoesNotBind()
    {
        var cut = RenderSpy(configure: parameters => parameters.Add(p => p.Disabled, true));

        var root = cut.Find("[data-slot='scroll-spy']");
        Assert.Equal("true", root.GetAttribute("aria-disabled"));
        Assert.All(
            cut.FindAll("[data-slot='scroll-spy-item']"),
            link =>
            {
                Assert.Equal("true", link.GetAttribute("aria-disabled"));
                Assert.Equal("-1", link.GetAttribute("tabindex"));
            });
        Assert.Empty(_module.Invocations["bindScrollSpy"]);
    }

    [Fact]
    public void ScrollSpy_EmptyItemsRenderAnEmptyNavigationAndSkipBinding()
    {
        var cut = RenderSpy(items: []);

        Assert.Empty(cut.FindAll("[data-slot='scroll-spy-item']"));
        Assert.NotNull(cut.Find("[data-slot='scroll-spy']"));
        Assert.Empty(_module.Invocations["bindScrollSpy"]);
    }

    [Fact]
    public void ScrollSpy_HorizontalOrientationUsesARow()
    {
        var cut = RenderSpy(configure: parameters => parameters
            .Add(p => p.Orientation, ShadcnOrientation.Horizontal)
            .Add(p => p.AriaLabel, "Sections"));

        var root = cut.Find("[data-slot='scroll-spy']");
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.Equal("Sections", root.GetAttribute("aria-label"));
        Assert.Contains("flex-row", Tokens(root.ClassName));
        Assert.DoesNotContain("flex-col", Tokens(root.ClassName));
    }

    [Fact]
    public void ScrollSpy_RendersItemIconsAndTheIndicator()
    {
        var items = new[]
        {
            new ScrollSpyItem("one", "One", Icon: builder => builder.AddContent(0, "★")),
            new ScrollSpyItem("two", "Two", Icon: builder => builder.AddContent(0, "☆")),
        };

        var cut = RenderSpy(items: items, configure: parameters => parameters
            .Add(p => p.ShowIndicator, true)
            .Add(p => p.ActiveId, "two"));

        var icons = cut.FindAll("[data-slot='scroll-spy-item-icon']");
        Assert.Equal(2, icons.Count);
        Assert.Equal("★", icons[0].TextContent.Trim());

        Assert.Empty(cut.FindAll("[data-slot='scroll-spy-item'][data-state='inactive'] [data-slot='scroll-spy-indicator']"));
        Assert.Single(cut.FindAll("[data-slot='scroll-spy-item'][data-state='active'] [data-slot='scroll-spy-indicator']"));
    }

    [Theory]
    [InlineData(" ")]
    public void ScrollSpy_KeyboardActivatesTheItem(string key)
    {
        var changes = new List<string?>();
        var cut = RenderSpy(configure: parameters => parameters
            .Add(p => p.ActiveIdChanged, (string? value) => changes.Add(value)));

        cut.FindAll("[data-slot='scroll-spy-item']")[1].KeyDown(new KeyboardEventArgs { Key = key });

        Assert.Equal(new[] { "getting-started" }, changes);
        Assert.Equal("active", cut.FindAll("[data-slot='scroll-spy-item']")[1].GetAttribute("data-state"));
    }

    [Fact]
    public void ScrollSpy_EnterActivatesTheItemThroughTheAnchorClick()
    {
        var changes = new List<string?>();
        var cut = RenderSpy(configure: parameters => parameters
            .Add(p => p.ActiveIdChanged, (string? value) => changes.Add(value)));

        // An <a href="#…"> turns Enter into a click; the component must not also handle Enter in
        // keydown, or a controlled parent sees the change twice.
        cut.FindAll("[data-slot='scroll-spy-item']")[1].Click();

        Assert.Equal(new[] { "getting-started" }, changes);
    }

    private IRenderedComponent<ScrollSpy> RenderSpy(
        IReadOnlyList<ScrollSpyItem>? items = null,
        int offset = 0,
        Action<ComponentParameterCollectionBuilder<ScrollSpy>>? configure = null) =>
        Render<ScrollSpy>(parameters =>
        {
            SpyParameters(items ?? Items, offset)(parameters);
            configure?.Invoke(parameters);
        });

    private static Action<ComponentParameterCollectionBuilder<ScrollSpy>> SpyParameters(
        IReadOnlyList<ScrollSpyItem> items,
        int offset = 0) =>
        parameters => parameters
            .Add(p => p.Items, items)
            .Add(p => p.Offset, offset);

    private static string[] Tokens(string? classes) =>
        (classes ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
