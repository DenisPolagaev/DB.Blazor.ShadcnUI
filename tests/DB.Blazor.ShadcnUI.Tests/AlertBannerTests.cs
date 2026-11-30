using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The diceui <c>banner</c> slice of <see cref="Alert"/>: the edge-to-edge variant, the optional
/// icon and the dismiss affordance. The plain alert markup stays pinned by
/// <see cref="PrimitiveComponentTests"/> and <see cref="ComponentMarkupTests"/>; these tests add
/// the banner/close contract on top of it.
/// </summary>
public class AlertBannerTests : BunitContext
{
    public AlertBannerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Banner_RendersTheBannerHookAndTheStripUtilities()
    {
        var cut = Render<Alert>(parameters => parameters
            .Add(p => p.Variant, AlertVariant.Banner)
            .AddChildContent("Scheduled maintenance"));

        var alert = cut.Find("[data-slot='alert']");
        Assert.Equal("banner", alert.GetAttribute("data-variant"));
        Assert.Contains("cn-alert", alert.ClassName);
        Assert.Contains("cn-alert-variant-banner", alert.ClassName);
        Assert.Contains("w-full", alert.ClassName);
        Assert.Contains("rounded-none", alert.ClassName);
        Assert.Contains("border-x-0", alert.ClassName);
        Assert.Equal("alert", alert.GetAttribute("role"));
        Assert.Equal("Scheduled maintenance", alert.TextContent.Trim());
    }

    [Fact]
    public void Dismissible_RendersAnIconCloseButtonWhereTheActionSits()
    {
        var cut = Render<Alert>(parameters => parameters
            .Add(p => p.Variant, AlertVariant.Banner)
            .Add(p => p.Dismissible, true)
            .AddChildContent("Saved"));

        var alert = cut.Find("[data-slot='alert']");
        Assert.Equal("true", alert.GetAttribute("data-dismissible"));
        Assert.Contains("pr-18", alert.ClassName);

        var dismiss = cut.Find("button[data-slot='alert-dismiss']");
        Assert.Equal("Dismiss", dismiss.GetAttribute("aria-label"));
        Assert.Equal("button", dismiss.GetAttribute("type"));
        Assert.Equal("ghost", dismiss.GetAttribute("data-variant"));
        Assert.Equal("icon-sm", dismiss.GetAttribute("data-size"));
        Assert.Contains("cn-alert-dismiss", dismiss.ClassName);
        Assert.Contains("absolute", dismiss.ClassName);
        Assert.Contains("cn-button", dismiss.ClassName);
        Assert.NotNull(dismiss.QuerySelector("svg"));
    }

    [Fact]
    public void DismissButton_InvokesTheCallbackOnceAndHidesTheAlert()
    {
        var dismissals = 0;
        var cut = Render<Alert>(parameters => parameters
            .Add(p => p.Dismissible, true)
            .Add(p => p.OnDismiss, EventCallback.Factory.Create(this, () => dismissals++))
            .AddChildContent("Saved"));

        cut.Find("button[data-slot='alert-dismiss']").Click();

        Assert.Equal(1, dismissals);
        Assert.Empty(cut.FindAll("[data-slot='alert']"));
        Assert.DoesNotContain("Saved", cut.Markup);
    }

    [Fact]
    public void DismissButton_WithoutAHandlerStillHidesTheAlert()
    {
        var cut = Render<Alert>(parameters => parameters
            .Add(p => p.Dismissible, true)
            .AddChildContent("Auto-dismissed"));

        cut.Find("button[data-slot='alert-dismiss']").Click();

        Assert.Empty(cut.FindAll("[data-slot='alert']"));
        Assert.DoesNotContain("Auto-dismissed", cut.Markup);
    }

    [Fact]
    public void NotDismissible_RendersNoCloseButtonAndNoHook()
    {
        var cut = Render<Alert>(parameters => parameters
            .Add(p => p.Variant, AlertVariant.Banner)
            .AddChildContent("Sticky"));

        var alert = cut.Find("[data-slot='alert']");
        Assert.Empty(cut.FindAll("button[data-slot='alert-dismiss']"));
        Assert.Null(alert.GetAttribute("data-dismissible"));
        Assert.DoesNotContain("pr-18", alert.ClassName);
    }

    [Fact]
    public void Icon_RendersAsTheLeadingChild()
    {
        var cut = Render<Alert>(parameters => parameters
            .Add(p => p.Icon, (RenderFragment)(builder =>
                builder.AddMarkupContent(0, "<svg class=\"size-4\" data-testid=\"alert-icon\"></svg>")))
            .AddChildContent("Heads up"));

        var alert = cut.Find("[data-slot='alert']");
        var icon = alert.QuerySelector("svg[data-testid='alert-icon']");

        Assert.NotNull(icon);
        Assert.Same(alert.FirstElementChild, icon);
    }

    [Theory]
    [InlineData(AlertVariant.Default, "default")]
    [InlineData(AlertVariant.Destructive, "destructive")]
    [InlineData(AlertVariant.Banner, "banner")]
    public void EveryVariant_KeepsTheAlertRole(AlertVariant variant, string value)
    {
        var cut = Render<Alert>(parameters => parameters
            .Add(p => p.Variant, variant)
            .AddChildContent("Heads up"));

        var alert = cut.Find("[data-slot='alert']");
        Assert.Equal("alert", alert.GetAttribute("role"));
        Assert.Equal(value, alert.GetAttribute("data-variant"));
    }

    [Theory]
    [InlineData(AlertVariant.Default, "default")]
    [InlineData(AlertVariant.Destructive, "destructive")]
    public void PlainAlert_KeepsItsVariantClassListAndMarkup(AlertVariant variant, string value)
    {
        var cut = Render<Alert>(parameters => parameters
            .Add(p => p.Variant, variant)
            .AddChildContent("Heads up"));

        var alert = cut.Find("[data-slot='alert']");
        Assert.Contains("cn-alert", alert.ClassName);
        Assert.Contains($"cn-alert-variant-{value}", alert.ClassName);
        Assert.DoesNotContain("cn-alert-variant-banner", alert.ClassName);
        Assert.DoesNotContain("rounded-none", alert.ClassName);
        Assert.Empty(cut.FindAll("button"));
        Assert.Equal("Heads up", alert.TextContent.Trim());
    }

    [Fact]
    public void TitleDescriptionAndAction_StillRenderInsideTheBanner()
    {
        var cut = Render<Alert>(parameters => parameters
            .Add(p => p.Variant, AlertVariant.Banner)
            .Add(p => p.Dismissible, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<AlertTitle>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(title => title.AddContent(0, "Heads up")));
                builder.CloseComponent();
                builder.OpenComponent<AlertDescription>(2);
                builder.AddAttribute(3, "ChildContent", (RenderFragment)(description => description.AddContent(0, "Something happened")));
                builder.CloseComponent();
                builder.OpenComponent<AlertAction>(4);
                builder.AddAttribute(5, "ChildContent", (RenderFragment)(action => action.AddContent(0, "Enable")));
                builder.CloseComponent();
            }));

        var title = cut.Find("[data-slot='alert-title']");
        var description = cut.Find("[data-slot='alert-description']");
        var action = cut.Find("[data-slot='alert-action']");

        Assert.Equal("Heads up", title.TextContent.Trim());
        Assert.Contains("cn-alert-title", title.ClassName);
        Assert.Equal("Something happened", description.TextContent.Trim());
        Assert.Contains("cn-alert-description", description.ClassName);
        Assert.Equal("Enable", action.TextContent.Trim());
        Assert.Contains("cn-alert-action", action.ClassName);
        Assert.Single(cut.FindAll("[data-slot='alert-dismiss']"));
    }
}
