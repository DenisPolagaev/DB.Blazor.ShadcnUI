using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the ResponsiveDialog contract: the desktop Dialog is the prerender/default tree, the
/// module's breakpoint callback swaps in the Drawer, the open state survives the swap and the
/// module binding is released on dispose.
/// </summary>
public class ResponsiveDialogTests : BunitContext
{
    private const string ResponsiveDialogModulePath = "./_content/DB.Blazor.ShadcnUI/dp-responsive-dialog.js";

    public ResponsiveDialogTests()
    {
        // Components import their module in OnAfterRender; loose mode records the calls instead of
        // failing, and tests that assert the invocations add a module setup of their own.
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ResponsiveDialog_RendersTheDesktopDialogByDefault()
    {
        var cut = RenderResponsiveDialog();

        var content = cut.Find("[data-slot='dialog-content']");
        Assert.Equal("dialog", content.GetAttribute("role"));
        Assert.Equal("true", content.GetAttribute("aria-modal"));
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Contains("Body", content.TextContent);
        Assert.Empty(cut.FindAll("[data-slot='drawer-content']"));

        // The prerender snapshot is desktop: the wrapper carries the configured breakpoint.
        Assert.Equal("768", cut.Find("[data-slot='responsive-dialog']").GetAttribute("data-breakpoint"));
        Assert.True(cut.Instance.IsDesktop);
    }

    [Fact]
    public async Task ResponsiveDialog_SwitchesToTheDrawerBelowTheBreakpoint()
    {
        var cut = RenderResponsiveDialog();

        await cut.InvokeAsync(() => cut.Instance.OnBreakpointChanged(false));

        Assert.True(cut.Instance.IsMobile);
        Assert.Empty(cut.FindAll("[data-slot='dialog-content']"));

        var drawer = cut.Find("[data-slot='drawer-content']");
        Assert.Equal("dialog", drawer.GetAttribute("role"));
        Assert.Equal("true", drawer.GetAttribute("aria-modal"));
        Assert.Equal("open", drawer.GetAttribute("data-state"));
        Assert.Contains("Body", drawer.TextContent);
        Assert.Empty(cut.FindAll("[data-slot='dialog-content']"));
    }

    [Fact]
    public async Task ResponsiveDialog_SwitchesBackToTheDialogAboveTheBreakpoint()
    {
        var cut = RenderResponsiveDialog();

        await cut.InvokeAsync(() => cut.Instance.OnBreakpointChanged(false));
        Assert.Single(cut.FindAll("[data-slot='drawer-content']"));

        await cut.InvokeAsync(() => cut.Instance.OnBreakpointChanged(true));

        Assert.True(cut.Instance.IsDesktop);
        Assert.Single(cut.FindAll("[data-slot='dialog-content']"));
        Assert.Empty(cut.FindAll("[data-slot='drawer-content']"));
        Assert.Contains("Body", cut.Find("[data-slot='dialog-content']").TextContent);
    }

    [Fact]
    public async Task ResponsiveDialog_DoesNotRenderThePanelWhileClosed()
    {
        var cut = RenderResponsiveDialog(defaultOpen: false);

        Assert.Empty(cut.FindAll("[data-slot='dialog-content']"));
        Assert.Empty(cut.FindAll("[data-slot='drawer-content']"));

        // A breakpoint change must not open the panel: the state is shared by both trees.
        await cut.InvokeAsync(() => cut.Instance.OnBreakpointChanged(false));

        Assert.True(cut.Instance.IsMobile);
        Assert.Empty(cut.FindAll("[data-slot='drawer-content']"));
        Assert.Empty(cut.FindAll("[data-slot='dialog-content']"));
    }

    [Fact]
    public async Task ResponsiveDialog_ForwardsOpenChanged()
    {
        var changes = new List<bool>();
        var cut = RenderResponsiveDialog(controlled: true, open: true, openChanged: changes.Add);

        await cut.InvokeAsync(() => cut.Instance.CloseAsync());

        Assert.Equal(new[] { false }, changes);
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='dialog-content']")),
            TimeSpan.FromMilliseconds(900));

        await cut.InvokeAsync(() => cut.Instance.ShowAsync());

        Assert.Equal(new[] { false, true }, changes);
        Assert.Single(cut.FindAll("[data-slot='dialog-content']"));
    }

    [Fact]
    public async Task ResponsiveDialog_RendersTitleAndDescriptionInBothTrees()
    {
        var cut = RenderResponsiveDialog(title: "Edit profile", description: "Changes save instantly.");

        Assert.Equal("Edit profile", cut.Find("[data-slot='dialog-title']").TextContent.Trim());
        Assert.Equal("Changes save instantly.", cut.Find("[data-slot='dialog-description']").TextContent.Trim());

        var dialog = cut.Find("[data-slot='dialog-content']");
        Assert.Equal(dialog.GetAttribute("aria-labelledby"), cut.Find("[data-slot='dialog-title']").GetAttribute("id"));
        Assert.Equal(dialog.GetAttribute("aria-describedby"), cut.Find("[data-slot='dialog-description']").GetAttribute("id"));

        await cut.InvokeAsync(() => cut.Instance.OnBreakpointChanged(false));

        Assert.Equal("Edit profile", cut.Find("[data-slot='drawer-title']").TextContent.Trim());
        Assert.Equal("Changes save instantly.", cut.Find("[data-slot='drawer-description']").TextContent.Trim());

        var drawer = cut.Find("[data-slot='drawer-content']");
        Assert.Equal(drawer.GetAttribute("aria-labelledby"), cut.Find("[data-slot='drawer-title']").GetAttribute("id"));
        Assert.Equal(drawer.GetAttribute("aria-describedby"), cut.Find("[data-slot='drawer-description']").GetAttribute("id"));
    }

    [Fact]
    public async Task ResponsiveDialog_BindsTheModuleOnceWithTheConfiguredBreakpoint()
    {
        var module = JSInterop.SetupModule(ResponsiveDialogModulePath);
        module.SetupVoid("bindResponsiveDialog");

        var cut = RenderResponsiveDialog(breakpoint: 1024);

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindResponsiveDialog"]));

        var imports = JSInterop.Invocations["import"];
        Assert.Contains(imports, invocation => Equals(invocation.Arguments[0], ResponsiveDialogModulePath));

        var bind = Assert.Single(module.Invocations["bindResponsiveDialog"]);
        Assert.Equal(3, bind.Arguments.Count);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<ResponsiveDialog>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        Assert.Equal(1024, (int)options.GetType().GetProperty("breakpoint")!.GetValue(options)!);

        // Only the breakpoint callback changes the tree; the binding itself is not duplicated.
        await cut.InvokeAsync(() => cut.Instance.OnBreakpointChanged(false));
        Assert.True(cut.Instance.IsMobile);
        Assert.Single(module.Invocations["bindResponsiveDialog"]);
    }

    [Fact]
    public void ResponsiveDialog_RebindsWhenTheBreakpointChanges()
    {
        var module = JSInterop.SetupModule(ResponsiveDialogModulePath);
        module.SetupVoid("bindResponsiveDialog");
        module.SetupVoid("unbindResponsiveDialog");

        var cut = RenderResponsiveDialog(breakpoint: 768);
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindResponsiveDialog"]));

        cut.Render(parameters =>
        {
            parameters
                .Add(p => p.Breakpoint, 1024)
                .Add(p => p.DefaultOpen, true);
            parameters.AddChildContent("Body");
        });

        cut.WaitForAssertion(() => Assert.Equal(2, module.Invocations["bindResponsiveDialog"].Count));

        var rebound = module.Invocations["bindResponsiveDialog"][1];
        var options = rebound.Arguments[2]!;
        Assert.Equal(1024, (int)options.GetType().GetProperty("breakpoint")!.GetValue(options)!);
        Assert.Single(module.Invocations["unbindResponsiveDialog"]);
    }

    [Fact]
    public async Task ResponsiveDialog_ReleasesTheBindingOnDispose()
    {
        var module = JSInterop.SetupModule(ResponsiveDialogModulePath);
        module.SetupVoid("bindResponsiveDialog");
        module.SetupVoid("unbindResponsiveDialog");

        var cut = RenderResponsiveDialog();
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindResponsiveDialog"]));

        await cut.Instance.DisposeAsync();

        var unbind = Assert.Single(module.Invocations["unbindResponsiveDialog"]);
        Assert.Single(unbind.Arguments);
        Assert.IsType<ElementReference>(unbind.Arguments[0]);
    }

    [Fact]
    public async Task ResponsiveDialog_AppliesTheClassToTheActivePanel()
    {
        var cut = RenderResponsiveDialog(className: "custom-panel");

        Assert.Contains("custom-panel", cut.Find("[data-slot='dialog-content']").ClassName);

        await cut.InvokeAsync(() => cut.Instance.OnBreakpointChanged(false));

        Assert.Contains("custom-panel", cut.Find("[data-slot='drawer-content']").ClassName);
    }

    private IRenderedComponent<ResponsiveDialog> RenderResponsiveDialog(
        bool defaultOpen = true,
        string? title = null,
        string? description = null,
        int breakpoint = 768,
        bool open = false,
        bool controlled = false,
        Action<bool>? openChanged = null,
        string? className = null) =>
        Render<ResponsiveDialog>(parameters =>
        {
            parameters
                .Add(p => p.DefaultOpen, defaultOpen)
                .Add(p => p.Breakpoint, breakpoint)
                .Add(p => p.Title, title)
                .Add(p => p.Description, description)
                .Add(p => p.Class, className);

            if (controlled)
            {
                parameters.Add(p => p.Open, open);
            }

            if (openChanged is not null)
            {
                parameters.Add(p => p.OpenChanged, openChanged);
            }

            parameters.AddChildContent("Body");
        });
}
