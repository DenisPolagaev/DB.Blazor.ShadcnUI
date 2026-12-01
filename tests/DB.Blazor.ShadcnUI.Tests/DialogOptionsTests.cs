using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the P2 dialog options: size/style, wrapper class, side docking, drag/resize JS binding,
/// auto-focus, overlay/Escape/close-button flags, z-index/modal and the service's options flow.
/// </summary>
public class DialogOptionsTests : BunitContext
{
    private const string DialogModulePath = "./_content/DB.Blazor.ShadcnUI/dp-dialog.js";
    private const string ShadcnModulePath = "./_content/DB.Blazor.ShadcnUI/dp-shadcn.js";

    private static readonly TimeSpan ResultTimeout = TimeSpan.FromSeconds(5);

    private readonly ShadcnDialogService _dialogs = new();

    public DialogOptionsTests()
    {
        // The components import their modules after the first render; loose mode records the calls
        // and returns a mock reference, which is enough unless a test asserts the invocation.
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(_dialogs);
    }

    [Fact]
    public void DialogContent_AppliesWidthAndHeightAsInlineStyle()
    {
        var cut = RenderDialogContent(width: "480px", height: "70vh");

        var style = cut.Find("[data-slot='dialog-content']").GetAttribute("style");
        Assert.Contains("width: 480px", style);
        Assert.Contains("height: 70vh", style);
        // The inline size must be able to beat the preset max-width, or a 640px panel stays 28rem.
        Assert.Contains("max-width: calc(100vw - 2rem)", style);
    }

    [Fact]
    public void DialogContent_AppliesMinSizesAndConsumerStyle()
    {
        var cut = RenderDialogContent(
            minWidth: "320px",
            minHeight: "240px",
            style: "background: red");

        var style = cut.Find("[data-slot='dialog-content']").GetAttribute("style");
        Assert.Contains("min-width: 320px", style);
        Assert.Contains("min-height: 240px", style);
        Assert.Contains("background: red", style);
    }

    [Theory]
    [InlineData(DialogSide.Center, "center")]
    [InlineData(DialogSide.Start, "start")]
    [InlineData(DialogSide.End, "end")]
    [InlineData(DialogSide.Top, "top")]
    [InlineData(DialogSide.Bottom, "bottom")]
    public void DialogContent_RendersTheSideAsADataAttribute(DialogSide side, string expected)
    {
        var cut = RenderDialogContent(side: side);

        Assert.Equal(expected, cut.Find("[data-slot='dialog-content']").GetAttribute("data-side"));
    }

    [Fact]
    public void DialogContent_DocksTheEndPanelToTheRightEdge()
    {
        var cut = RenderDialogContent(side: DialogSide.End);

        var classes = cut.Find("[data-slot='dialog-content']").ClassName;
        Assert.Contains("right-0", classes);
        Assert.Contains("inset-y-0", classes);
        Assert.Contains("cn-dialog-content", classes);
        Assert.DoesNotContain("top-1/2", classes);
    }

    [Fact]
    public void DialogContent_DocksTheBottomPanelToTheBottomEdge()
    {
        var cut = RenderDialogContent(side: DialogSide.Bottom);

        var classes = cut.Find("[data-slot='dialog-content']").ClassName;
        Assert.Contains("bottom-0", classes);
        Assert.Contains("inset-x-0", classes);
        Assert.Contains("max-h-[80vh]", classes);
    }

    [Fact]
    public void ResponsiveDialog_AppliesSizeAndSideToTheActivePanel()
    {
        var cut = RenderResponsiveDialog(width: "640px", height: "420px", side: DialogSide.End);

        var panel = cut.Find("[data-slot='dialog-content']");
        Assert.Contains("width: 640px", panel.GetAttribute("style"));
        Assert.Contains("height: 420px", panel.GetAttribute("style"));
        Assert.Equal("end", panel.GetAttribute("data-side"));
        Assert.Equal("end", cut.Find("[data-slot='responsive-dialog']").GetAttribute("data-side"));
    }

    [Fact]
    public void ResponsiveDialog_AppliesTheWrapperClassToTheHostAndPortal()
    {
        var cut = RenderResponsiveDialog(wrapperClass: "dialog-wrapper-class");

        Assert.Contains("dialog-wrapper-class", cut.Find("[data-slot='responsive-dialog']").ClassName);
        Assert.Contains("dialog-wrapper-class", cut.Find("[data-slot='dialog-portal']").ClassName);
        // The wrapper class is not a panel class.
        Assert.DoesNotContain("dialog-wrapper-class", cut.Find("[data-slot='dialog-content']").ClassName);
    }

    [Fact]
    public async Task ResponsiveDialog_MapsTheSideToTheDrawerDirection()
    {
        var cut = RenderResponsiveDialog(side: DialogSide.Start);

        await cut.InvokeAsync(() => cut.Instance.OnBreakpointChanged(false));

        var drawer = cut.Find("[data-slot='drawer-content']");
        Assert.Equal("left", drawer.GetAttribute("data-vaul-drawer-direction"));
    }

    [Fact]
    public async Task DialogContent_OverlayClickClosesWhenAllowed()
    {
        var cut = RenderDialogContent();

        await cut.Find("[data-slot='dialog-overlay']").ClickAsync();

        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='dialog-content']")),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task DialogContent_OverlayClickIsIgnoredWhenDisabled()
    {
        var cut = RenderDialogContent(closeOnOverlayClick: false);

        await cut.Find("[data-slot='dialog-overlay']").ClickAsync();
        await Task.Delay(200, Xunit.TestContext.Current.CancellationToken);

        Assert.NotEmpty(cut.FindAll("[data-slot='dialog-content']"));
        Assert.True(cut.Instance.IsOpen);
    }

    [Fact]
    public async Task DialogContent_EscapeClosesWhenAllowed()
    {
        var cut = RenderDialogContent();

        await cut.InvokeAsync(() => cut.FindComponent<DialogContent>().Instance.DismissAsync());

        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='dialog-content']")),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task DialogContent_EscapeIsIgnoredWhenDisabled()
    {
        var cut = RenderDialogContent(closeOnEscape: false);

        await cut.InvokeAsync(() => cut.FindComponent<DialogContent>().Instance.DismissAsync());
        await Task.Delay(200, Xunit.TestContext.Current.CancellationToken);

        Assert.NotEmpty(cut.FindAll("[data-slot='dialog-content']"));
        Assert.True(cut.Instance.IsOpen);
    }

    [Fact]
    public void DialogContent_HidesTheCloseButtonWhenDisabled()
    {
        var cut = RenderDialogContent(showCloseButton: false);

        Assert.Empty(cut.FindAll("[data-slot='dialog-close']"));
        Assert.Contains("Body", cut.Find("[data-slot='dialog-content']").TextContent);
    }

    [Fact]
    public void DialogContent_AppliesZIndexToOverlayAndPanel()
    {
        var cut = RenderDialogContent(zIndex: 80);

        Assert.Equal("z-index: 80", cut.Find("[data-slot='dialog-overlay']").GetAttribute("style"));
        Assert.Contains("z-index: 80", cut.Find("[data-slot='dialog-content']").GetAttribute("style"));
    }

    [Fact]
    public void DialogContent_NonModalPanelMarksAriaModalFalseAndSkipsTheModalModule()
    {
        var cut = RenderDialogContent(modal: false);

        Assert.Equal("false", cut.Find("[data-slot='dialog-content']").GetAttribute("aria-modal"));

        Assert.DoesNotContain(
            JSInterop.Invocations["import"],
            invocation => Equals(invocation.Arguments[0], ShadcnModulePath));
    }

    [Fact]
    public void DialogContent_ModalPanelMarksAriaModalTrue()
    {
        var cut = RenderDialogContent();

        Assert.Equal("true", cut.Find("[data-slot='dialog-content']").GetAttribute("aria-modal"));
    }

    [Fact]
    public void DialogContent_BindsDragAndResizeWithThePanelOptions()
    {
        var module = JSInterop.SetupModule(DialogModulePath);
        module.SetupVoid("bindDialog");

        var cut = RenderDialogContent(draggable: true, resizable: true, autoFocus: true);

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindDialog"]));

        var bind = Assert.Single(module.Invocations["bindDialog"]);
        Assert.IsType<ElementReference>(bind.Arguments[0]);
        Assert.IsType<DotNetObjectReference<DialogContent>>(bind.Arguments[1]);

        var options = bind.Arguments[2]!;
        Assert.True((bool)Option(options, "draggable")!);
        Assert.True((bool)Option(options, "resizable")!);
        Assert.True((bool)Option(options, "autoFocus")!);
        Assert.True((bool)Option(options, "closeOnEscape")!);
        Assert.True((bool)Option(options, "modal")!);
        Assert.False((bool)Option(options, "reportBounds")!);
    }

    [Fact]
    public void DialogContent_BindsAutoFocusWithoutDragHandles()
    {
        var module = JSInterop.SetupModule(DialogModulePath);
        module.SetupVoid("bindDialog");

        var cut = RenderDialogContent(autoFocus: true);

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindDialog"]));

        var options = Assert.Single(module.Invocations["bindDialog"]).Arguments[2]!;
        Assert.True((bool)Option(options, "autoFocus")!);
        Assert.False((bool)Option(options, "draggable")!);
        Assert.False((bool)Option(options, "resizable")!);
    }

    [Fact]
    public void DialogContent_DoesNotImportTheDialogModuleWhenNothingNeedsIt()
    {
        var cut = RenderDialogContent();

        Assert.DoesNotContain(
            JSInterop.Invocations["import"],
            invocation => Equals(invocation.Arguments[0], DialogModulePath));
        Assert.Empty(cut.FindAll("[data-slot='dialog-drag-handle']"));
        Assert.Empty(cut.FindAll("[data-slot='dialog-resize-handle']"));
    }

    [Fact]
    public void DialogContent_RendersTheDragHandleAndResizeHandles()
    {
        var cut = RenderDialogContent(draggable: true, resizable: true);

        Assert.Single(cut.FindAll("[data-slot='dialog-drag-handle']"));
        var axes = cut.FindAll("[data-slot='dialog-resize-handle']")
            .Select(handle => handle.GetAttribute("data-axis"))
            .ToArray();
        Assert.Equal(new[] { "e", "s", "se" }, axes);
    }

    [Fact]
    public async Task DialogContent_UnbindsTheDialogModuleWhenThePanelCloses()
    {
        var module = JSInterop.SetupModule(DialogModulePath);
        module.SetupVoid("bindDialog");
        module.SetupVoid("unbindDialog");

        var cut = RenderDialogContent(draggable: true);
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindDialog"]));

        await cut.InvokeAsync(() => cut.Instance.CloseAsync());

        cut.WaitForAssertion(
            () => Assert.Single(module.Invocations["unbindDialog"]),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task DialogContent_UnbindsTheDialogModuleOnDispose()
    {
        var module = JSInterop.SetupModule(DialogModulePath);
        module.SetupVoid("bindDialog");
        module.SetupVoid("unbindDialog");

        var cut = RenderDialogContent(draggable: true);
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindDialog"]));

        await cut.FindComponent<DialogContent>().Instance.DisposeAsync();

        Assert.Single(module.Invocations["unbindDialog"]);
    }

    [Fact]
    public async Task DialogContent_ReportsTheFinalBounds()
    {
        DialogBounds? reported = null;
        var cut = RenderDialogContent(
            reportBounds: true,
            boundsChanged: EventCallback.Factory.Create<DialogBounds>(
                this,
                (DialogBounds value) => reported = value));

        var content = cut.FindComponent<DialogContent>().Instance;
        await cut.InvokeAsync(() => content.OnDialogBoundsChanged(12, 24, 320, 240));

        Assert.Equal(new DialogBounds(12, 24, 320, 240), reported!.Value);
        Assert.Equal(new DialogBounds(12, 24, 320, 240), content.LastBounds!.Value);
    }

    [Fact]
    public void DialogOptions_DefaultsPreserveTheExistingBehaviour()
    {
        var options = new DialogOptions();

        Assert.Null(options.Width);
        Assert.Null(options.Height);
        Assert.Null(options.WrapperClass);
        Assert.Null(options.Style);
        Assert.Equal(DialogSide.Center, options.Side);
        Assert.False(options.Draggable);
        Assert.False(options.Resizable);
        Assert.True(options.AutoFocusFirstElement);
        Assert.True(options.CloseOnOverlayClick);
        Assert.True(options.CloseOnEscape);
        Assert.True(options.ShowCloseButton);
        Assert.True(options.Modal);
        Assert.Equal(50, options.ZIndex);
        Assert.Equal(768, options.Breakpoint);
    }

    [Fact]
    public void DialogInstance_ExposesDefaultOptions()
    {
        var dialog = new DialogInstance<string>();

        Assert.NotNull(dialog.Options);
        Assert.Equal(new DialogOptions(), dialog.Options);
    }

    [Fact]
    public async Task ShowAsync_FlowsTheOptionsToThePanelAndTheDialogInstance()
    {
        var cut = Render<DialogHost>();
        var options = new DialogOptions
        {
            Title = "Sized dialog",
            Description = "Options flow through the service.",
            Width = "520px",
            Height = "360px",
            MinWidth = "400px",
            WrapperClass = "options-wrapper",
            Style = "border-radius: 4px",
            Side = DialogSide.End,
            Draggable = true,
            Resizable = true,
            AutoFocusFirstElement = true,
            CloseOnOverlayClick = false,
            CloseOnEscape = false,
            ShowCloseButton = false,
            ZIndex = 70,
        };

        var result = _dialogs.ShowAsync<TestDialog, string>(options: options);
        cut.WaitForElement("[data-slot='dialog-content']");

        var dialog = cut.FindComponent<TestDialog>().Instance;
        Assert.Same(options, dialog.Dialog.Options);

        var responsive = cut.FindComponent<ResponsiveDialog>().Instance;
        Assert.Equal("520px", responsive.Width);
        Assert.Equal("360px", responsive.Height);
        Assert.Equal(DialogSide.End, responsive.Side);
        Assert.True(responsive.Draggable);
        Assert.False(responsive.CloseOnOverlayClick);

        var panel = cut.Find("[data-slot='dialog-content']");
        Assert.Contains("width: 520px", panel.GetAttribute("style"));
        Assert.Contains("z-index: 70", panel.GetAttribute("style"));
        Assert.Contains("border-radius: 4px", panel.GetAttribute("style"));
        Assert.Equal("end", panel.GetAttribute("data-side"));
        Assert.Empty(cut.FindAll("[data-slot='dialog-close']"));
        Assert.Contains("options-wrapper", cut.Find("[data-slot='dialog-portal']").ClassName);

        await cut.InvokeAsync(() =>
        {
            dialog.Dialog.Cancel();
            return Task.CompletedTask;
        });

        Assert.Null(await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConfirmAsync_FlowsWidthAndSideToTheConfirmationPanel()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.ConfirmAsync(
            "Delete customer?",
            options: new DialogOptions
            {
                Width = "420px",
                Height = "240px",
                Side = DialogSide.End,
            });

        cut.WaitForElement("[data-slot='dialog-confirm']");

        var panel = cut.Find("[data-slot='dialog-content']");
        Assert.Contains("width: 420px", panel.GetAttribute("style"));
        Assert.Equal("end", panel.GetAttribute("data-side"));

        await cut.Find("[data-slot='dialog-cancel']").ClickAsync();

        Assert.False(await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    private static object? Option(object options, string name) =>
        options.GetType().GetProperty(name)?.GetValue(options);

    private IRenderedComponent<Dialog> RenderDialogContent(
        bool defaultOpen = true,
        string? width = null,
        string? height = null,
        string? minWidth = null,
        string? minHeight = null,
        string? style = null,
        DialogSide side = DialogSide.Center,
        bool draggable = false,
        bool resizable = false,
        bool autoFocus = false,
        bool closeOnOverlayClick = true,
        bool closeOnEscape = true,
        bool showCloseButton = true,
        bool modal = true,
        int zIndex = 50,
        bool reportBounds = false,
        EventCallback<DialogBounds> boundsChanged = default) =>
        Render<Dialog>(parameters => parameters
            .Add(p => p.DefaultOpen, defaultOpen)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DialogContent>(0);
                builder.AddAttribute(1, nameof(DialogContent.Width), width);
                builder.AddAttribute(2, nameof(DialogContent.Height), height);
                builder.AddAttribute(3, nameof(DialogContent.MinWidth), minWidth);
                builder.AddAttribute(4, nameof(DialogContent.MinHeight), minHeight);
                builder.AddAttribute(5, nameof(DialogContent.Style), style);
                builder.AddAttribute(6, nameof(DialogContent.Side), side);
                builder.AddAttribute(7, nameof(DialogContent.Draggable), draggable);
                builder.AddAttribute(8, nameof(DialogContent.Resizable), resizable);
                builder.AddAttribute(9, nameof(DialogContent.AutoFocusFirstElement), autoFocus);
                builder.AddAttribute(10, nameof(DialogContent.CloseOnOverlayClick), closeOnOverlayClick);
                builder.AddAttribute(11, nameof(DialogContent.CloseOnEscape), closeOnEscape);
                builder.AddAttribute(12, nameof(DialogContent.ShowCloseButton), showCloseButton);
                builder.AddAttribute(13, nameof(DialogContent.Modal), modal);
                builder.AddAttribute(14, nameof(DialogContent.ZIndex), zIndex);
                builder.AddAttribute(15, nameof(DialogContent.ReportBounds), reportBounds);
                if (boundsChanged.HasDelegate)
                {
                    builder.AddAttribute(16, nameof(DialogContent.BoundsChanged), boundsChanged);
                }

                builder.AddAttribute(17, nameof(DialogContent.ChildContent), (RenderFragment)(content =>
                {
                    content.OpenElement(0, "p");
                    content.AddContent(1, "Body");
                    content.CloseElement();
                }));
                builder.CloseComponent();
            }));

    private IRenderedComponent<ResponsiveDialog> RenderResponsiveDialog(
        string? width = null,
        string? height = null,
        string? wrapperClass = null,
        DialogSide side = DialogSide.Center,
        bool draggable = false,
        bool resizable = false) =>
        Render<ResponsiveDialog>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .Add(p => p.Width, width)
            .Add(p => p.Height, height)
            .Add(p => p.WrapperClass, wrapperClass)
            .Add(p => p.Side, side)
            .Add(p => p.Draggable, draggable)
            .Add(p => p.Resizable, resizable)
            .Add(p => p.Title, "Title")
            .AddChildContent("Body"));

    /// <summary>A minimal dialog component: it accepts the typed handle and exposes the parameters.</summary>
    public sealed class TestDialog : ComponentBase
    {
        [Parameter] public DialogInstance<string> Dialog { get; set; } = default!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "data-slot", "test-dialog");
            builder.AddContent(2, "Dialog body");
            builder.CloseElement();
        }
    }
}
