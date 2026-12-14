using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Overlay/menu/toast parity: the new root options, their defaults, disabled triggers and
/// the ARIA/direction markup. The JS-side behaviour (focus trap, menu loop, scroll lock) is pinned
/// through the options handed to the shared module.
/// </summary>
public class OverlayParityTests : BunitContext
{
    public OverlayParityTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        Services.AddSingleton<ToastService>();
    }

    private ToastService Service => Services.GetRequiredService<ToastService>();

    // ---------------------------------------------------------------- Popover

    [Fact]
    public void Popover_DefaultsMatchThePreviousBehaviour()
    {
        var cut = Render<Popover>();

        Assert.False(cut.Instance.Modal);
        Assert.True(cut.Instance.AutoFocus);
        Assert.True(cut.Instance.CloseOnEscape);
        Assert.True(cut.Instance.CloseOnOverlayClick);
        Assert.Equal(50, cut.Instance.ZIndex);
        Assert.False(cut.Instance.Disabled);
        Assert.Null(cut.Instance.AriaLabel);
    }

    [Fact]
    public void Popover_AriaLabelRendersDialogMarkupAndZIndex()
    {
        var cut = Render<Popover>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .Add(p => p.AriaLabel, "Filters")
            .Add(p => p.ZIndex, 80)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<PopoverContent>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Body")));
                builder.CloseComponent();
            }));

        var content = cut.Find("[data-slot='popover-content']");
        Assert.Equal("dialog", content.GetAttribute("role"));
        Assert.Equal("Filters", content.GetAttribute("aria-label"));
        Assert.Contains("z-index: 80", content.GetAttribute("style"));
        Assert.Null(content.GetAttribute("aria-modal"));
    }

    [Fact]
    public void Popover_DisabledTriggerDoesNotOpen()
    {
        var cut = Render<Popover>(parameters => parameters
            .Add(p => p.Disabled, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<PopoverTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Open")));
                builder.CloseComponent();
                builder.OpenComponent<PopoverContent>(5);
                builder.CloseComponent();
            }));

        var trigger = cut.Find("[data-slot='popover-trigger']");
        Assert.Equal("true", trigger.GetAttribute("data-a11y-disabled"));

        trigger.Click();

        Assert.Empty(cut.FindAll("[data-slot='popover-content']"));
        Assert.Equal("false", trigger.GetAttribute("data-a11y-expanded"));
    }

    [Fact]
    public void Popover_PassesTheDismissableOptionsToTheModule()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("openDismissable");
        module.SetupVoid("closeDismissable");

        var cut = Render<Popover>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .Add(p => p.Modal, true)
            .Add(p => p.AutoFocus, false)
            .Add(p => p.CloseOnEscape, false)
            .Add(p => p.CloseOnOverlayClick, false)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<PopoverContent>(0);
                builder.CloseComponent();
            }));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["openDismissable"]));
        var options = module.Invocations["openDismissable"][0].Arguments[2]!;
        var type = options.GetType();
        Assert.True((bool)type.GetProperty("modal")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("autoFocus")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("closeOnEscape")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("closeOnOverlayClick")!.GetValue(options)!);
    }

    // ---------------------------------------------------------------- Tooltip

    [Fact]
    public void Tooltip_DisabledTriggerDoesNotOpen()
    {
        var cut = RenderTooltip(disabled: true);

        var trigger = cut.Find("[data-slot='tooltip-trigger']");
        Assert.Equal("true", trigger.GetAttribute("data-a11y-disabled"));

        cut.FindComponent<TooltipTrigger>().Instance.RequestOpen();

        Assert.Empty(cut.FindAll("[data-slot='tooltip-content']"));
    }

    [Fact]
    public void Tooltip_ArrowCanBeHidden()
    {
        var cut = RenderTooltip(arrow: false);

        cut.FindComponent<TooltipTrigger>().Instance.RequestOpen();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='tooltip-content']")));
        Assert.Empty(cut.FindAll("[data-slot='tooltip-arrow']"));
    }

    [Fact]
    public void Tooltip_AriaLabelNamesTheContentAndIsReferencedByTheTrigger()
    {
        var cut = RenderTooltip(ariaLabel: "Save changes");

        cut.FindComponent<TooltipTrigger>().Instance.RequestOpen();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='tooltip-content']")));
        var content = cut.Find("[data-slot='tooltip-content']");
        Assert.Equal("Save changes", content.GetAttribute("aria-label"));

        var trigger = cut.Find("[data-slot='tooltip-trigger']");
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("data-a11y-describedby"));
    }

    [Fact]
    public async Task Tooltip_InteractiveFalseClosesWhenTheTriggerIsLeft()
    {
        var cut = RenderTooltip(interactive: false);

        await cut.InvokeAsync(() => cut.Instance.ShowAsync());
        cut.Instance.SetContentHovered(true);
        await cut.InvokeAsync(() => cut.Instance.HandleTriggerLeaveAsync());

        Assert.False(cut.Instance.IsOpen);
    }

    [Fact]
    public async Task Tooltip_InteractiveTrueStaysOpenWhileTheContentIsHovered()
    {
        var cut = RenderTooltip();

        await cut.InvokeAsync(() => cut.Instance.ShowAsync());
        cut.Instance.SetContentHovered(true);
        await cut.InvokeAsync(() => cut.Instance.HandleTriggerLeaveAsync());

        Assert.True(cut.Instance.IsOpen);
    }

    // ---------------------------------------------------------------- HoverCard

    [Fact]
    public void HoverCard_DisabledTriggerDoesNotOpen()
    {
        var cut = RenderHoverCard(disabled: true);

        var trigger = cut.Find("[data-slot='hover-card-trigger']");
        Assert.Equal("true", trigger.GetAttribute("data-a11y-disabled"));

        cut.FindComponent<HoverCardTrigger>().Instance.RequestOpen();

        Assert.Empty(cut.FindAll("[data-slot='hover-card-content']"));
    }

    [Fact]
    public void HoverCard_AriaLabelRendersOnThePanel()
    {
        var cut = RenderHoverCard(ariaLabel: "Profile");

        cut.FindComponent<HoverCardTrigger>().Instance.RequestOpen();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='hover-card-content']")));
        Assert.Equal("Profile", cut.Find("[data-slot='hover-card-content']").GetAttribute("aria-label"));
    }

    // ---------------------------------------------------------------- Dropdown menu

    [Fact]
    public void DropdownMenu_DefaultsAndPanelMarkup()
    {
        var cut = RenderDropdownMenu(a: "File", dir: "rtl");

        Assert.True(cut.Instance.Loop);
        Assert.False(cut.Instance.Modal);
        Assert.False(cut.Instance.Disabled);

        var content = cut.Find("[data-slot='dropdown-menu-content']");
        Assert.Equal("File", content.GetAttribute("aria-label"));
        Assert.Equal("rtl", content.GetAttribute("dir"));
        // Setting AriaLabel replaces the generated trigger label reference.
        Assert.Null(content.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void DropdownMenu_DisabledTriggerDoesNotOpen()
    {
        var cut = Render<DropdownMenu>(parameters => parameters
            .Add(p => p.Disabled, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DropdownMenuTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Open")));
                builder.CloseComponent();
                builder.OpenComponent<DropdownMenuContent>(5);
                builder.CloseComponent();
            }));

        var trigger = cut.Find("[data-slot='dropdown-menu-trigger']");
        Assert.Equal("true", trigger.GetAttribute("data-a11y-disabled"));

        trigger.Click();

        Assert.Empty(cut.FindAll("[data-slot='dropdown-menu-content']"));
    }

    [Fact]
    public void DropdownMenu_PassesLoopAndModalToTheModule()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("openDismissable");
        module.SetupVoid("closeDismissable");

        var cut = Render<DropdownMenu>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .Add(p => p.Loop, false)
            .Add(p => p.Modal, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DropdownMenuContent>(0);
                builder.CloseComponent();
            }));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["openDismissable"]));
        var options = module.Invocations["openDismissable"][0].Arguments[2]!;
        var type = options.GetType();
        Assert.False((bool)type.GetProperty("loop")!.GetValue(options)!);
        Assert.True((bool)type.GetProperty("modal")!.GetValue(options)!);
    }

    // ---------------------------------------------------------------- Context menu

    [Fact]
    public void ContextMenu_RendersDirectionLabelAndIsGatedByDisabled()
    {
        var enabled = Render<ContextMenu>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .Add(p => p.AriaLabel, "Row actions")
            .Add(p => p.Dir, "rtl")
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ContextMenuContent>(0);
                builder.CloseComponent();
            }));

        var content = enabled.Find("[data-slot='context-menu-content']");
        Assert.Equal("Row actions", content.GetAttribute("aria-label"));
        Assert.Equal("rtl", content.GetAttribute("dir"));

        var disabled = Render<ContextMenu>(parameters => parameters
            .Add(p => p.Disabled, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ContextMenuTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Open")));
                builder.CloseComponent();
                builder.OpenComponent<ContextMenuContent>(5);
                builder.CloseComponent();
            }));

        var trigger = disabled.Find("[data-slot='context-menu-trigger']");
        Assert.Equal("true", trigger.GetAttribute("data-a11y-disabled"));

        trigger.TriggerEvent("oncontextmenu", new MouseEventArgs { ClientX = 20, ClientY = 30 });

        Assert.Empty(disabled.FindAll("[data-slot='context-menu-content']"));
    }

    // ---------------------------------------------------------------- Menubar

    [Fact]
    public void Menubar_RendersDirectionLabelAndIsGatedByDisabled()
    {
        var enabled = RenderMenubar(ariaLabel: "Editor", dir: "rtl");

        Assert.True(enabled.Instance.Loop);
        Assert.False(enabled.Instance.Modal);
        var content = enabled.Find("[data-slot='menubar-content']");
        Assert.Equal("Editor", content.GetAttribute("aria-label"));
        Assert.Equal("rtl", content.GetAttribute("dir"));
        Assert.Equal("rtl", enabled.Find("[data-slot='menubar']").GetAttribute("dir"));

        var disabled = Render<Menubar>(parameters => parameters
            .Add(p => p.Disabled, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<MenubarMenu>(0);
                builder.AddAttribute(1, "DefaultOpen", false);
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(menu =>
                {
                    menu.OpenComponent<MenubarTrigger>(0);
                    menu.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "File")));
                    menu.CloseComponent();
                    menu.OpenComponent<MenubarContent>(5);
                    menu.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        var trigger = disabled.Find("[data-slot='menubar-trigger']");
        Assert.Equal("true", trigger.GetAttribute("aria-disabled"));

        trigger.Click();

        Assert.Empty(disabled.FindAll("[data-slot='menubar-content']"));
    }

    // ---------------------------------------------------------------- Modal family

    [Fact]
    public void Dialog_DefaultsAndAriaLabelOverride()
    {
        var cut = RenderDialog(a: "Account", dir: "rtl");

        var content = cut.Find("[data-slot='dialog-content']");
        Assert.Equal("Account", content.GetAttribute("aria-label"));
        Assert.Equal("rtl", content.GetAttribute("dir"));
        Assert.Null(content.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Dialog_PassesFocusFlagsToTheModule()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("openModal");

        var cut = Render<Dialog>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DialogContent>(0);
                builder.AddAttribute(1, "TrapFocus", false);
                builder.AddAttribute(2, "RestoreFocus", false);
                builder.CloseComponent();
            }));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["openModal"]));
        var options = module.Invocations["openModal"][0].Arguments[2]!;
        var type = options.GetType();
        Assert.False((bool)type.GetProperty("trapFocus")!.GetValue(options)!);
        Assert.False((bool)type.GetProperty("restoreFocus")!.GetValue(options)!);
    }

    [Fact]
    public void Sheet_AriaLabelAndDirection()
    {
        var cut = Render<Sheet>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<SheetContent>(0);
                builder.AddAttribute(1, "AriaLabel", "Settings");
                builder.AddAttribute(2, "Dir", "rtl");
                builder.CloseComponent();
            }));

        var content = cut.Find("[data-slot='sheet-content']");
        Assert.Equal("Settings", content.GetAttribute("aria-label"));
        Assert.Equal("rtl", content.GetAttribute("dir"));
        Assert.Null(content.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void AlertDialog_AriaLabelAndDirection()
    {
        var cut = Render<AlertDialog>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<AlertDialogContent>(0);
                builder.AddAttribute(1, "AriaLabel", "Confirm");
                builder.AddAttribute(2, "Dir", "rtl");
                builder.CloseComponent();
            }));

        var content = cut.Find("[data-slot='alert-dialog-content']");
        Assert.Equal("Confirm", content.GetAttribute("aria-label"));
        Assert.Equal("rtl", content.GetAttribute("dir"));
        Assert.Null(content.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Drawer_AriaLabelAndDirection()
    {
        var cut = Render<Drawer>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DrawerContent>(0);
                builder.AddAttribute(1, "AriaLabel", "Cart");
                builder.AddAttribute(2, "Dir", "rtl");
                builder.CloseComponent();
            }));

        var content = cut.Find("[data-slot='drawer-content']");
        Assert.Equal("Cart", content.GetAttribute("aria-label"));
        Assert.Equal("rtl", content.GetAttribute("dir"));
        Assert.Null(content.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Dialog_KeepsTheTitleLabelledByWhenNoAriaLabelIsSet()
    {
        var cut = RenderDialog();

        var content = cut.Find("[data-slot='dialog-content']");
        Assert.Equal(cut.Find("[data-slot='dialog-title']").GetAttribute("id"), content.GetAttribute("aria-labelledby"));
        Assert.Null(content.GetAttribute("aria-label"));
    }

    // ---------------------------------------------------------------- Toaster

    [Fact]
    public void Toaster_DefaultsToBottomRightWithoutOffset()
    {
        var cut = Render<Toaster>();

        var section = cut.Find("[data-slot='toaster']");
        Assert.Equal("bottom-right", section.GetAttribute("data-position"));
        Assert.Equal("true", section.GetAttribute("data-expanded"));
        Assert.Contains("bottom-0", section.ClassName);
        Assert.Contains("sm:items-end", section.ClassName);
    }

    [Fact]
    public void Toaster_PositionRendersTheCornerClasses()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.Position, ToasterPosition.TopLeft));

        var section = cut.Find("[data-slot='toaster']");
        Assert.Equal("top-left", section.GetAttribute("data-position"));
        Assert.Contains("top-0", section.ClassName);
        Assert.Contains("left-0", section.ClassName);
        Assert.DoesNotContain("bottom-0", section.ClassName);
    }

    [Fact]
    public void Toaster_OffsetIsAnInlinePadding()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.Offset, "1.5rem"));

        Assert.Contains("padding: 1.5rem", cut.Find("[data-slot='toaster']").GetAttribute("style"));
    }

    [Fact]
    public void Toaster_AriaLabelNamesTheRegion()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.AriaLabel, "Alerts"));

        Assert.Equal("Alerts", cut.Find("[data-slot='toaster']").GetAttribute("aria-label"));
    }

    [Fact]
    public void Toaster_MaxToastsKeepsTheNewest()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.MaxToasts, 2));
        Service.Show("First");
        Service.Show("Second");
        Service.Show("Third");

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='sonner-toast']").Count));
        var titles = cut.FindAll("[data-slot='sonner-toast'] .font-medium")
            .Select(title => title.TextContent.Trim())
            .ToArray();
        Assert.Equal(["Third", "Second"], titles);
    }

    [Fact]
    public void Toaster_CloseButtonInstanceDefaultCanHideIt()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.CloseButton, false));
        Service.Show("Saved");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        Assert.Empty(cut.FindAll("[data-slot='sonner-close']"));
    }

    [Fact]
    public void Toaster_CompactLayoutMarksTheStack()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.Expand, false));
        Service.Show("First");
        Service.Show("Second");

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='sonner-toast']").Count));
        var section = cut.Find("[data-slot='toaster']");
        Assert.Equal("false", section.GetAttribute("data-expanded"));
        Assert.Contains("gap-0", section.ClassName);
        Assert.Contains(cut.FindAll("[data-slot='sonner-toast']"), toast => toast.GetAttribute("class")?.Contains("-mt-3") == true);
    }

    [Fact]
    public void Toaster_PerToastTimersStillRunWithTheNewOptions()
    {
        var cut = Render<Toaster>(parameters => parameters
            .Add(p => p.Position, ToasterPosition.TopLeft)
            .Add(p => p.MaxToasts, 1)
            .Add(p => p.CloseButton, false)
            .Add(p => p.Expand, false)
            .Add(p => p.Offset, "2rem")
            .Add(p => p.DurationMilliseconds, 60_000));

        Service.Show("Temporary", new ToastOptions { Duration = TimeSpan.FromMilliseconds(80) });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='sonner-toast']")),
            TimeSpan.FromSeconds(5));
        Assert.Empty(Service.Toasts);
    }

    // ---------------------------------------------------------------- helpers

    private IRenderedComponent<Tooltip> RenderTooltip(
        bool disabled = false,
        bool arrow = true,
        bool interactive = true,
        string? ariaLabel = null)
    {
        return Render<Tooltip>(parameters => parameters
            .Add(p => p.Disabled, disabled)
            .Add(p => p.Arrow, arrow)
            .Add(p => p.Interactive, interactive)
            .Add(p => p.AriaLabel, ariaLabel)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<TooltipTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Hover")));
                builder.CloseComponent();
                builder.OpenComponent<TooltipContent>(5);
                builder.AddAttribute(6, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Tip")));
                builder.CloseComponent();
            }));
    }

    private IRenderedComponent<HoverCard> RenderHoverCard(bool disabled = false, string? ariaLabel = null)
    {
        return Render<HoverCard>(parameters => parameters
            .Add(p => p.OpenDelay, 0)
            .Add(p => p.Disabled, disabled)
            .Add(p => p.AriaLabel, ariaLabel)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<HoverCardTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Hover")));
                builder.CloseComponent();
                builder.OpenComponent<HoverCardContent>(5);
                builder.AddAttribute(6, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Card")));
                builder.CloseComponent();
            }));
    }

    private IRenderedComponent<DropdownMenu> RenderDropdownMenu(string? a = null, string? dir = null)
    {
        return Render<DropdownMenu>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .Add(p => p.AriaLabel, a)
            .Add(p => p.Dir, dir)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DropdownMenuContent>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Item")));
                builder.CloseComponent();
            }));
    }

    private IRenderedComponent<Menubar> RenderMenubar(string? ariaLabel = null, string? dir = null)
    {
        return Render<Menubar>(parameters => parameters
            .Add(p => p.AriaLabel, ariaLabel)
            .Add(p => p.Dir, dir)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<MenubarMenu>(0);
                builder.AddAttribute(1, "DefaultOpen", true);
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(menu =>
                {
                    menu.OpenComponent<MenubarContent>(0);
                    menu.AddAttribute(1, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Item")));
                    menu.CloseComponent();
                }));
                builder.CloseComponent();
            }));
    }

    private IRenderedComponent<Dialog> RenderDialog(string? a = null, string? dir = null)
    {
        return Render<Dialog>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DialogContent>(0);
                builder.AddAttribute(1, "AriaLabel", a);
                builder.AddAttribute(2, "Dir", dir);
                builder.AddAttribute(3, "ChildContent", (RenderFragment)(content =>
                {
                    content.OpenComponent<DialogTitle>(0);
                    content.AddAttribute(1, "ChildContent", (RenderFragment)(title => title.AddContent(0, "Title")));
                    content.CloseComponent();
                }));
                builder.CloseComponent();
            }));
    }
}
