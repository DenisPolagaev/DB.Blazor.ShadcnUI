using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The two halves of the trigger contract: <c>Button</c> renders the shadcn link variants as an
/// anchor with the button class list, and every trigger keeps its renderless wrapper in the server
/// markup while <c>dp-trigger.js</c> adopts the ARIA state in the browser.
/// </summary>
/// <remarks>
/// The adoption itself is DOM work: bUnit has no layout and no focusable tree, so the tests pin the
/// wrapper markup and the module call, not the copied attributes.
/// </remarks>
public class ButtonLinkTriggerTests : BunitContext
{
    private readonly BunitJSModuleInterop _triggerModule;

    public ButtonLinkTriggerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        _triggerModule = JSInterop.SetupModule(TriggerA11y.ModulePath);
        _triggerModule.SetupVoid("adoptTrigger");
        _triggerModule.SetupVoid("releaseTrigger");
    }

    [Fact]
    public void Button_WithoutHrefIsStillTheNativeButton()
    {
        var cut = Render<Button>(parameters => parameters.AddChildContent("Save"));

        var button = cut.Find("button");
        Assert.Empty(cut.FindAll("a"));
        Assert.Equal("button", button.GetAttribute("data-slot"));
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal("Save", button.TextContent.Trim());
    }

    [Fact]
    public void Button_WithHrefRendersTheSameSlotsOnAnAnchor()
    {
        var cut = Render<Button>(parameters => parameters
            .Add(p => p.Href, "/docs/button")
            .Add(p => p.Target, "_blank")
            .Add(p => p.Rel, "noopener")
            .Add(p => p.Variant, ButtonVariant.Secondary)
            .Add(p => p.Size, ButtonSize.Sm)
            .AddChildContent("Docs"));

        var link = cut.Find("a");
        Assert.Empty(cut.FindAll("button"));
        Assert.Equal("/docs/button", link.GetAttribute("href"));
        Assert.Equal("_blank", link.GetAttribute("target"));
        Assert.Equal("noopener", link.GetAttribute("rel"));
        Assert.Equal("button", link.GetAttribute("data-slot"));
        Assert.Equal("secondary", link.GetAttribute("data-variant"));
        Assert.Equal("sm", link.GetAttribute("data-size"));
        Assert.Contains("cn-button-variant-secondary", link.ClassName);
        Assert.Contains("cn-button-size-sm", link.ClassName);
        Assert.Null(link.GetAttribute("aria-disabled"));
        Assert.Null(link.GetAttribute("tabindex"));
        Assert.Equal("Docs", link.TextContent.Trim());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Button_BlockedLinkIsAriaDisabledAndDoesNotInvokeOnClick(bool disabled, bool loading)
    {
        var clicks = 0;
        var cut = Render<Button>(parameters => parameters
            .Add(p => p.Href, "/docs/button")
            .Add(p => p.Disabled, disabled)
            .Add(p => p.Loading, loading)
            .Add(p => p.OnClick, EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++))
            .AddChildContent("Docs"));

        var link = cut.Find("a");
        Assert.Equal("true", link.GetAttribute("aria-disabled"));
        Assert.Equal("-1", link.GetAttribute("tabindex"));

        link.Click();

        Assert.Equal(0, clicks);
    }

    [Fact]
    public void Button_LinkSplatsTheConsumerAttributes()
    {
        var cut = Render<Button>(parameters => parameters
            .Add(p => p.Href, "/docs/button")
            .AddUnmatched("id", "docs-link")
            .AddUnmatched("data-analytics", "docs")
            .AddChildContent("Docs"));

        var link = cut.Find("a");
        Assert.Equal("docs-link", link.Id);
        Assert.Equal("docs", link.GetAttribute("data-analytics"));
    }

    [Fact]
    public void Trigger_KeepsTheWrapperAndRendersTheChildUnchanged()
    {
        var cut = Render<Dialog>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<DialogTrigger>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger =>
                trigger.AddMarkupContent(0, "<button type=\"button\" class=\"cn-button\">Open</button>")));
            builder.CloseComponent();
        }));

        var wrapper = cut.Find("[data-slot='dialog-trigger']");
        Assert.Equal("span", wrapper.TagName.ToLowerInvariant());
        Assert.Equal("contents", wrapper.ClassName);
        Assert.Equal("dialog", wrapper.GetAttribute("data-a11y-haspopup"));
        Assert.Equal("false", wrapper.GetAttribute("data-a11y-expanded"));

        var child = wrapper.QuerySelector("button");
        Assert.NotNull(child);
        Assert.Equal("cn-button", child!.ClassName);
        Assert.Null(child.GetAttribute("aria-expanded"));
        Assert.Null(child.GetAttribute("data-state"));
    }

    [Fact]
    public void Trigger_ImportsTheAdoptionModule()
    {
        var cut = Render<Popover>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<PopoverTrigger>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger =>
                trigger.AddMarkupContent(0, "<button type=\"button\">Open</button>")));
            builder.CloseComponent();
        }));

        cut.WaitForAssertion(() => Assert.Single(_triggerModule.Invocations["adoptTrigger"]));

        var call = Assert.Single(_triggerModule.Invocations["adoptTrigger"]);
        Assert.IsType<ElementReference>(call.Arguments[0]);
    }
}
