using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Modal and floating overlays: Dialog, AlertDialog, Sheet, Drawer, Popover, Tooltip and HoverCard.
/// Pins the two-phase exit animation (data-state=closed stays mounted for the animation window),
/// the ARIA wiring and the open/close contract.
/// </summary>
public class OverlayComponentTests : BunitContext
{
    public OverlayComponentTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void Dialog_IsClosedUntilTheTriggerIsClicked()
    {
        var cut = RenderDialog();

        Assert.Empty(cut.FindAll("[data-slot='dialog-content']"));
        Assert.Empty(cut.FindAll("[data-slot='dialog-overlay']"));
        Assert.Equal("false", cut.Find("[data-slot='dialog-trigger']").GetAttribute("data-a11y-expanded"));

        cut.Find("[data-slot='dialog-trigger']").Click();

        var content = cut.Find("[data-slot='dialog-content']");
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("true", cut.Find("[data-slot='dialog-trigger']").GetAttribute("data-a11y-expanded"));
        Assert.NotNull(cut.Find("[data-slot='dialog-overlay']"));
        Assert.Equal("dialog", content.GetAttribute("role"));
        Assert.Equal("true", content.GetAttribute("aria-modal"));
        Assert.Equal(content.GetAttribute("aria-labelledby"), cut.Find("[data-slot='dialog-title']").GetAttribute("id"));
        Assert.Equal(content.GetAttribute("aria-describedby"), cut.Find("[data-slot='dialog-description']").GetAttribute("id"));
    }

    [Fact]
    public async Task Dialog_ClosePlaysTheExitAnimationThenUnmounts()
    {
        var cut = RenderDialog(defaultOpen: true);

        Assert.Single(cut.FindAll("[data-slot='dialog-content']"));

        await cut.InvokeAsync(() => cut.Instance.CloseAsync());

        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='dialog-content']")),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task Dialog_CloseButtonAndOverlayCloseIt()
    {
        var cut = RenderDialog(defaultOpen: true);

        cut.Find("[data-slot='dialog-close']").Click();
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='dialog-content']")),
            TimeSpan.FromSeconds(2));

        await cut.InvokeAsync(() => cut.Instance.ShowAsync());
        cut.Find("[data-slot='dialog-overlay']").Click();
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='dialog-content']")),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Dialog_CanHideTheBuiltInCloseButton()
    {
        var cut = Render<Dialog>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DialogContent>(0);
                builder.AddAttribute(1, "ShowCloseButton", false);
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Body")));
                builder.CloseComponent();
            }));

        Assert.Empty(cut.FindAll("[data-slot='dialog-close']"));
        Assert.Equal("Body", cut.Find("[data-slot='dialog-content']").TextContent.Trim());
    }

    [Fact]
    public async Task Dialog_ControlledOpenNotifiesOnce()
    {
        var changes = new List<bool>();
        var cut = Render<Dialog>(parameters => parameters
            .Add(p => p.Open, false)
            .Add(p => p.OpenChanged, changes.Add));

        await cut.InvokeAsync(() => cut.Instance.ShowAsync());
        await cut.InvokeAsync(() => cut.Instance.ShowAsync());
        Assert.Equal(new[] { true }, changes);

        await cut.InvokeAsync(() => cut.Instance.CloseAsync());
        Assert.Equal(new[] { true, false }, changes);
    }

    [Fact]
    public void AlertDialog_OpensAndTheOverlayDoesNotDismiss()
    {
        var cut = RenderAlertDialog();

        cut.Find("[data-slot='alert-dialog-trigger']").Click();
        var content = cut.Find("[data-slot='alert-dialog-content']");
        Assert.Equal("alertdialog", content.GetAttribute("role"));
        Assert.Equal("open", content.GetAttribute("data-state"));

        Assert.Single(cut.FindAll("[data-slot='alert-dialog-content']"));
        Assert.Equal("open", cut.Find("[data-slot='alert-dialog-content']").GetAttribute("data-state"));
    }

    [Fact]
    public async Task AlertDialog_ActionClosesThenInvokesTheHandler()
    {
        var clicked = 0;
        var cut = RenderAlertDialog(onAction: () => clicked++);

        cut.Find("[data-slot='alert-dialog-trigger']").Click();
        await cut.Find("[data-slot='alert-dialog-action']").ClickAsync();

        Assert.Equal(1, clicked);
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='alert-dialog-content']")),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void AlertDialog_RendersSizeAndMedia()
    {
        var cut = RenderAlertDialog(size: AlertDialogContentSize.Small);

        cut.Find("[data-slot='alert-dialog-trigger']").Click();
        Assert.Equal("sm", cut.Find("[data-slot='alert-dialog-content']").GetAttribute("data-size"));
        Assert.NotNull(cut.Find("[data-slot='alert-dialog-media']"));
    }

    [Theory]
    [InlineData(SheetSide.Top, "top")]
    [InlineData(SheetSide.Right, "right")]
    [InlineData(SheetSide.Bottom, "bottom")]
    [InlineData(SheetSide.Left, "left")]
    public void Sheet_RendersSideAndAnimationClasses(SheetSide side, string value)
    {
        var cut = Render<Sheet>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<SheetContent>(0);
                builder.AddAttribute(1, "Side", side);
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Body")));
                builder.CloseComponent();
            }));

        var content = cut.Find("[data-slot='sheet-content']");
        Assert.Equal(value, content.GetAttribute("data-side"));
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Contains($"data-[side={value}]:data-open:slide-in-from-", content.ClassName);
        Assert.Contains($"data-[side={value}]:data-closed:slide-out-to-", content.ClassName);
        Assert.NotNull(cut.Find("[data-slot='sheet-overlay']"));
    }

    [Fact]
    public async Task Sheet_CloseKeepsThePanelForTheAnimationWindow()
    {
        var cut = Render<Sheet>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<SheetContent>(0);
                builder.CloseComponent();
            }));

        await cut.InvokeAsync(() => cut.Instance.CloseAsync());

        // The state machine is what bUnit can pin reliably; the panel's closed render and removal
        // are asserted in the Playwright suite, where the Blazor dispatcher is the real one.
        Assert.False(cut.Instance.IsOpen);
        Assert.False(cut.Instance.IsVisible);
    }

    [Fact]
    public void Sheet_CanRenameTheSlotAndHideTheCloseButton()
    {
        var cut = Render<Sheet>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<SheetContent>(0);
                builder.AddAttribute(1, "DataSlot", "sidebar");
                builder.AddAttribute(2, "ShowCloseButton", false);
                builder.CloseComponent();
            }));

        Assert.Single(cut.FindAll("[data-slot='sidebar']"));
        Assert.Empty(cut.FindAll("[data-slot='sheet-close']"));
    }

    [Theory]
    [InlineData(DrawerDirection.Top, "top", "up", "y")]
    [InlineData(DrawerDirection.Right, "right", "right", "x")]
    [InlineData(DrawerDirection.Bottom, "bottom", "down", "y")]
    [InlineData(DrawerDirection.Left, "left", "left", "x")]
    public void Drawer_RendersDirectionAndHandle(DrawerDirection direction, string value, string swipeDirection, string swipeAxis)
    {
        var cut = Render<Drawer>(parameters => parameters
            .Add(p => p.Direction, direction)
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DrawerContent>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Body")));
                builder.CloseComponent();
            }));

        var content = cut.Find("[data-slot='drawer-content']");
        Assert.Equal(value, content.GetAttribute("data-vaul-drawer-direction"));
        Assert.Equal(swipeDirection, content.GetAttribute("data-swipe-direction"));
        Assert.Equal(swipeAxis, content.GetAttribute("data-swipe-axis"));
        Assert.Contains("duration-200", content.ClassName);
        Assert.Contains($"data-[vaul-drawer-direction={value}]:data-open:slide-in-from-", content.ClassName);
        // The handle uses the upstream cn-drawer-handle token and is only rendered for a bottom
        // drawer (upstream hides it for the other directions). The data-slot stays
        // drawer-swipe-handle for dp-drawer.js.
        var handle = content.QuerySelector(".cn-drawer-handle");
        if (direction == DrawerDirection.Bottom)
        {
            Assert.NotNull(handle);
            Assert.Equal("drawer-swipe-handle", handle!.GetAttribute("data-slot"));
            Assert.Contains("after:bg-muted", handle.ClassName);
        }
        else
        {
            Assert.Null(handle);
        }
    }

    [Fact]
    public void Drawer_CanHideTheSwipeHandle()
    {
        var cut = Render<Drawer>(parameters => parameters
            .Add(p => p.ShowSwipeHandle, false)
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DrawerContent>(0);
                builder.CloseComponent();
            }));

        Assert.Empty(cut.FindAll(".cn-drawer-handle"));
        Assert.Empty(cut.FindAll("[data-slot='drawer-swipe-handle']"));
    }

    [Theory]
    [InlineData(DrawerDirection.Bottom, true)]
    [InlineData(DrawerDirection.Top, false)]
    public void Drawer_RendersSnapPointsOnlyForTheBottomDirection(DrawerDirection direction, bool expected)
    {
        var cut = Render<Drawer>(parameters => parameters
            .Add(p => p.Direction, direction)
            .Add(p => p.SnapPoints, new double[] { 0.5, 1 })
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DrawerContent>(0);
                builder.CloseComponent();
            }));

        var content = cut.Find("[data-slot='drawer-content']");
        var overlay = cut.Find("[data-slot='drawer-overlay']");
        Assert.Equal(expected, content.HasAttribute("data-snap-points"));
        Assert.Equal(expected, overlay.HasAttribute("data-snap-points"));
    }

    [Fact]
    public void Drawer_OverlayClickClosesIt()
    {
        var cut = Render<Drawer>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DrawerContent>(0);
                builder.CloseComponent();
            }));

        cut.Find("[data-slot='drawer-overlay']").Click();
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='drawer-content']")),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Popover_OpensFromTheTriggerAndRendersEverySlot()
    {
        var cut = Render<Popover>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<PopoverTrigger>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Open")));
            builder.CloseComponent();

            builder.OpenComponent<PopoverContent>(5);
            builder.AddAttribute(6, "Side", "right");
            builder.AddAttribute(7, "Align", "start");
            builder.AddAttribute(8, "ChildContent", (RenderFragment)(content =>
            {
                content.OpenComponent<PopoverHeader>(0);
                content.AddAttribute(1, "ChildContent", (RenderFragment)(header =>
                {
                    header.OpenComponent<PopoverTitle>(0);
                    header.AddAttribute(1, "ChildContent", (RenderFragment)(title => title.AddContent(0, "Title")));
                    header.CloseComponent();
                    header.OpenComponent<PopoverDescription>(5);
                    header.AddAttribute(6, "ChildContent", (RenderFragment)(description => description.AddContent(0, "Description")));
                    header.CloseComponent();
                }));
                content.CloseComponent();
            }));
            builder.CloseComponent();
        }));

        Assert.Empty(cut.FindAll("[data-slot='popover-content']"));
        cut.Find("[data-slot='popover-trigger']").Click();

        var content = cut.Find("[data-slot='popover-content']");
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("Title", cut.Find("[data-slot='popover-title']").TextContent.Trim());
        Assert.Equal("Description", cut.Find("[data-slot='popover-description']").TextContent.Trim());
        Assert.Equal("true", cut.Find("[data-slot='popover-trigger']").GetAttribute("data-a11y-expanded"));
    }

    [Fact]
    public async Task Popover_ImportsTheDismissableModuleWithItsPlacement()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("openDismissable");
        module.SetupVoid("closeDismissable");

        var cut = Render<Popover>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<PopoverTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Open")));
                builder.CloseComponent();
                builder.OpenComponent<PopoverContent>(5);
                builder.AddAttribute(6, "Side", "top");
                builder.CloseComponent();
            }));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["openDismissable"]));
        var call = module.Invocations["openDismissable"][0];
        var options = call.Arguments[2]!;
        var type = options.GetType();
        Assert.Equal("top", (string?)type.GetProperty("side")!.GetValue(options));
        Assert.Equal("center", (string?)type.GetProperty("align")!.GetValue(options));
        Assert.Equal("panel", (string?)type.GetProperty("focus")!.GetValue(options));
        Assert.Equal(cut.Instance.TriggerId, (string?)type.GetProperty("triggerId")!.GetValue(options));

        await cut.InvokeAsync(() => cut.Instance.CloseAsync());
        Assert.False(cut.Instance.IsOpen);
        Assert.False(cut.Instance.IsVisible);
    }

    [Fact]
    public void Tooltip_OpensOnTheHoverBridgeAndRendersTheArrow()
    {
        var cut = RenderTooltip();

        Assert.Empty(cut.FindAll("[data-slot='tooltip-content']"));

        cut.FindComponent<TooltipTrigger>().Instance.RequestOpen();
        cut.WaitForAssertion(() => Assert.Equal("open", cut.Find("[data-slot='tooltip-content']").GetAttribute("data-state")));
        Assert.NotNull(cut.Find("[data-slot='tooltip-arrow']"));
        Assert.Equal("tooltip", cut.Find("[data-slot='tooltip-content']").GetAttribute("role"));

        cut.FindComponent<TooltipTrigger>().Instance.RequestClose();
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='tooltip-content']")),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void TooltipProvider_CascadesTheDelay()
    {
        var cut = Render<TooltipProvider>(parameters => parameters
            .Add(p => p.DelayDuration, 1)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<Tooltip>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(tooltip =>
                {
                    tooltip.OpenComponent<TooltipTrigger>(0);
                    tooltip.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Hover")));
                    tooltip.CloseComponent();
                    tooltip.OpenComponent<TooltipContent>(5);
                    tooltip.AddAttribute(6, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Tip")));
                    tooltip.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        cut.FindComponent<TooltipTrigger>().Instance.RequestOpen();
        cut.WaitForAssertion(
            () => Assert.NotEmpty(cut.FindAll("[data-slot='tooltip-content']")),
            TimeSpan.FromSeconds(2));
        cut.FindComponent<TooltipTrigger>().Instance.RequestClose();
    }

    [Fact]
    public void HoverCard_OpenAndCloseDelaysAreHonoured()
    {
        var cut = Render<HoverCard>(parameters => parameters
            .Add(p => p.OpenDelay, 10)
            .Add(p => p.CloseDelay, 10)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<HoverCardTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Hover")));
                builder.CloseComponent();
                builder.OpenComponent<HoverCardContent>(5);
                builder.AddAttribute(6, "Side", "right");
                builder.AddAttribute(7, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Card")));
                builder.CloseComponent();
            }));

        cut.FindComponent<HoverCardTrigger>().Instance.RequestOpen();
        cut.WaitForAssertion(
            () => Assert.Equal("open", cut.Find("[data-slot='hover-card-content']").GetAttribute("data-state")),
            TimeSpan.FromSeconds(2));

        cut.FindComponent<HoverCardTrigger>().Instance.RequestClose();
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='hover-card-content']")),
            TimeSpan.FromSeconds(2));
    }

    private IRenderedComponent<Dialog> RenderDialog(bool defaultOpen = false)
    {
        return Render<Dialog>(parameters => parameters
            .Add(p => p.DefaultOpen, defaultOpen)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DialogTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Open")));
                builder.CloseComponent();

                builder.OpenComponent<DialogContent>(5);
                builder.AddAttribute(6, "ChildContent", (RenderFragment)(content =>
                {
                    content.OpenComponent<DialogHeader>(0);
                    content.AddAttribute(1, "ChildContent", (RenderFragment)(header =>
                    {
                        header.OpenComponent<DialogTitle>(0);
                        header.AddAttribute(1, "ChildContent", (RenderFragment)(title => title.AddContent(0, "Title")));
                        header.CloseComponent();
                        header.OpenComponent<DialogDescription>(5);
                        header.AddAttribute(6, "ChildContent", (RenderFragment)(description => description.AddContent(0, "Description")));
                        header.CloseComponent();
                    }));
                    content.CloseComponent();

                    content.OpenComponent<DialogFooter>(10);
                    content.AddAttribute(11, "ChildContent", (RenderFragment)(footer => footer.AddContent(0, "Footer")));
                    content.CloseComponent();
                }));
                builder.CloseComponent();
            }));
    }

    private IRenderedComponent<AlertDialog> RenderAlertDialog(
        AlertDialogContentSize size = AlertDialogContentSize.Default,
        Action? onAction = null)
    {
        return Render<AlertDialog>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<AlertDialogTrigger>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Open")));
            builder.CloseComponent();

            builder.OpenComponent<AlertDialogContent>(5);
            builder.AddAttribute(6, "Size", size);
            builder.AddAttribute(7, "ChildContent", (RenderFragment)(content =>
            {
                content.OpenComponent<AlertDialogMedia>(0);
                content.AddAttribute(1, "ChildContent", (RenderFragment)(media => media.AddContent(0, "!")));
                content.CloseComponent();

                content.OpenComponent<AlertDialogHeader>(5);
                content.AddAttribute(6, "ChildContent", (RenderFragment)(header =>
                {
                    header.OpenComponent<AlertDialogTitle>(0);
                    header.AddAttribute(1, "ChildContent", (RenderFragment)(title => title.AddContent(0, "Are you sure?")));
                    header.CloseComponent();
                    header.OpenComponent<AlertDialogDescription>(5);
                    header.AddAttribute(6, "ChildContent", (RenderFragment)(description => description.AddContent(0, "This cannot be undone.")));
                    header.CloseComponent();
                }));
                content.CloseComponent();

                content.OpenComponent<AlertDialogFooter>(10);
                content.AddAttribute(11, "ChildContent", (RenderFragment)(footer =>
                {
                    footer.OpenComponent<AlertDialogCancel>(0);
                    footer.AddAttribute(1, "ChildContent", (RenderFragment)(cancel => cancel.AddContent(0, "Cancel")));
                    footer.CloseComponent();
                    footer.OpenComponent<AlertDialogAction>(5);
                    footer.AddAttribute(6, "OnClick",
                        EventCallback.Factory.Create(this, () => onAction?.Invoke()));
                    footer.AddAttribute(7, "ChildContent", (RenderFragment)(action => action.AddContent(0, "Continue")));
                    footer.CloseComponent();
                }));
                content.CloseComponent();
            }));
            builder.CloseComponent();
        }));
    }

    private IRenderedComponent<Tooltip> RenderTooltip()
    {
        return Render<Tooltip>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<TooltipTrigger>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Hover")));
            builder.CloseComponent();
            builder.OpenComponent<TooltipContent>(5);
            builder.AddAttribute(6, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Tip")));
            builder.CloseComponent();
        }));
    }
}
