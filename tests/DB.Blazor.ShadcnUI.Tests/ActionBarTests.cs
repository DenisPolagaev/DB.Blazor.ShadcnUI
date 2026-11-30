using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>ActionBar</c> contract: the closed/open markup, the explicit selection mode, the
/// selection reported by <c>dp-text-selection.js</c>, the toolbar ARIA and the Escape/dismiss paths.
/// </summary>
public class ActionBarTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-text-selection.js";

    private readonly BunitJSModuleInterop _module;

    public ActionBarTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _module = JSInterop.SetupModule(ModulePath);
        _module.SetupVoid("bindActionBar");
        _module.SetupVoid("unbindActionBar");
        _module.SetupVoid("positionActionBar");
        _module.SetupVoid("hideActionBar");
    }

    [Fact]
    public void ActionBar_IsHiddenUntilOpen()
    {
        var cut = RenderBar();

        var bar = cut.Find("[data-slot='action-bar']");
        Assert.NotNull(bar.GetAttribute("hidden"));
        Assert.Equal("closed", bar.GetAttribute("data-state"));
        Assert.Equal("true", bar.GetAttribute("aria-hidden"));

        cut.Render(BarParameters(open: true));

        bar = cut.Find("[data-slot='action-bar']");
        Assert.Null(bar.GetAttribute("hidden"));
        Assert.Equal("open", bar.GetAttribute("data-state"));
        Assert.Null(bar.GetAttribute("aria-hidden"));
    }

    [Theory]
    [InlineData(ActionBarPosition.Top, "top")]
    [InlineData(ActionBarPosition.Bottom, "bottom")]
    public void ActionBar_RendersTheRequestedPosition(ActionBarPosition position, string value)
    {
        var cut = RenderBar(configure: parameters => parameters.Add(p => p.Position, position));

        var bar = cut.Find("[data-slot='action-bar']");
        Assert.Equal(value, bar.GetAttribute("data-position"));
        Assert.Contains($"{value}: 8px", bar.GetAttribute("style"));
    }

    [Fact]
    public void ActionBar_IsAToolbarWithALocalizedAccessibleName()
    {
        var cut = RenderBar();

        var bar = cut.Find("[data-slot='action-bar']");
        Assert.Equal("toolbar", bar.GetAttribute("role"));
        Assert.Equal("horizontal", bar.GetAttribute("aria-orientation"));
        Assert.Equal("Actions", bar.GetAttribute("aria-label"));
        Assert.Equal("-1", bar.GetAttribute("tabindex"));

        cut.Render(BarParameters(configure: parameters => parameters.Add(p => p.AriaLabel, "Selection actions")));
        Assert.Equal("Selection actions", cut.Find("[data-slot='action-bar']").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task ActionBar_ContentTemplateReceivesTheObservedSelection()
    {
        var cut = RenderBar(
            open: true,
            template: selection => builder => builder.AddContent(0, $"{selection.Text}@{selection.Rect.X}"));

        await cut.InvokeAsync(() => cut.Instance.OnSelectionChanged("hello world", 2, 13, 10, 20, 100, 18));

        Assert.Equal("hello world@10", cut.Find("[data-slot='action-bar-selection']").TextContent.Trim());

        var bar = cut.Find("[data-slot='action-bar']");
        Assert.Equal("hello world", bar.GetAttribute("data-selection-text"));
        Assert.Equal("2", bar.GetAttribute("data-selection-start"));
        Assert.Equal("13", bar.GetAttribute("data-selection-end"));
        Assert.Equal("10,20,100,18", bar.GetAttribute("data-rect"));
        Assert.Null(bar.GetAttribute("hidden"));
    }

    [Fact]
    public async Task ActionBar_SelectionOpensAndNotifiesOnlyOnTheTransition()
    {
        var changes = new List<bool>();
        var cut = RenderBar(configure: parameters => parameters
            .Add(p => p.OpenChanged, (bool value) => changes.Add(value)));

        await cut.InvokeAsync(() => cut.Instance.OnSelectionChanged("note", 0, 4, 1, 2, 30, 12));
        await cut.InvokeAsync(() => cut.Instance.OnSelectionChanged("note!", 0, 5, 1, 2, 34, 12));

        Assert.Equal(new[] { true }, changes);
        Assert.Equal("open", cut.Find("[data-slot='action-bar']").GetAttribute("data-state"));

        await cut.InvokeAsync(() => cut.Instance.OnSelectionCleared());

        Assert.Equal(new[] { true, false }, changes);
        Assert.Equal("closed", cut.Find("[data-slot='action-bar']").GetAttribute("data-state"));
    }

    [Fact]
    public void ActionBar_ExplicitSelectionModeShowsTheCountWithoutBinding()
    {
        var cut = RenderBar(open: true, configure: parameters => parameters
            .Add(p => p.ObserveTextSelection, false)
            .Add(p => p.SelectionCount, 3));

        var bar = cut.Find("[data-slot='action-bar']");
        Assert.Equal("open", bar.GetAttribute("data-state"));
        Assert.Equal("3 selected", cut.Find("[data-slot='action-bar-selection']").TextContent.Trim());
        Assert.Null(bar.GetAttribute("data-rect"));
        Assert.Empty(_module.Invocations["bindActionBar"]);
    }

    [Fact]
    public void ActionBar_ObserveSelectionBindsAndUnbindsWithTheOption()
    {
        var cut = RenderBar();
        cut.WaitForAssertion(() => Assert.Single(_module.Invocations["bindActionBar"]));

        cut.Render(BarParameters(configure: parameters => parameters.Add(p => p.ObserveTextSelection, false)));
        cut.WaitForAssertion(() => Assert.Single(_module.Invocations["unbindActionBar"]));

        cut.Render(BarParameters(configure: parameters => parameters.Add(p => p.ObserveTextSelection, true)));
        cut.WaitForAssertion(() => Assert.Equal(2, _module.Invocations["bindActionBar"].Count));
        Assert.Single(_module.Invocations["unbindActionBar"]);
    }

    [Fact]
    public void ActionBar_BindsTheSelectionOptions()
    {
        var cut = RenderBar(configure: parameters => parameters
            .Add(p => p.ContainerSelector, "#prose")
            .Add(p => p.Offset, 12)
            .Add(p => p.HideOnScroll, false)
            .Add(p => p.Modal, true)
            .Add(p => p.Position, ActionBarPosition.Bottom));

        cut.WaitForAssertion(() => Assert.Single(_module.Invocations["bindActionBar"]));

        var imports = JSInterop.Invocations["import"];
        Assert.Equal(ModulePath, imports[0].Arguments[0]);

        var bind = Assert.Single(_module.Invocations["bindActionBar"]);
        Assert.Equal(3, bind.Arguments.Count);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<ActionBar>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        var type = options.GetType();
        Assert.Equal("#prose", (string?)type.GetProperty("containerSelector")!.GetValue(options));
        Assert.Equal(12, (int)type.GetProperty("offset")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("hideOnScroll")!.GetValue(options)!);
        Assert.True((bool)type.GetProperty("modal")!.GetValue(options)!);
        Assert.Equal("bottom", (string?)type.GetProperty("position")!.GetValue(options));
        Assert.True((bool)type.GetProperty("observeTextSelection")!.GetValue(options)!);
    }

    [Fact]
    public void ActionBar_DisabledHidesTheBarAndDoesNotBind()
    {
        var cut = RenderBar(open: true, configure: parameters => parameters.Add(p => p.Disabled, true));

        var bar = cut.Find("[data-slot='action-bar']");
        Assert.NotNull(bar.GetAttribute("hidden"));
        Assert.Equal("closed", bar.GetAttribute("data-state"));
        Assert.Empty(_module.Invocations["bindActionBar"]);
    }

    [Fact]
    public async Task ActionBar_ModalSelectionSurvivesAnEmptySelection()
    {
        var changes = new List<bool>();
        var cut = RenderBar(configure: parameters => parameters
            .Add(p => p.Modal, true)
            .Add(p => p.OpenChanged, (bool value) => changes.Add(value)));

        await cut.InvokeAsync(() => cut.Instance.OnSelectionChanged("pinned", 0, 6, 4, 5, 60, 14));
        await cut.InvokeAsync(() => cut.Instance.OnSelectionCleared());

        Assert.Equal(new[] { true }, changes);
        Assert.Equal("open", cut.Find("[data-slot='action-bar']").GetAttribute("data-state"));
        Assert.Equal("true", cut.Find("[data-slot='action-bar']").GetAttribute("data-modal"));
    }

    [Fact]
    public async Task ActionBar_EscapeClosesTheToolbar()
    {
        var changes = new List<bool>();
        var cut = RenderBar(open: true, configure: parameters => parameters
            .Add(p => p.OpenChanged, (bool value) => changes.Add(value)));

        cut.Find("[data-slot='action-bar']").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        cut.WaitForAssertion(() =>
            Assert.Equal("closed", cut.Find("[data-slot='action-bar']").GetAttribute("data-state")));
        Assert.Equal(new[] { false }, changes);
    }

    [Fact]
    public async Task ActionBar_TheJsEscapeCallbackClosesIt()
    {
        var changes = new List<bool>();
        var cut = RenderBar(open: true, configure: parameters => parameters
            .Add(p => p.OpenChanged, (bool value) => changes.Add(value)));

        await cut.InvokeAsync(() => cut.Instance.OnEscape());

        Assert.Equal(new[] { false }, changes);
        Assert.NotNull(cut.Find("[data-slot='action-bar']").GetAttribute("hidden"));
    }

    [Fact]
    public async Task ActionBar_CloseRestoresFocusThroughTheModule()
    {
        var cut = RenderBar(open: true);
        cut.WaitForAssertion(() => Assert.Single(_module.Invocations["bindActionBar"]));

        await cut.Instance.CloseAsync();

        var hide = Assert.Single(_module.Invocations["hideActionBar"]);
        Assert.Equal(2, hide.Arguments.Count);
        Assert.IsType<ElementReference>(hide.Arguments[0]);
        Assert.True((bool)hide.Arguments[1]!);
    }

    [Fact]
    public async Task ActionBar_DisposeUnbindsTheSelectionModule()
    {
        var cut = RenderBar();
        cut.WaitForAssertion(() => Assert.Single(_module.Invocations["bindActionBar"]));

        await cut.Instance.DisposeAsync();

        var unbind = Assert.Single(_module.Invocations["unbindActionBar"]);
        Assert.IsType<ElementReference>(unbind.Arguments[0]);
    }

    [Fact]
    public void ActionBar_ExplicitSelectionRendersConsumerActions()
    {
        var cut = RenderBar(open: true, configure: parameters => parameters
            .Add(p => p.ObserveTextSelection, false)
            .Add(p => p.SelectionCount, 2), child: "Actions");

        Assert.Equal("2 selected", cut.Find("[data-slot='action-bar-selection']").TextContent.Trim());
        Assert.Contains("Actions", cut.Find("[data-slot='action-bar']").TextContent);

        // The explicit mode has no rect, so the bar keeps the CSS-pinned position.
        Assert.Null(cut.Find("[data-slot='action-bar']").GetAttribute("data-rect"));
    }

    private IRenderedComponent<ActionBar> RenderBar(
        bool open = false,
        Action<ComponentParameterCollectionBuilder<ActionBar>>? configure = null,
        RenderFragment<ActionBarSelection>? template = null,
        string? child = null) =>
        Render<ActionBar>(parameters =>
        {
            BarParameters(open)(parameters);
            if (template is not null)
            {
                parameters.Add(p => p.ContentTemplate, template);
            }

            if (child is not null)
            {
                parameters.AddChildContent(child);
            }

            configure?.Invoke(parameters);
        });

    private static Action<ComponentParameterCollectionBuilder<ActionBar>> BarParameters(
        bool open = false,
        Action<ComponentParameterCollectionBuilder<ActionBar>>? configure = null) =>
        parameters =>
        {
            parameters.Add(p => p.Open, open);
            configure?.Invoke(parameters);
        };
}
