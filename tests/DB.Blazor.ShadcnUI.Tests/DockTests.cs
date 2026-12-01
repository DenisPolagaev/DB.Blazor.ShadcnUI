using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="Dock"/> contract: the item markup, the link/button choice, the active dot and
/// badge, the labels/tooltip switch, all four positions, the option snapshot handed to
/// <c>dp-dock.js</c>, rebinding and the unbind lifecycle.
/// </summary>
public class DockTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-dock.js";

    public DockTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private BunitJSModuleInterop SetupModule()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindDock");
        module.SetupVoid("unbindDock");
        return module;
    }

    private IRenderedComponent<Dock> RenderDock(
        Action<ComponentParameterCollectionBuilder<Dock>>? configure = null)
    {
        return Render<Dock>(parameters => configure?.Invoke(parameters));
    }

    private static RenderFragment Glyph(string value) => builder => builder.AddContent(0, value);

    private static IReadOnlyList<DockItem> Items(params DockItem[] items) => items;

    [Fact]
    public void Dock_RendersANavigationWithTheLocalizedLabel()
    {
        var cut = RenderDock();

        var root = cut.Find("[data-slot='dock']");
        Assert.Equal("NAV", root.TagName);
        Assert.Equal("Application dock", root.GetAttribute("aria-label"));
        Assert.Equal("bottom", root.GetAttribute("data-position"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.Equal("list", cut.Find("[data-slot='dock-items']").GetAttribute("role"));
    }

    [Fact]
    public void Dock_UsesTheExplicitAriaLabel()
    {
        var cut = RenderDock(parameters => parameters.Add(dock => dock.AriaLabel, "Editor tools"));

        Assert.Equal("Editor tools", cut.Find("[data-slot='dock']").GetAttribute("aria-label"));
    }

    [Fact]
    public void Dock_RendersLinksAndButtonsDependingOnHref()
    {
        var cut = RenderDock(parameters => parameters.Add(dock => dock.Items, Items(
            new DockItem("home", "Home", Glyph("H"), Href: "/"),
            new DockItem("search", "Search", Glyph("S")))));

        var triggers = cut.FindAll("[data-slot='dock-trigger']");
        Assert.Equal(2, triggers.Count);
        Assert.Equal("A", triggers[0].TagName);
        Assert.Equal("/", triggers[0].GetAttribute("href"));
        Assert.Equal("BUTTON", triggers[1].TagName);
        Assert.Equal("button", triggers[1].GetAttribute("type"));
        Assert.Equal("Home", triggers[0].GetAttribute("aria-label"));
    }

    [Fact]
    public void Dock_MarksTheActiveItemWithADotAndAriaCurrent()
    {
        var cut = RenderDock(parameters => parameters.Add(dock => dock.Items, Items(
            new DockItem("home", "Home", Glyph("H"), Active: true),
            new DockItem("search", "Search", Glyph("S")))));

        var items = cut.FindAll("[data-slot='dock-item']");
        Assert.Equal("true", items[0].GetAttribute("data-active"));
        Assert.Null(items[1].GetAttribute("data-active"));
        Assert.Single(cut.FindAll("[data-slot='dock-active']"));
        Assert.Equal("page", items[0].QuerySelector("[data-slot='dock-trigger']")!.GetAttribute("aria-current"));
    }

    [Fact]
    public void Dock_RendersTheBadge()
    {
        var cut = RenderDock(parameters => parameters.Add(dock => dock.Items, Items(
            new DockItem("mail", "Mail", Glyph("M"), Badge: "4"))));

        Assert.Equal("4", cut.Find("[data-slot='dock-badge']").TextContent.Trim());
    }

    [Fact]
    public void Dock_ShowLabelsRendersPersistentLabelsAndDropsTheTooltip()
    {
        var cut = RenderDock(parameters => parameters
            .Add(dock => dock.ShowLabels, true)
            .Add(dock => dock.Items, Items(new DockItem("home", "Home", Glyph("H")))));

        Assert.Equal("true", cut.Find("[data-slot='dock']").GetAttribute("data-labels"));
        Assert.Equal("Home", cut.Find("[data-slot='dock-label']").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-slot='dock-tooltip']"));
    }

    [Fact]
    public void Dock_TooltipIsDescribedByItsTrigger()
    {
        var cut = RenderDock(parameters => parameters.Add(dock => dock.Items, Items(
            new DockItem("home", "Home", Glyph("H")))));

        var trigger = cut.Find("[data-slot='dock-trigger']");
        var tooltip = cut.Find("[data-slot='dock-tooltip']");
        Assert.Equal("tooltip", tooltip.GetAttribute("role"));
        Assert.Equal(tooltip.GetAttribute("id"), trigger.GetAttribute("aria-describedby"));
        Assert.Equal("Home", tooltip.TextContent.Trim());
    }

    [Theory]
    [InlineData(DockPosition.Bottom, "bottom", "horizontal")]
    [InlineData(DockPosition.Top, "top", "horizontal")]
    [InlineData(DockPosition.Left, "left", "vertical")]
    [InlineData(DockPosition.Right, "right", "vertical")]
    public void Dock_MapsEveryPositionToItsAxis(DockPosition position, string name, string orientation)
    {
        var cut = RenderDock(parameters => parameters.Add(dock => dock.Position, position));
        var root = cut.Find("[data-slot='dock']");

        Assert.Equal(name, root.GetAttribute("data-position"));
        Assert.Equal(orientation, root.GetAttribute("data-orientation"));
    }

    [Fact]
    public void Dock_ExposesTheSizeAndScaleAsCustomProperties()
    {
        var cut = RenderDock(parameters => parameters
            .Add(dock => dock.IconSize, 48)
            .Add(dock => dock.Magnification, 1.8)
            .Add(dock => dock.MaxScale, 1.25));

        var style = cut.Find("[data-slot='dock']").GetAttribute("style") ?? string.Empty;
        Assert.Contains("--cn-dock-size: 48px", style);
        Assert.Contains("--cn-dock-max-scale: 1.25", style);
    }

    [Fact]
    public void Dock_ReadsLargeMagnificationAsTheMagicUiPixelSize()
    {
        var cut = RenderDock(parameters => parameters
            .Add(dock => dock.IconSize, 40)
            .Add(dock => dock.Magnification, 60));

        var style = cut.Find("[data-slot='dock']").GetAttribute("style") ?? string.Empty;
        Assert.Contains("--cn-dock-max-scale: 1.5", style);
    }

    [Fact]
    public void Dock_BindsTheModuleWithTheOptionSnapshot()
    {
        var module = SetupModule();
        var cut = RenderDock(parameters => parameters
            .Add(dock => dock.Items, Items(new DockItem("home", "Home", Glyph("H"))))
            .Add(dock => dock.IconSize, 44)
            .Add(dock => dock.Magnification, 1.7)
            .Add(dock => dock.Distance, 120)
            .Add(dock => dock.Magnetic, true)
            .Add(dock => dock.Position, DockPosition.Left));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindDock"]));
        Assert.Contains(
            JSInterop.Invocations["import"],
            invocation => invocation.Arguments.Count > 0 && Equals(invocation.Arguments[0], ModulePath));

        var options = module.Invocations["bindDock"][0].Arguments[1]!;
        var type = options.GetType();
        Assert.Equal(44d, type.GetProperty("iconSize")!.GetValue(options));
        Assert.Equal(1.7d, type.GetProperty("maxScale")!.GetValue(options));
        Assert.Equal(120d, type.GetProperty("distance")!.GetValue(options));
        Assert.Equal(true, type.GetProperty("magnetic")!.GetValue(options));
        Assert.Equal("vertical", type.GetProperty("orientation")!.GetValue(options));
    }

    [Fact]
    public void Dock_RebindsWhenTheGeometryChanges()
    {
        var module = SetupModule();
        var cut = RenderDock(parameters => parameters.Add(dock => dock.Items, Items(
            new DockItem("home", "Home", Glyph("H")))));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindDock"]));

        cut.Render(parameters => parameters
            .Add(dock => dock.Items, Items(new DockItem("home", "Home", Glyph("H"))))
            .Add(dock => dock.Position, DockPosition.Top));

        cut.WaitForAssertion(() => Assert.Equal(2, module.Invocations["bindDock"].Count));
        var options = module.Invocations["bindDock"][1].Arguments[1]!;
        Assert.Equal("horizontal", options.GetType().GetProperty("orientation")!.GetValue(options));
    }

    [Fact]
    public async Task Dock_UnbindsOnDispose()
    {
        var module = SetupModule();
        var cut = RenderDock(parameters => parameters.Add(dock => dock.Items, Items(
            new DockItem("home", "Home", Glyph("H")))));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindDock"]));

        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindDock"]);
    }

    [Fact]
    public void Dock_InvokesTheItemCallback()
    {
        var clicks = 0;
        var cut = RenderDock(parameters => parameters.Add(dock => dock.Items, Items(
            new DockItem("run", "Run", Glyph("R"), OnClick: EventCallback.Factory.Create(this, () => clicks++)))));

        cut.Find("[data-slot='dock-trigger']").Click();

        Assert.Equal(1, clicks);
    }

    [Fact]
    public void Dock_ChildContentRendersDockIcons()
    {
        var cut = Render<Dock>(parameters => parameters
            .Add(dock => dock.AriaLabel, "Composed dock")
            .AddChildContent<DockIcon>());

        var item = cut.Find("[data-slot='dock-item']");
        Assert.NotNull(item);
        Assert.Single(cut.FindAll("[data-slot='dock-trigger']"));
    }

    [Fact]
    public void Dock_MergesClassStyleAndExtraAttributes()
    {
        var cut = RenderDock(parameters => parameters
            .Add(dock => dock.Class, "custom-dock")
            .Add(dock => dock.Style, "margin: 1rem")
            .AddUnmatched("data-testid", "dock-root"));

        var root = cut.Find("[data-slot='dock']");
        Assert.Contains("custom-dock", root.GetAttribute("class"));
        Assert.Contains("margin: 1rem", root.GetAttribute("style"));
        Assert.Equal("dock-root", root.GetAttribute("data-testid"));
    }

    [Fact]
    public void Dock_EmptyItemsRendersAnEmptyList()
    {
        var cut = RenderDock(parameters => parameters.Add(dock => dock.Items, Array.Empty<DockItem>()));

        Assert.Empty(cut.FindAll("[data-slot='dock-item']"));
        Assert.Empty(cut.Find("[data-slot='dock-items']").Children);
    }

    [Fact]
    public void Dock_DocsPageCompilesAndRenders()
    {
        var cut = Render<P2DockDocs>(parameters => parameters.Add(docs => docs.Slug, "dock"));

        Assert.Equal("Dock", cut.Find("h1").TextContent.Trim());
        Assert.True(cut.FindAll("[data-slot='dock']").Count >= 4);
        Assert.True(cut.FindAll("[data-slot='dock-trigger']").Count >= 8);
    }
}
