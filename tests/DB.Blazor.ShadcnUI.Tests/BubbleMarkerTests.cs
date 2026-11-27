using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the markup contract of the Bubble and Marker families: the <c>data-slot</c> attributes,
/// the <c>data-variant</c>/<c>data-align</c>/<c>data-side</c> values and the class lists must stay
/// what shadcn/ui renders.
/// </summary>
public class BubbleMarkerTests : BunitContext
{
    [Fact]
    public void BubbleGroup_RendersTheGroupSlot()
    {
        var cut = Render<BubbleGroup>(parameters => parameters.AddChildContent("Hi"));

        var group = cut.Find("[data-slot='bubble-group']");
        Assert.Equal("div", group.TagName.ToLowerInvariant());

        var tokens = Tokens(group.ClassName);
        Assert.Contains("cn-bubble-group", tokens);
        Assert.Contains("flex", tokens);
        Assert.Contains("min-w-0", tokens);
        Assert.Contains("flex-col", tokens);
        Assert.Equal("Hi", group.TextContent.Trim());
    }

    [Theory]
    [InlineData(BubbleVariant.Default, "default", "cn-bubble-variant-default")]
    [InlineData(BubbleVariant.Secondary, "secondary", "cn-bubble-variant-secondary")]
    [InlineData(BubbleVariant.Muted, "muted", "cn-bubble-variant-muted")]
    [InlineData(BubbleVariant.Tinted, "tinted", "cn-bubble-variant-tinted")]
    [InlineData(BubbleVariant.Outline, "outline", "cn-bubble-variant-outline")]
    [InlineData(BubbleVariant.Ghost, "ghost", "cn-bubble-variant-ghost")]
    [InlineData(BubbleVariant.Destructive, "destructive", "cn-bubble-variant-destructive")]
    public void Bubble_RendersEveryVariant(BubbleVariant variant, string dataValue, string variantClass)
    {
        var cut = Render<Bubble>(parameters => parameters
            .Add(p => p.Variant, variant)
            .AddChildContent("Hi"));

        var bubble = cut.Find("[data-slot='bubble']");
        Assert.Equal("div", bubble.TagName.ToLowerInvariant());
        Assert.Equal(dataValue, bubble.GetAttribute("data-variant"));
        Assert.Equal("start", bubble.GetAttribute("data-align"));

        var tokens = Tokens(bubble.ClassName);
        Assert.Contains("cn-bubble", tokens);
        Assert.Contains("group/bubble", tokens);
        Assert.Contains("w-fit", tokens);
        Assert.Contains(variantClass, tokens);
    }

    [Fact]
    public void Bubble_AlignEndSetsTheDataAttribute()
    {
        var cut = Render<Bubble>(parameters => parameters
            .Add(p => p.Align, BubbleAlign.End)
            .AddChildContent("Hi"));

        Assert.Equal("end", cut.Find("[data-slot='bubble']").GetAttribute("data-align"));
    }

    [Fact]
    public void BubbleReactions_DefaultsToBottomEnd()
    {
        var cut = Render<BubbleReactions>(parameters => parameters.AddChildContent("+1"));

        var reactions = cut.Find("[data-slot='bubble-reactions']");
        Assert.Equal("div", reactions.TagName.ToLowerInvariant());
        Assert.Equal("bottom", reactions.GetAttribute("data-side"));
        Assert.Equal("end", reactions.GetAttribute("data-align"));

        var tokens = Tokens(reactions.ClassName);
        Assert.Contains("cn-bubble-reactions", tokens);
        Assert.Contains("cn-bubble-reactions-side-bottom", tokens);
        Assert.Contains("cn-bubble-reactions-align-end", tokens);
    }

    [Fact]
    public void BubbleReactions_RendersTopAndStartClasses()
    {
        var cut = Render<BubbleReactions>(parameters => parameters
            .Add(p => p.Side, BubbleSide.Top)
            .Add(p => p.Align, BubbleAlign.Start)
            .AddChildContent("+1"));

        var reactions = cut.Find("[data-slot='bubble-reactions']");
        Assert.Equal("top", reactions.GetAttribute("data-side"));
        Assert.Equal("start", reactions.GetAttribute("data-align"));

        var tokens = Tokens(reactions.ClassName);
        Assert.Contains("cn-bubble-reactions-side-top", tokens);
        Assert.Contains("cn-bubble-reactions-align-start", tokens);
        Assert.DoesNotContain("cn-bubble-reactions-side-bottom", tokens);
        Assert.DoesNotContain("cn-bubble-reactions-align-end", tokens);
    }

    [Fact]
    public void BubbleContent_RendersADivByDefault()
    {
        var cut = Render<BubbleContent>(parameters => parameters.AddChildContent("Hi"));

        var content = cut.Find("[data-slot='bubble-content']");
        Assert.Equal("div", content.TagName.ToLowerInvariant());
        Assert.Null(content.GetAttribute("href"));
        Assert.Empty(cut.FindAll("a"));

        var tokens = Tokens(content.ClassName);
        Assert.Contains("cn-bubble-content", tokens);
        Assert.Contains("max-w-full", tokens);
        Assert.Contains("[button,a]:transition-colors", tokens);
    }

    [Fact]
    public void BubbleContent_HrefRendersAnAnchor()
    {
        var cut = Render<BubbleContent>(parameters => parameters
            .Add(p => p.Href, "#reply")
            .AddChildContent("Hi"));

        var content = cut.Find("[data-slot='bubble-content']");
        Assert.Equal("a", content.TagName.ToLowerInvariant());
        Assert.Equal("#reply", content.GetAttribute("href"));
        Assert.Empty(cut.FindAll("div[data-slot='bubble-content']"));
    }

    [Fact]
    public void BubbleContent_ButtonRendersAButton()
    {
        var cut = Render<BubbleContent>(parameters => parameters
            .Add(p => p.Button, true)
            .AddChildContent("Hi"));

        var content = cut.Find("[data-slot='bubble-content']");
        Assert.Equal("button", content.TagName.ToLowerInvariant());
        Assert.Equal("button", content.GetAttribute("type"));
        Assert.Null(content.GetAttribute("href"));
        Assert.Empty(cut.FindAll("div[data-slot='bubble-content']"));
        Assert.Contains("cn-bubble-content", Tokens(content.ClassName));
    }

    [Fact]
    public void Bubble_ConsumerClassOverridesTheDefaultWidth()
    {
        var cut = Render<Bubble>(parameters => parameters
            .Add(p => p.Class, "w-full max-w-[90%]")
            .AddChildContent("Hi"));

        var tokens = Tokens(cut.Find("[data-slot='bubble']").ClassName);
        Assert.Contains("w-full", tokens);
        Assert.DoesNotContain("w-fit", tokens);
        // The nova style's `max-w-[80%]` lives in `.cn-bubble`, so the class list to merge with
        // only carries `max-w-full`; a consumer max-width replaces it.
        Assert.Contains("max-w-[90%]", tokens);
        Assert.DoesNotContain("max-w-full", tokens);
        Assert.DoesNotContain("max-w-[80%]", tokens);
    }

    [Fact]
    public void Marker_RendersTheDefaultVariant()
    {
        var cut = Render<Marker>(parameters => parameters.AddChildContent("Today"));

        var marker = cut.Find("[data-slot='marker']");
        Assert.Equal("div", marker.TagName.ToLowerInvariant());
        Assert.Equal("default", marker.GetAttribute("data-variant"));

        var tokens = Tokens(marker.ClassName);
        Assert.Contains("cn-marker", tokens);
        Assert.Contains("group/marker", tokens);
        Assert.Contains("w-full", tokens);
        Assert.Contains("cn-marker-variant-default", tokens);
    }

    [Theory]
    [InlineData(MarkerVariant.Separator, "separator", "cn-marker-variant-separator")]
    [InlineData(MarkerVariant.Border, "border", "cn-marker-variant-border")]
    public void Marker_RendersTheVariantClass(MarkerVariant variant, string dataValue, string variantClass)
    {
        var cut = Render<Marker>(parameters => parameters
            .Add(p => p.Variant, variant)
            .AddChildContent("Today"));

        var marker = cut.Find("[data-slot='marker']");
        Assert.Equal(dataValue, marker.GetAttribute("data-variant"));
        Assert.Contains(variantClass, Tokens(marker.ClassName));
    }

    [Fact]
    public void Marker_HrefRendersAnAnchor()
    {
        var cut = Render<Marker>(parameters => parameters
            .Add(p => p.Href, "#marker")
            .AddChildContent("Today"));

        var marker = cut.Find("[data-slot='marker']");
        Assert.Equal("a", marker.TagName.ToLowerInvariant());
        Assert.Equal("#marker", marker.GetAttribute("href"));
        Assert.Empty(cut.FindAll("div[data-slot='marker']"));
    }

    [Fact]
    public void Marker_ButtonRendersAButton()
    {
        var cut = Render<Marker>(parameters => parameters
            .Add(p => p.Button, true)
            .Add(p => p.Variant, MarkerVariant.Separator)
            .AddChildContent("Today"));

        var marker = cut.Find("[data-slot='marker']");
        Assert.Equal("button", marker.TagName.ToLowerInvariant());
        Assert.Equal("button", marker.GetAttribute("type"));
        Assert.Equal("separator", marker.GetAttribute("data-variant"));
        Assert.Null(marker.GetAttribute("href"));
        Assert.Empty(cut.FindAll("div[data-slot='marker']"));
        Assert.Contains("cn-marker", Tokens(marker.ClassName));
    }

    [Fact]
    public void Marker_RendersIconAndContentSlots()
    {
        var cut = Render<Marker>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<MarkerIcon>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(icon => icon.AddContent(0, "*")));
            builder.CloseComponent();

            builder.OpenComponent<MarkerContent>(2);
            builder.AddAttribute(3, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Today")));
            builder.CloseComponent();
        }));

        var icon = cut.Find("[data-slot='marker-icon']");
        Assert.Equal("span", icon.TagName.ToLowerInvariant());
        Assert.Equal("true", icon.GetAttribute("aria-hidden"));
        Assert.Contains("cn-marker-icon", Tokens(icon.ClassName));
        Assert.Contains("shrink-0", Tokens(icon.ClassName));

        var content = cut.Find("[data-slot='marker-content']");
        Assert.Equal("span", content.TagName.ToLowerInvariant());
        var contentTokens = Tokens(content.ClassName);
        Assert.Contains("cn-marker-content", contentTokens);
        Assert.Contains("min-w-0", contentTokens);
        Assert.Contains("wrap-break-word", contentTokens);
        Assert.Equal("Today", content.TextContent.Trim());
    }

    private static string[] Tokens(string? className) =>
        (className ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
