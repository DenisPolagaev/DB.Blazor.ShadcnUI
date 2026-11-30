using Bunit;
using DB.Blazor.ShadcnUI;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the navigation-menu contract: the Radix <c>data-slot</c>/<c>data-state</c>/<c>data-motion</c>
/// markup, the viewport vs inline content placement, the controlled value and the keyboard paths.
/// </summary>
public class NavigationMenuTests : BunitContext
{
    public NavigationMenuTests()
    {
        // The parts import the JS module from OnAfterRender; a module stub keeps the import in loose
        // mode without executing the browser-only measurements.
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void NavigationMenu_RendersTheWholeFamilyAndRootData()
    {
        var cut = Render<NavigationMenu<string>>(parameters => parameters.AddChildContent(Menu(twoItems: true)));

        var root = cut.Find("[data-slot='navigation-menu']");
        Assert.Equal("nav", root.LocalName);
        Assert.Equal("true", root.GetAttribute("data-viewport"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));

        var list = cut.Find("[data-slot='navigation-menu-list']");
        Assert.NotNull(list.ParentElement);
        Assert.Equal("div", list.ParentElement!.LocalName);
        Assert.Contains("position: relative", list.ParentElement!.GetAttribute("style")!);

        Assert.Equal(2, cut.FindAll("[data-slot='navigation-menu-item']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='navigation-menu-trigger']").Count);
        Assert.Empty(cut.FindAll("[data-slot='navigation-menu-content']"));
        Assert.Empty(cut.FindAll("[data-slot='navigation-menu-viewport']"));

        var trigger = cut.FindAll("[data-slot='navigation-menu-trigger']")[0];
        Assert.Equal("closed", trigger.GetAttribute("data-state"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Null(trigger.GetAttribute("aria-controls"));
        Assert.Contains("cn-navigation-menu-trigger", trigger.ClassName);
        Assert.Contains("group/navigation-menu-trigger", trigger.ClassName);
        Assert.NotNull(trigger.QuerySelector("svg.cn-navigation-menu-trigger-icon"));

        var indicator = cut.Find("[data-slot='navigation-menu-indicator']");
        Assert.Equal("hidden", indicator.GetAttribute("data-state"));
        Assert.Equal("horizontal", indicator.GetAttribute("data-orientation"));
    }

    [Fact]
    public void NavigationMenu_ClickOpensTheContentInsideTheViewportOnly()
    {
        var cut = Render<NavigationMenu<string>>(parameters => parameters.AddChildContent(Menu(twoItems: true)));

        cut.Find("[data-slot='navigation-menu-trigger']").Click();
        cut.WaitForAssertion(() =>
            Assert.Equal("open", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state")));

        var trigger = cut.Find("[data-slot='navigation-menu-trigger']");
        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.NotNull(trigger.GetAttribute("aria-controls"));

        var viewport = cut.Find("[data-slot='navigation-menu-viewport']");
        Assert.Equal("open", viewport.GetAttribute("data-state"));
        Assert.Equal("horizontal", viewport.GetAttribute("data-orientation"));

        var content = viewport.QuerySelector("[data-slot='navigation-menu-content']");
        Assert.NotNull(content);
        var contentElement = content!;
        Assert.Equal("open", contentElement.GetAttribute("data-state"));
        Assert.Equal("horizontal", contentElement.GetAttribute("data-orientation"));
        Assert.Contains("Products content", contentElement.TextContent);
        Assert.Equal(trigger.GetAttribute("id"), contentElement.GetAttribute("aria-labelledby"));
        Assert.Equal(trigger.GetAttribute("aria-controls"), contentElement.GetAttribute("id"));

        // The content is registered by the item but rendered by the viewport exactly once.
        Assert.Single(cut.FindAll("[data-slot='navigation-menu-content']"));
        Assert.Null(cut.Find("[data-slot='navigation-menu-item']").QuerySelector("[data-slot='navigation-menu-content']"));
    }

    [Fact]
    public void NavigationMenu_SecondClickClosesAndKeepsTheContentForTheExitAnimation()
    {
        var cut = Render<NavigationMenu<string>>(parameters => parameters.AddChildContent(Menu()));

        cut.Find("[data-slot='navigation-menu-trigger']").Click();
        cut.WaitForAssertion(() =>
            Assert.Equal("open", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state")));

        cut.Find("[data-slot='navigation-menu-trigger']").Click();
        cut.WaitForAssertion(() =>
            Assert.Equal("closed", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state")));

        // Two-phase close: the trigger is closed at once, the viewport/content stay mounted with
        // data-state="closed" for the exit animation (Radix's Presence), then unmount.
        Assert.Equal("closed", cut.Find("[data-slot='navigation-menu-viewport']").GetAttribute("data-state"));
        var content = cut.Find("[data-slot='navigation-menu-content']");
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Null(content.GetAttribute("data-motion"));
    }

    [Fact]
    public void NavigationMenu_SwitchingItemsSetsTheRadixMotionAttributes()
    {
        var cut = Render<NavigationMenu<string>>(parameters => parameters.AddChildContent(Menu(twoItems: true)));

        cut.FindAll("[data-slot='navigation-menu-trigger']")[0].Click();
        cut.WaitForAssertion(() =>
            Assert.Equal("open", cut.FindAll("[data-slot='navigation-menu-trigger']")[0].GetAttribute("data-state")));

        cut.FindAll("[data-slot='navigation-menu-trigger']")[1].Click();
        cut.WaitForAssertion(() =>
            Assert.Equal(2, cut.FindAll("[data-slot='navigation-menu-content']").Count));

        var contents = cut.FindAll("[data-slot='navigation-menu-content']");
        var leaving = contents.Single(content => content.GetAttribute("data-state") == "closed");
        var entering = contents.Single(content => content.GetAttribute("data-state") == "open");
        Assert.Equal("to-start", leaving.GetAttribute("data-motion"));
        Assert.Equal("from-end", entering.GetAttribute("data-motion"));
    }

    [Fact]
    public void NavigationMenu_ValueChangedBindsTheOpenItem()
    {
        var cut = Render<BoundMenu>();

        cut.Find("[data-slot='navigation-menu-trigger']").Click();

        cut.WaitForAssertion(() => Assert.Equal("products", cut.Instance.OpenValue));
        cut.WaitForAssertion(() =>
            Assert.Equal("open", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state")));
        Assert.Contains("Products content", cut.Find("[data-slot='navigation-menu-content']").TextContent);
    }

    [Fact]
    public void NavigationMenu_ViewportFalseRendersTheContentInlineInTheItem()
    {
        var cut = Render<NavigationMenu<string>>(parameters => parameters
            .Add(component => component.Viewport, false)
            .AddChildContent(Menu()));

        cut.Find("[data-slot='navigation-menu-trigger']").Click();
        cut.WaitForAssertion(() =>
            Assert.Equal("open", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state")));

        Assert.Equal("false", cut.Find("[data-slot='navigation-menu']").GetAttribute("data-viewport"));
        Assert.Empty(cut.FindAll("[data-slot='navigation-menu-viewport']"));

        var item = cut.Find("[data-slot='navigation-menu-item']");
        var content = item.QuerySelector("[data-slot='navigation-menu-content']");
        Assert.NotNull(content);
        var contentElement = content!;
        Assert.Equal("open", contentElement.GetAttribute("data-state"));
        Assert.Contains("Products content", contentElement.TextContent);
        Assert.Contains("group-data-[viewport=false]/navigation-menu:top-full", contentElement.ClassName);
        Assert.Contains("md:absolute", contentElement.ClassName);
    }

    [Fact]
    public void NavigationMenu_LinkReflectsActive()
    {
        var active = Render<NavigationMenu<string>>(parameters => parameters
            .Add(component => component.DefaultValue, "products")
            .AddChildContent(Menu(activeLink: true)));

        var link = active.Find("[data-slot='navigation-menu-link']");
        Assert.Equal("a", link.LocalName);
        Assert.Equal(string.Empty, link.GetAttribute("data-active"));
        Assert.Equal("page", link.GetAttribute("aria-current"));
        Assert.Contains("cn-navigation-menu-link", link.ClassName);

        var inactive = Render<NavigationMenu<string>>(parameters => parameters
            .Add(component => component.DefaultValue, "products")
            .AddChildContent(Menu(activeLink: false)));

        var inactiveLink = inactive.Find("[data-slot='navigation-menu-link']");
        Assert.Null(inactiveLink.GetAttribute("data-active"));
        Assert.Null(inactiveLink.GetAttribute("aria-current"));
    }

    [Fact]
    public void NavigationMenu_ClickingALinkClosesTheOpenItem()
    {
        var cut = Render<NavigationMenu<string>>(parameters => parameters
            .Add(component => component.DefaultValue, "products")
            .AddChildContent(Menu()));

        Assert.Equal("open", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state"));

        cut.Find("[data-slot='navigation-menu-link']").Click();

        cut.WaitForAssertion(() =>
            Assert.Equal("closed", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state")));
    }

    [Fact]
    public void NavigationMenu_IndicatorIsVisibleOnlyWhileAnItemIsOpen()
    {
        var closed = Render<NavigationMenu<string>>(parameters => parameters.AddChildContent(Menu()));
        Assert.Equal("hidden", closed.Find("[data-slot='navigation-menu-indicator']").GetAttribute("data-state"));

        var open = Render<NavigationMenu<string>>(parameters => parameters
            .Add(component => component.DefaultValue, "products")
            .AddChildContent(Menu()));

        var indicator = open.Find("[data-slot='navigation-menu-indicator']");
        Assert.Equal("visible", indicator.GetAttribute("data-state"));
        Assert.Equal("horizontal", indicator.GetAttribute("data-orientation"));
        Assert.NotNull(indicator.QuerySelector(".cn-navigation-menu-indicator-arrow"));
    }

    [Fact]
    public void NavigationMenu_KeyboardOpensAndEscapeCloses()
    {
        var cut = Render<NavigationMenu<string>>(parameters => parameters.AddChildContent(Menu()));

        cut.Find("[data-slot='navigation-menu-trigger']").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        cut.WaitForAssertion(() =>
            Assert.Equal("open", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state")));

        cut.Find("[data-slot='navigation-menu']").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        cut.WaitForAssertion(() =>
            Assert.Equal("closed", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state")));

        cut.Find("[data-slot='navigation-menu-trigger']").KeyDown(new KeyboardEventArgs { Key = " " });
        cut.WaitForAssertion(() =>
            Assert.Equal("open", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state")));
    }

    [Fact]
    public void NavigationMenu_ArrowDownOpensAClosedTrigger()
    {
        var cut = Render<NavigationMenu<string>>(parameters => parameters.AddChildContent(Menu()));

        cut.Find("[data-slot='navigation-menu-trigger']").KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        cut.WaitForAssertion(() =>
            Assert.Equal("open", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state")));

        Assert.NotNull(cut.Find("[data-slot='navigation-menu-content']"));
    }

    [Fact]
    public void NavigationMenu_ConsumerClassOverridesTheTriggerDefault()
    {
        var cut = Render<NavigationMenu<string>>(parameters => parameters.AddChildContent(Menu(triggerClass: "h-12 px-8")));

        var trigger = cut.Find("[data-slot='navigation-menu-trigger']");
        Assert.Contains("h-12", trigger.ClassName);
        Assert.DoesNotContain("h-9", trigger.ClassName);
        Assert.Contains("px-8", trigger.ClassName);
        Assert.Contains("cn-navigation-menu-trigger", trigger.ClassName);
    }

    [Fact]
    public void NavigationMenu_AutomaticActivationOpensOnHover()
    {
        var cut = Render<NavigationMenu<string>>(parameters => parameters
            .Add(component => component.DelayDuration, 0)
            .AddChildContent(Menu()));

        var trigger = cut.Find("[data-slot='navigation-menu-trigger']");
        trigger.PointerEnter(new PointerEventArgs { PointerType = "mouse" });
        trigger.PointerMove(new PointerEventArgs { PointerType = "mouse" });

        cut.WaitForAssertion(() =>
            Assert.Equal("open", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state")));
    }

    [Fact]
    public void NavigationMenu_ManualActivationIgnoresHoverButStillTogglesOnClick()
    {
        var cut = Render<NavigationMenu<string>>(parameters => parameters
            .Add(component => component.ActivationMode, NavigationMenuActivationMode.Manual)
            .Add(component => component.DelayDuration, 0)
            .AddChildContent(Menu()));

        var trigger = cut.Find("[data-slot='navigation-menu-trigger']");
        trigger.PointerEnter(new PointerEventArgs { PointerType = "mouse" });
        trigger.PointerMove(new PointerEventArgs { PointerType = "mouse" });

        // The same hover opens an automatic menu immediately (delayDuration = 0) but manual mode
        // ignores it.
        Assert.Equal("closed", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state"));

        // Radix's onItemSelect is not gated by the activation mode: a click still toggles.
        cut.Find("[data-slot='navigation-menu-trigger']").Click();
        cut.WaitForAssertion(() =>
            Assert.Equal("open", cut.Find("[data-slot='navigation-menu-trigger']").GetAttribute("data-state")));
    }

    [Fact]
    public void NavigationMenu_ClickAfterFocusOpenedAnotherItemKeepsTheNewItemOpen()
    {
        var cut = Render<NavigationMenu<string>>(parameters => parameters.AddChildContent(Menu(twoItems: true)));
        var triggers = cut.FindAll("[data-slot='navigation-menu-trigger']");

        triggers[0].Click();
        cut.WaitForAssertion(() =>
            Assert.Equal("open", cut.FindAll("[data-slot='navigation-menu-trigger']")[0].GetAttribute("data-state")));

        // Focus enters the second trigger and (inside Radix's skip-delay window) opens it before
        // the click arrives; the click must not toggle that freshly opened item closed.
        cut.FindAll("[data-slot='navigation-menu-trigger']")[1].Focus();
        cut.WaitForAssertion(() =>
            Assert.Equal("open", cut.FindAll("[data-slot='navigation-menu-trigger']")[1].GetAttribute("data-state")));

        cut.FindAll("[data-slot='navigation-menu-trigger']")[1].Click();
        cut.WaitForAssertion(() =>
        {
            var after = cut.FindAll("[data-slot='navigation-menu-trigger']");
            Assert.Equal("closed", after[0].GetAttribute("data-state"));
            Assert.Equal("open", after[1].GetAttribute("data-state"));
        });
    }
    private static RenderFragment Menu(bool twoItems = false, string? triggerClass = null, bool activeLink = true) =>
        builder =>
        {
            builder.OpenComponent<NavigationMenuList<string>>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(list =>
            {
                AddItem(list, 0, "products", "Products", triggerClass, activeLink);
                if (twoItems)
                {
                    AddItem(list, 10, "docs", "Docs", triggerClass, false);
                }
            }));
            builder.CloseComponent();

            builder.OpenComponent<NavigationMenuIndicator<string>>(2);
            builder.CloseComponent();
        };

    private static void AddItem(
        RenderTreeBuilder list,
        int sequence,
        string value,
        string label,
        string? triggerClass,
        bool activeLink)
    {
        list.OpenComponent<NavigationMenuItem<string>>(sequence);
        list.AddAttribute(sequence + 1, "Value", value);
        list.AddAttribute(sequence + 2, "ChildContent", (RenderFragment)(item =>
        {
            item.OpenComponent<NavigationMenuTrigger<string>>(0);
            if (triggerClass is not null)
            {
                item.AddAttribute(1, "Class", triggerClass);
            }

            item.AddAttribute(2, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, label)));
            item.CloseComponent();

            item.OpenComponent<NavigationMenuContent<string>>(3);
            item.AddAttribute(4, "ChildContent", (RenderFragment)(content =>
            {
                content.OpenComponent<NavigationMenuLink<string>>(0);
                content.AddAttribute(1, "Active", activeLink);
                content.AddAttribute(2, "Href", "/" + value);
                content.AddAttribute(3, "ChildContent", (RenderFragment)(link => link.AddContent(0, label + " content")));
                content.CloseComponent();
            }));
            item.CloseComponent();
        }));
        list.CloseComponent();
    }

    /// <summary>Hosts the menu so <c>@bind-Value</c> can be exercised end to end.</summary>
    public sealed class BoundMenu : ComponentBase
    {
        public string OpenValue { get; private set; } = "";

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<NavigationMenu<string>>(0);
            builder.AddAttribute(1, "Value", OpenValue);
            builder.AddAttribute(2, "ValueChanged", EventCallback.Factory.Create<string>(this, value =>
            {
                OpenValue = value;
                StateHasChanged();
            }));
            builder.AddAttribute(3, "ChildContent", Menu());
            builder.CloseComponent();
        }
    }
}
