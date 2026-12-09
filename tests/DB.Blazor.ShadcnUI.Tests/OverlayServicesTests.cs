using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Additive overlay services: AlertAsync/PromptAsync/OpenSideAsync/Refresh, the
/// programmatic TooltipService/ContextMenuService hosts, and the opt-in Portal/Container flags.
/// Pins that the defaults keep the existing in-place markup and that the new paths are opt-in.
/// </summary>
public class OverlayServicesTests : BunitContext
{
    private static readonly TimeSpan ResultTimeout = TimeSpan.FromSeconds(5);

    private readonly ShadcnDialogService _dialogs = new();
    private readonly TooltipService _tooltips = new();
    private readonly ContextMenuService _contextMenus = new();

    public OverlayServicesTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(_dialogs);
        Services.AddSingleton(_tooltips);
        Services.AddSingleton(_contextMenus);
    }

    [Fact]
    public async Task AlertAsync_ShowsOneButtonAndCompletesOnOk()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.AlertAsync("Saved", "The customer was saved.", okText: "Got it");

        cut.WaitForElement("[data-slot='dialog-confirm']");
        Assert.Equal("Got it", cut.Find("[data-slot='dialog-confirm']").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-slot='dialog-cancel']"));
        Assert.Equal("Saved", cut.Find("[data-slot='dialog-title']").TextContent.Trim());
        Assert.Equal("The customer was saved.", cut.Find("[data-slot='dialog-description']").TextContent.Trim());

        await cut.Find("[data-slot='dialog-confirm']").ClickAsync();

        await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken);
        cut.WaitForAssertion(() => Assert.Empty(_dialogs.Requests));
    }

    [Fact]
    public async Task AlertAsync_OverlayDismissalStillCompletes()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.AlertAsync("Saved");

        cut.WaitForElement("[data-slot='dialog-overlay']");
        await cut.Find("[data-slot='dialog-overlay']").ClickAsync();

        await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task PromptAsync_ReturnsTheEnteredValue()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.PromptAsync("Rename customer", "Name", "old name");

        cut.WaitForElement("[data-slot='prompt-dialog']");
        Assert.Equal("old name", cut.Find("input").GetAttribute("value"));
        Assert.NotNull(cut.Find("[data-slot='label']"));
        Assert.Equal(cut.Find("input").GetAttribute("id"), cut.Find("[data-slot='label']").GetAttribute("for"));

        cut.Find("input").Input(new ChangeEventArgs { Value = "new name" });
        await cut.Find("[data-slot='prompt-confirm']").ClickAsync();

        Assert.Equal(
            "new name",
            await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
        cut.WaitForAssertion(() => Assert.Empty(_dialogs.Requests));
    }

    [Fact]
    public async Task PromptAsync_ValidationKeepsThePromptOpenAndShowsTheError()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.PromptAsync(
            "Rename customer",
            "Name",
            validate: value => value.Length < 3 ? "Use at least 3 characters." : null);

        cut.WaitForElement("[data-slot='prompt-dialog']");
        cut.Find("input").Input(new ChangeEventArgs { Value = "ab" });
        await cut.Find("[data-slot='prompt-confirm']").ClickAsync();

        cut.WaitForElement("[data-slot='prompt-dialog-error']");
        Assert.Equal("Use at least 3 characters.", cut.Find("[data-slot='prompt-dialog-error']").TextContent.Trim());
        Assert.Single(_dialogs.Requests);

        cut.Find("input").Input(new ChangeEventArgs { Value = "abc" });
        await cut.Find("[data-slot='prompt-confirm']").ClickAsync();

        Assert.Equal(
            "abc",
            await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task PromptAsync_EmptyValueIsAResultAndCancelIsNull()
    {
        var cut = Render<DialogHost>();
        var empty = _dialogs.PromptAsync("Rename customer");

        cut.WaitForElement("[data-slot='prompt-dialog']");
        await cut.Find("[data-slot='prompt-confirm']").ClickAsync();
        Assert.Equal(
            string.Empty,
            await empty.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
        cut.WaitForAssertion(() => Assert.Empty(_dialogs.Requests));

        var cancelled = _dialogs.PromptAsync("Rename customer");
        cut.WaitForElement("[data-slot='prompt-cancel']");
        await cut.Find("[data-slot='prompt-cancel']").ClickAsync();
        Assert.Null(await cancelled.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task OpenSideAsync_ForcesTheRequestedSideOverTheOptions()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.OpenSideAsync<TestDialog, string>(
            DialogSide.End,
            options: new DialogOptions { Side = DialogSide.Center, Title = "Side dialog" });

        cut.WaitForElement("[data-slot='dialog-content']");
        Assert.Equal(DialogSide.End, cut.FindComponent<ResponsiveDialog>().Instance.Side);
        Assert.Equal("end", cut.Find("[data-slot='dialog-content']").GetAttribute("data-side"));
        Assert.Equal("Side dialog", cut.Find("[data-slot='dialog-title']").TextContent.Trim());

        await cut.InvokeAsync(() =>
        {
            cut.FindComponent<TestDialog>().Instance.Dialog.Cancel();
            return Task.CompletedTask;
        });

        Assert.Null(await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Refresh_RaisesChanged_AndRefreshAsyncCompletes()
    {
        var changes = 0;
        _dialogs.Changed += () => changes++;

        _dialogs.Refresh();
        Assert.Equal(1, changes);

        var refresh = _dialogs.RefreshAsync();
        Assert.True(refresh.IsCompletedSuccessfully);
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task Refresh_ReRendersTheHost()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.ShowAsync<TestDialog, string>(
            new Dictionary<string, object?> { ["Name"] = "before" });

        cut.WaitForElement("[data-slot='test-dialog']");
        Assert.Equal("Name: before", cut.Find("[data-slot='test-dialog']").TextContent.Trim());

        // Mutate the request the host renders from, then ask the host to re-render.
        _dialogs.Requests[0].Parameters["Name"] = "after";
        await cut.InvokeAsync(() =>
        {
            _dialogs.Refresh();
            return Task.CompletedTask;
        });

        cut.WaitForAssertion(
            () => Assert.Equal("Name: after", cut.Find("[data-slot='test-dialog']").TextContent.Trim()));

        var dialog = cut.FindComponent<TestDialog>().Instance;
        await cut.InvokeAsync(() =>
        {
            dialog.Dialog.Cancel();
            return Task.CompletedTask;
        });
        await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TooltipService_ShowsHidesAndHidesAll()
    {
        var cut = Render<TooltipHost>();
        Assert.Empty(cut.FindAll("[data-slot='tooltip-content']"));

        await _tooltips.ShowAsync("anchor-id", "Programmatic tip", new TooltipOptions
        {
            Side = "bottom",
            SideOffset = 6,
            Arrow = false,
            AriaLabel = "Help",
        });

        cut.WaitForElement("[data-slot='tooltip-content']");
        var content = cut.Find("[data-slot='tooltip-content']");
        Assert.Equal("Programmatic tip", content.TextContent.Trim());
        Assert.Equal("Help", content.GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("[data-slot='tooltip-arrow']"));
        Assert.Equal("anchor-id", cut.FindComponent<Tooltip>().Instance.AnchorId);

        await _tooltips.HideAsync("other-id");
        Assert.NotNull(_tooltips.Current);

        await _tooltips.HideAsync("anchor-id");
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-slot='tooltip-content']")));

        await _tooltips.ShowAsync("anchor-id", "Again");
        cut.WaitForElement("[data-slot='tooltip-content']");
        await _tooltips.HideAllAsync();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-slot='tooltip-content']")));
    }

    [Fact]
    public void TooltipOptions_DefaultsAreTheDeclarativeDefaults()
    {
        var options = new TooltipOptions();

        Assert.Equal("top", options.Side);
        Assert.Equal(0, options.SideOffset);
        Assert.True(options.Arrow);
        Assert.Null(options.AriaLabel);
    }

    [Fact]
    public async Task ContextMenuService_RendersAtCoordinatesAndRunsTheAction()
    {
        var cut = Render<ContextMenuHost>();
        var clicked = 0;

        await _contextMenus.ShowAsync(
            120,
            80,
            new ContextMenuEntry("Copy") { Shortcut = "Ctrl+C" },
            ContextMenuEntry.Separator(),
            new ContextMenuEntry("Delete")
            {
                OnClick = () =>
                {
                    clicked++;
                    return Task.CompletedTask;
                },
                Destructive = true,
            });

        cut.WaitForElement("[data-slot='context-menu-content']");
        cut.WaitForAssertion(() =>
        {
            var style = cut.Find("[data-slot='context-menu-content']").GetAttribute("style");
            Assert.Contains("left: 120px", style);
            Assert.Contains("top: 80px", style);
        });
        Assert.Contains("Copy", cut.FindAll("[data-slot='context-menu-item']")[0].TextContent);
        Assert.Contains("Ctrl+C", cut.FindAll("[data-slot='context-menu-item']")[0].TextContent);
        Assert.Single(cut.FindAll("[data-slot='context-menu-separator']"));
        Assert.Equal("destructive", cut.FindAll("[data-slot='context-menu-item']")[1].GetAttribute("data-variant"));

        await cut.FindAll("[data-slot='context-menu-item']")[1].ClickAsync();

        Assert.Equal(1, clicked);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-slot='context-menu-content']")));
    }

    [Fact]
    public async Task ContextMenuService_HidesAndRejectsAnEmptyMenu()
    {
        var cut = Render<ContextMenuHost>();
        await _contextMenus.ShowAsync(10, 20, new ContextMenuEntry("One"));
        cut.WaitForElement("[data-slot='context-menu-content']");

        await _contextMenus.HideAllAsync();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-slot='context-menu-content']")));

        await Assert.ThrowsAsync<ArgumentException>(
            () => _contextMenus.ShowAsync(0, 0, Array.Empty<ContextMenuEntry>()));
    }

    [Fact]
    public void AddShadcnOverlayServices_RegisterTheScopedServices()
    {
        var services = new ServiceCollection();
        services.AddShadcnTooltips().AddShadcnContextMenus();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.Same(
            scope.ServiceProvider.GetRequiredService<TooltipService>(),
            scope.ServiceProvider.GetRequiredService<TooltipService>());
        Assert.Same(
            scope.ServiceProvider.GetRequiredService<ContextMenuService>(),
            scope.ServiceProvider.GetRequiredService<ContextMenuService>());
    }

    [Fact]
    public void Portal_DefaultsAreOff()
    {
        Assert.False(new Dialog().Portal);
        Assert.Null(new Dialog().Container);
        Assert.False(new Tooltip().Portal);
        Assert.Null(new Tooltip().Container);
        Assert.False(new ContextMenu().Portal);
        Assert.Null(new ContextMenu().Container);
        Assert.False(new DialogOptions().Portal);
        Assert.Null(new DialogOptions().Container);
    }

    [Fact]
    public void Dialog_WithoutPortal_KeepsTheInPlaceMarkup()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("openModal");
        module.SetupVoid("closeModal");

        var cut = RenderDialog(portal: false, container: null);

        Assert.Single(cut.FindAll("[data-slot='dialog-content']"));
        Assert.Single(cut.FindAll("[data-slot='dialog-portal']"));
        Assert.Empty(module.Invocations["portalToBody"]);
        Assert.Empty(module.Invocations["restorePortal"]);
    }

    [Fact]
    public void Dialog_WithPortal_PassesTheContainerToTheJsModule()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("portalToBody");
        module.SetupVoid("restorePortal");
        module.SetupVoid("openModal");
        module.SetupVoid("closeModal");

        var cut = RenderDialog(portal: true, container: "#overlay-root");

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["portalToBody"]));
        var call = Assert.Single(module.Invocations["portalToBody"]);
        Assert.IsType<ElementReference>(call.Arguments[0]);
        Assert.Equal("#overlay-root", call.Arguments[1]);
    }

    [Fact]
    public void Dialog_WithPortal_KeepsTheModalAndStackingContract()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("portalToBody");
        module.SetupVoid("openModal");
        module.SetupVoid("closeModal");

        var cut = RenderDialog(portal: true, container: null);

        var panel = cut.Find("[data-slot='dialog-content']");
        Assert.Equal("dialog", panel.GetAttribute("role"));
        Assert.Equal("true", panel.GetAttribute("aria-modal"));
        Assert.Contains("z-index: 50", panel.GetAttribute("style"));
        Assert.Equal("z-index: 50", cut.Find("[data-slot='dialog-overlay']").GetAttribute("style"));
    }

    [Fact]
    public void Tooltip_WithoutPortal_DoesNotCallThePortalModule()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("portalToBody");
        module.SetupVoid("restorePortal");

        var cut = Render<Tooltip>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<TooltipContent>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Tip")));
                builder.CloseComponent();
            }));

        Assert.Single(cut.FindAll("[data-slot='tooltip-content']"));
        Assert.Empty(module.Invocations["portalToBody"]);
        Assert.Empty(module.Invocations["restorePortal"]);
    }

    [Fact]
    public void TooltipAndContextMenu_WithPortal_PassTheirContainer()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("portalToBody");
        module.SetupVoid("openDismissable");
        module.SetupVoid("closeDismissable");

        var tooltip = Render<Tooltip>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .Add(p => p.Portal, true)
            .Add(p => p.Container, "#tip-root")
            .AddChildContent(builder =>
            {
                builder.OpenComponent<TooltipContent>(0);
                builder.CloseComponent();
            }));

        tooltip.WaitForAssertion(() => Assert.Contains(
            module.Invocations["portalToBody"],
            call => Equals(call.Arguments[1], "#tip-root")));

        var menu = Render<ContextMenu>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .Add(p => p.Portal, true)
            .Add(p => p.Container, "#menu-root")
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ContextMenuContent>(0);
                builder.CloseComponent();
            }));

        menu.WaitForAssertion(() => Assert.Contains(
            module.Invocations["portalToBody"],
            call => Equals(call.Arguments[1], "#menu-root")));
    }

    [Fact]
    public async Task NestedDialogs_CloseInLifoOrderWithoutClosingTheOuterOne()
    {
        var cut = Render<Dialog>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DialogContent>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(content =>
                {
                    content.OpenComponent<Dialog>(0);
                    content.AddAttribute(1, "DefaultOpen", true);
                    content.AddAttribute(2, "ChildContent", (RenderFragment)(inner =>
                    {
                        inner.OpenComponent<DialogContent>(0);
                        inner.CloseComponent();
                    }));
                    content.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='dialog-content']").Count));

        var roots = cut.FindComponents<Dialog>();
        var inner = roots.First(root => root.Instance != cut.Instance);
        await cut.InvokeAsync(() => inner.Instance.CloseAsync());
        Assert.False(inner.Instance.IsOpen);
        Assert.True(cut.Instance.IsOpen);

        cut.WaitForAssertion(
            () => Assert.False(inner.Instance.IsVisible),
            TimeSpan.FromSeconds(2));

        cut.WaitForAssertion(
            () => Assert.Single(cut.FindAll("[data-slot='dialog-content']")),
            TimeSpan.FromSeconds(2));

        await cut.InvokeAsync(() => cut.Instance.CloseAsync());
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='dialog-content']")),
            TimeSpan.FromSeconds(2));
    }

    private IRenderedComponent<Dialog> RenderDialog(bool portal, string? container) =>
        Render<Dialog>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .Add(p => p.Portal, portal)
            .Add(p => p.Container, container)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DialogContent>(0);
                builder.AddAttribute(1, "ChildContent",
                    (RenderFragment)(content => content.AddContent(0, "Body")));
                builder.CloseComponent();
            }));

    /// <summary>A minimal dialog component with a mutable body used by the Refresh test.</summary>
    public sealed class TestDialog : ComponentBase
    {
        [Parameter] public DialogInstance<string> Dialog { get; set; } = default!;

        [Parameter] public string? Name { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "data-slot", "test-dialog");
            builder.AddContent(2, $"Name: {Name}");
            builder.CloseElement();
        }
    }
}
