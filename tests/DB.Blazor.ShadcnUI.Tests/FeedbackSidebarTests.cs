using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The sidebar composition (provider state, trigger, collapsed tooltip, slots) and the Sonner
/// toaster (queue, auto-dismiss, exit animation, explicit close).
/// </summary>
public class FeedbackSidebarTests : BunitContext
{
    public FeedbackSidebarTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        Services.AddSingleton<ToastService>();
    }

    [Fact]
    public void SidebarProvider_RendersTheWrapperAndBindsTheShortcut()
    {
        var module = JSInterop.SetupModule(ShadcnJs.ModulePath);
        module.SetupVoid("bindSidebarProvider");

        var cut = Render<SidebarProvider>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent("<div>content</div>"));

        var wrapper = cut.Find("[data-slot='sidebar-wrapper']");
        Assert.Contains("--sidebar-width: 16rem", wrapper.GetAttribute("style"));
        Assert.Contains("group/sidebar-wrapper", wrapper.ClassName);
        Assert.Equal("expanded", cut.Instance.State);

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindSidebarProvider"]));
        var options = module.Invocations["bindSidebarProvider"][0].Arguments[2]!;
        var type = options.GetType();
        Assert.Equal("b", (string?)type.GetProperty("shortcut")!.GetValue(options));
        Assert.Equal(768, (int)type.GetProperty("breakpoint")!.GetValue(options)!);
    }

    [Fact]
    public void SidebarProvider_TriggerTogglesTheState()
    {
        var cut = Render<SidebarProvider>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<SidebarTrigger>(0);
                builder.CloseComponent();
            }));

        Assert.Equal("expanded", cut.Instance.State);
        cut.Find("[data-slot='sidebar-trigger']").Click();
        Assert.False(cut.Instance.IsOpen);
        Assert.Equal("collapsed", cut.Instance.State);

        cut.Find("[data-slot='sidebar-trigger']").Click();
        Assert.True(cut.Instance.IsOpen);
    }

    [Fact]
    public void SidebarProvider_MobileTogglesTheSheetState()
    {
        var cut = Render<SidebarProvider>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<SidebarTrigger>(0);
                builder.CloseComponent();
            }));

        cut.InvokeAsync(() => cut.Instance.SetMobileFromJs(true));
        Assert.True(cut.Instance.IsMobile);

        cut.Find("[data-slot='sidebar-trigger']").Click();
        Assert.True(cut.Instance.OpenMobile);
        Assert.True(cut.Instance.IsOpen);

        cut.Find("[data-slot='sidebar-trigger']").Click();
        Assert.False(cut.Instance.OpenMobile);
    }

    [Fact]
    public void Sidebar_RendersTheDesktopContainerAndSlots()
    {
        var cut = RenderSidebar();

        var sidebar = cut.Find("[data-slot='sidebar']");
        Assert.Equal("expanded", sidebar.GetAttribute("data-state"));
        Assert.Equal("sidebar", sidebar.GetAttribute("data-variant"));
        Assert.Equal("left", sidebar.GetAttribute("data-side"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-gap']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-container']"));
        Assert.NotNull(cut.Find("[data-sidebar='sidebar'][data-slot='sidebar-inner']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-header']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-content']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-footer']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-group']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-group-label']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-group-content']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-group-action']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-menu']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-menu-item']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-menu-badge']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-menu-action']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-menu-skeleton']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-menu-sub']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-menu-sub-button']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-rail']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-separator']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-inset']"));
    }

    [Fact]
    public void Sidebar_MenuButtonRendersALinkOrButtonAndTheActiveState()
    {
        var cut = Render<SidebarProvider>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<SidebarMenu>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(menu =>
                {
                    menu.OpenComponent<SidebarMenuItem>(0);
                    menu.AddAttribute(1, "ChildContent", (RenderFragment)(item =>
                    {
                        item.OpenComponent<SidebarMenuButton>(0);
                        item.AddAttribute(1, "Href", "/dashboard");
                        item.AddAttribute(2, "IsActive", true);
                        item.AddAttribute(3, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Dashboard")));
                        item.CloseComponent();

                        item.OpenComponent<SidebarMenuButton>(10);
                        item.AddAttribute(11, "OnClick", EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, _ => { }));
                        item.AddAttribute(12, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Settings")));
                        item.CloseComponent();
                    }));
                    menu.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        var buttons = cut.FindAll("[data-slot='sidebar-menu-button']");
        Assert.Equal("a", buttons[0].TagName.ToLowerInvariant());
        Assert.Equal("/dashboard", buttons[0].GetAttribute("href"));
        Assert.Equal("true", buttons[0].GetAttribute("data-active"));
        Assert.Equal("button", buttons[1].TagName.ToLowerInvariant());
        Assert.Equal("false", buttons[1].GetAttribute("data-active"));
    }

    [Fact]
    public void Sidebar_CollapsedMenuButtonWrapsTheTooltip()
    {
        var cut = Render<SidebarProvider>(parameters => parameters
            .Add(p => p.DefaultOpen, false)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<SidebarMenuButton>(0);
                builder.AddAttribute(1, "Tooltip", "Dashboard");
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Dashboard")));
                builder.CloseComponent();
            }));

        Assert.NotNull(cut.Find("[data-slot='tooltip-trigger']"));
        Assert.NotNull(cut.Find("[data-slot='sidebar-menu-button']"));
    }

    [Fact]
    public void Sidebar_CollapsibleNoneRendersAPlainContainer()
    {
        var cut = Render<SidebarProvider>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<Sidebar>(0);
                builder.AddAttribute(1, "Collapsible", SidebarCollapsible.None);
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Body")));
                builder.CloseComponent();
            }));

        var sidebar = cut.Find("[data-slot='sidebar']");
        Assert.Contains("w-(--sidebar-width)", sidebar.ClassName);
        Assert.Null(sidebar.GetAttribute("data-state"));
        Assert.Equal("Body", sidebar.TextContent.Trim());
    }

    [Fact]
    public void Sidebar_MobileStateIsTrackedByTheProvider()
    {
        var cut = Render<SidebarProvider>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<Sidebar>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Mobile body")));
                builder.CloseComponent();
            }));

        cut.InvokeAsync(() => cut.Instance.SetMobileFromJs(true));
        cut.InvokeAsync(() => cut.Instance.SetOpenMobileAsync(true));

        Assert.True(cut.Instance.IsMobile);
        Assert.True(cut.Instance.OpenMobile);
    }

    [Fact]
    public async Task Sidebar_DesktopAndMobileSheetInheritTheDirParameter()
    {
        var cut = Render<SidebarProvider>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<Sidebar>(0);
                builder.AddAttribute(1, "Dir", "rtl");
                builder.AddAttribute(2, "Side", SidebarSide.Right);
                builder.AddAttribute(3, "ChildContent", (RenderFragment)(content => content.AddContent(0, "RTL body")));
                builder.CloseComponent();
            }));

        var desktop = cut.Find("[data-slot='sidebar']");
        Assert.Equal("rtl", desktop.GetAttribute("dir"));

        await cut.InvokeAsync(() => cut.Instance.SetMobileFromJs(true));
        await cut.InvokeAsync(() => cut.Instance.SetOpenMobileAsync(true));

        cut.WaitForAssertion(() =>
        {
            var sheet = cut.Find("[data-slot='sidebar'][data-mobile='true']");
            Assert.Equal("rtl", sheet.GetAttribute("dir"));
            Assert.Equal("sidebar", sheet.GetAttribute("data-sidebar"));
        });
    }

    [Fact]
    public void Toaster_BindsSwipeToDismissAndExposesStableToastIds()
    {
        var module = JSInterop.SetupModule("./_content/DB.Blazor.ShadcnUI/dp-toast.js");
        module.SetupVoid("bindToaster");

        var cut = Render<Toaster>();
        var service = Services.GetRequiredService<ToastService>();
        service.Show("Swipe me");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        var root = cut.Find("[data-slot='toaster']");
        Assert.Equal("true", root.GetAttribute("data-swipe-to-dismiss"));
        var toast = cut.Find("[data-slot='sonner-toast']");
        Assert.Equal(service.Toasts[0].Id.ToString(), toast.GetAttribute("data-toast-id"));

        cut.WaitForAssertion(() => Assert.NotEmpty(module.Invocations["bindToaster"]));
        var call = module.Invocations["bindToaster"][^1];
        Assert.IsType<ElementReference>(call.Arguments[0]);
        Assert.IsType<DotNetObjectReference<Toaster>>(call.Arguments[1]);
        var options = call.Arguments[2]!;
        Assert.True((bool)options.GetType().GetProperty("swipeToDismiss")!.GetValue(options)!);
    }

    [Fact]
    public async Task Toaster_SwipedToastIsDismissedThroughTheJsCallback()
    {
        var cut = Render<Toaster>();
        var service = Services.GetRequiredService<ToastService>();
        var id = service.Show("Swipe me");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        await cut.InvokeAsync(() => cut.Instance.OnToastSwiped(id.ToString()));

        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='sonner-toast']")),
            TimeSpan.FromSeconds(2));
        Assert.Empty(service.Toasts);
    }

    [Fact]
    public void Toaster_RendersQueuedToasts()
    {
        var cut = Render<Toaster>();
        var service = Services.GetRequiredService<ToastService>();

        service.Show("Saved", "Your changes were saved.", "Undo");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        var toast = cut.Find("[data-slot='sonner-toast']");
        Assert.Equal("open", toast.GetAttribute("data-state"));
        Assert.Contains("Saved", toast.TextContent);
        Assert.Contains("Your changes were saved.", toast.TextContent);
        Assert.Contains("Undo", toast.TextContent);
        Assert.Equal("Notifications", cut.Find("[data-slot='toaster']").GetAttribute("aria-label"));
    }

    [Fact]
    public void Toaster_RendersTheStatusIcon()
    {
        var cut = Render<Toaster>();
        var service = Services.GetRequiredService<ToastService>();

        service.Show("Saved", ToastType.Success);
        service.Show("Uploading", ToastType.Loading);

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='sonner-toast']").Count));
        var success = cut.FindAll("[data-slot='sonner-toast']").Single(toast => toast.GetAttribute("data-type") == "success");
        Assert.NotNull(success.QuerySelector("[data-icon] svg"));

        var loading = cut.FindAll("[data-slot='sonner-toast']").Single(toast => toast.GetAttribute("data-type") == "loading");
        Assert.Contains("animate-spin", loading.QuerySelector("[data-icon] svg")!.ClassName);
    }

    [Fact]
    public async Task Toaster_CloseButtonPlaysTheExitAnimation()
    {
        var cut = Render<Toaster>();
        var service = Services.GetRequiredService<ToastService>();
        service.Show("Saved");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        await cut.Find("[data-slot='sonner-toast'] button[aria-label='Close']").ClickAsync();

        Assert.Empty(cut.FindAll("[data-slot='sonner-toast']"));
        Assert.Empty(service.Toasts);
    }

    [Fact]
    public void Toaster_AutoDismissesAfterTheDuration()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.DurationMilliseconds, 30));
        var service = Services.GetRequiredService<ToastService>();
        service.Show("Temporary");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='sonner-toast']")),
            TimeSpan.FromSeconds(3));
        Assert.Empty(service.Toasts);
    }

    [Fact]
    public void ToastService_DismissRemovesOnlyTheGivenToast()
    {
        var service = Services.GetRequiredService<ToastService>();
        var first = service.Show("First");
        service.Show("Second");

        Assert.Equal(2, service.Toasts.Count);
        service.Dismiss(first);

        Assert.Single(service.Toasts);
        Assert.Equal("Second", service.Toasts[0].Title);
    }

    private IRenderedComponent<SidebarProvider> RenderSidebar()
    {
        return Render<SidebarProvider>(parameters => parameters
            .Add(p => p.DefaultOpen, true)
            .AddChildContent(builder =>
            {
                Add<Sidebar>(builder, 0, sidebar =>
                {
                    Add<SidebarHeader>(sidebar, 0, header =>
                    {
                        header.OpenComponent<SidebarInput>(0);
                        header.AddAttribute(1, "Placeholder", "Search");
                        header.CloseComponent();
                    });
                    Add<SidebarContent>(sidebar, 10, content =>
                    {
                        Add<SidebarGroup>(content, 0, group =>
                        {
                            Add<SidebarGroupLabel>(group, 0, label => label.AddContent(0, "Group"));
                            Add<SidebarGroupAction>(group, 5, action => action.AddContent(0, "+"));
                            Add<SidebarGroupContent>(group, 10, groupContent =>
                            {
                                Add<SidebarMenu>(groupContent, 0, menu =>
                                {
                                    Add<SidebarMenuItem>(menu, 0, item =>
                                    {
                                        Add<SidebarMenuButton>(item, 0, button => button.AddContent(0, "Item"));
                                        Add<SidebarMenuAction>(item, 5, action => action.AddContent(0, "..."));
                                        Add<SidebarMenuBadge>(item, 10, badge => badge.AddContent(0, "3"));
                                    });
                                    Add<SidebarMenuItem>(menu, 10, item =>
                                    {
                                        Add<SidebarMenuSkeleton>(item, 0);
                                        Add<SidebarMenuSub>(item, 5, sub =>
                                        {
                                            Add<SidebarMenuSubItem>(sub, 0, subItem =>
                                            {
                                                subItem.OpenComponent<SidebarMenuSubButton>(0);
                                                subItem.AddAttribute(1, "Href", "#");
                                                subItem.AddAttribute(2, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Sub")));
                                                subItem.CloseComponent();
                                            });
                                        });
                                    });
                                });
                            });
                        });
                        Add<SidebarSeparator>(content, 10);
                    });
                    Add<SidebarFooter>(sidebar, 20, footer => footer.AddContent(0, "Footer"));
                    Add<SidebarRail>(sidebar, 30);
                });
                Add<SidebarInset>(builder, 10, inset => inset.AddContent(0, "Main"));
            }));
    }

    private static void Add<TComponent>(
        Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder,
        int sequence,
        RenderFragment? content = null)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        if (content is not null)
        {
            builder.AddAttribute(sequence + 1, "ChildContent", content);
        }

        builder.CloseComponent();
    }
}
