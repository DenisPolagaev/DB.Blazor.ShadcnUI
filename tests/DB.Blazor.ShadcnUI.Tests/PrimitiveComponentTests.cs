using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Behaviour and markup of the primitive family: Button, Badge, Alert, Card, AspectRatio, Kbd,
/// Label, Separator, Skeleton, Spinner, Progress and Avatar. Every assertion mirrors what the
/// shadcn/ui v4 (nova preset) source renders or does.
/// </summary>
public class PrimitiveComponentTests : BunitContext
{
    public PrimitiveComponentTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(ButtonVariant.Default, "default")]
    [InlineData(ButtonVariant.Destructive, "destructive")]
    [InlineData(ButtonVariant.Outline, "outline")]
    [InlineData(ButtonVariant.Secondary, "secondary")]
    [InlineData(ButtonVariant.Ghost, "ghost")]
    [InlineData(ButtonVariant.Link, "link")]
    public void Button_RendersEveryVariant(ButtonVariant variant, string value)
    {
        var cut = Render<Button>(parameters => parameters
            .Add(p => p.Variant, variant)
            .AddChildContent("Action"));

        var button = cut.Find("button[data-slot='button']");
        Assert.Equal(value, button.GetAttribute("data-variant"));
        Assert.Contains($"cn-button-variant-{value}", button.ClassName);
        Assert.Equal("Action", button.TextContent.Trim());
    }

    [Theory]
    [InlineData(ButtonSize.Default, "default")]
    [InlineData(ButtonSize.Xs, "xs")]
    [InlineData(ButtonSize.Sm, "sm")]
    [InlineData(ButtonSize.Lg, "lg")]
    [InlineData(ButtonSize.Icon, "icon")]
    [InlineData(ButtonSize.IconXs, "icon-xs")]
    [InlineData(ButtonSize.IconSm, "icon-sm")]
    [InlineData(ButtonSize.IconLg, "icon-lg")]
    public void Button_RendersEverySize(ButtonSize size, string value)
    {
        var cut = Render<Button>(parameters => parameters
            .Add(p => p.Size, size)
            .AddChildContent("Action"));

        var button = cut.Find("button[data-slot='button']");
        Assert.Equal(value, button.GetAttribute("data-size"));
        Assert.Contains($"cn-button-size-{value}", button.ClassName);
    }

    [Fact]
    public void Button_DefaultsToASubmitSafeNativeButton()
    {
        var cut = Render<Button>(parameters => parameters.AddChildContent("Save"));

        var button = cut.Find("button");
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.False(button.HasAttribute("disabled"));
    }

    [Fact]
    public void Button_HonoursTypeDisabledAndOnClick()
    {
        var clicks = 0;
        var cut = Render<Button>(parameters => parameters
            .Add(p => p.Type, "submit")
            .Add(p => p.OnClick, EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++))
            .AddChildContent("Send"));

        cut.Find("button").Click();
        Assert.Equal(1, clicks);
        Assert.Equal("submit", cut.Find("button").GetAttribute("type"));

        var disabled = Render<Button>(parameters => parameters
            .Add(p => p.Disabled, true)
            .Add(p => p.OnClick, EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++))
            .AddChildContent("Send"));

        // bUnit dispatches DOM events even on a disabled button (the browser would not); only the
        // native `disabled` attribute is the contract here.
        Assert.Equal(1, clicks);
        Assert.True(disabled.Find("button").HasAttribute("disabled"));
    }

    [Fact]
    public void Button_CanRenameItsSlotForCompositions()
    {
        var cut = Render<Button>(parameters => parameters
            .Add(p => p.DataSlot, "dialog-close")
            .AddChildContent("Close"));

        Assert.Single(cut.FindAll("[data-slot='dialog-close']"));
    }

    [Fact]
    public void Button_LoadingDisablesTheButtonAndRendersTheSpinner()
    {
        var cut = Render<Button>(parameters => parameters
            .Add(p => p.Loading, true)
            .AddChildContent("Save"));

        var button = cut.Find("button");
        Assert.True(button.HasAttribute("disabled"));
        Assert.Equal("true", button.GetAttribute("aria-busy"));
        Assert.Equal("true", button.GetAttribute("data-loading"));
        Assert.Single(cut.FindAll("[data-slot='spinner']"));
        Assert.Contains("Save", button.TextContent);
    }

    [Fact]
    public void Button_LoadingTextReplacesTheContent()
    {
        var cut = Render<Button>(parameters => parameters
            .Add(p => p.Loading, true)
            .Add(p => p.LoadingText, "Saving…")
            .AddChildContent("Save"));

        Assert.Equal("Saving…", cut.Find("[data-slot='button-loading-text']").TextContent.Trim());
        Assert.Single(cut.FindAll("[data-slot='spinner']"));
    }

    [Fact]
    public void Badge_RemovableRendersAButtonAndRaisesOnRemove()
    {
        var removed = 0;
        var cut = Render<Badge>(parameters => parameters
            .Add(p => p.Removable, true)
            .Add(p => p.OnRemove, EventCallback.Factory.Create(this, () => removed++))
            .AddChildContent("Draft"));

        var button = cut.Find("[data-slot='badge-remove']");
        Assert.Equal("Remove", button.GetAttribute("aria-label"));

        button.Click();
        Assert.Equal(1, removed);
    }

    [Fact]
    public void Badge_NotRemovableHasNoRemoveButton()
    {
        var cut = Render<Badge>(parameters => parameters.AddChildContent("Draft"));

        Assert.Empty(cut.FindAll("[data-slot='badge-remove']"));
    }

    [Fact]
    public void Badge_RemoveLabelOverridesTheLocalizedDefault()
    {
        var cut = Render<Badge>(parameters => parameters
            .Add(p => p.Removable, true)
            .Add(p => p.RemoveLabel, "Убрать")
            .AddChildContent("Draft"));

        Assert.Equal("Убрать", cut.Find("[data-slot='badge-remove']").GetAttribute("aria-label"));
    }

    [Fact]
    public void Button_WithoutLoadingKeepsThePlainMarkup()
    {
        var cut = Render<Button>(parameters => parameters.AddChildContent("Save"));

        var button = cut.Find("button");
        Assert.False(button.HasAttribute("aria-busy"));
        Assert.False(button.HasAttribute("data-loading"));
        Assert.False(button.HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("[data-slot='spinner']"));
        Assert.Empty(cut.FindAll("[data-slot='button-loading-text']"));
    }

    [Theory]
    [InlineData(BadgeVariant.Default, "default")]
    [InlineData(BadgeVariant.Secondary, "secondary")]
    [InlineData(BadgeVariant.Destructive, "destructive")]
    [InlineData(BadgeVariant.Outline, "outline")]
    [InlineData(BadgeVariant.Ghost, "ghost")]
    [InlineData(BadgeVariant.Link, "link")]
    public void Badge_RendersEveryVariant(BadgeVariant variant, string value)
    {
        var cut = Render<Badge>(parameters => parameters
            .Add(p => p.Variant, variant)
            .AddChildContent("Badge"));

        var badge = cut.Find("span[data-slot='badge']");
        Assert.Equal(value, badge.GetAttribute("data-variant"));
        Assert.Contains($"cn-badge-variant-{value}", badge.ClassName);
    }

    [Theory]
    [InlineData(AlertVariant.Default, "default")]
    [InlineData(AlertVariant.Destructive, "destructive")]
    public void Alert_RendersRoleAndVariant(AlertVariant variant, string value)
    {
        var cut = Render<Alert>(parameters => parameters.Add(p => p.Variant, variant));

        var alert = cut.Find("[data-slot='alert']");
        Assert.Equal("alert", alert.GetAttribute("role"));
        Assert.Contains($"cn-alert-variant-{value}", alert.ClassName);
    }

    [Fact]
    public void Card_RendersEverySlotWithTheNovaSize()
    {
        var cut = Render<Card>(parameters => parameters
            .Add(p => p.Size, CardSize.Sm)
            .AddChildContent(builder =>
            {
                AddComponent<CardHeader>(builder, 0, header =>
                {
                    AddComponent<CardTitle>(header, 0, title => title.AddContent(0, "Title"));
                    AddComponent<CardDescription>(header, 2, description => description.AddContent(0, "Description"));
                });
                AddComponent<CardAction>(builder, 10);
                AddComponent<CardContent>(builder, 20, content => content.AddContent(0, "Body"));
                AddComponent<CardFooter>(builder, 30, footer => footer.AddContent(0, "Footer"));
            }));

        Assert.Equal("sm", cut.Find("[data-slot='card']").GetAttribute("data-size"));
        Assert.Equal("Title", cut.Find("[data-slot='card-title']").TextContent.Trim());
        Assert.Equal("Description", cut.Find("[data-slot='card-description']").TextContent.Trim());
        Assert.NotNull(cut.Find("[data-slot='card-action']"));
        Assert.Equal("Body", cut.Find("[data-slot='card-content']").TextContent.Trim());
        Assert.Equal("Footer", cut.Find("[data-slot='card-footer']").TextContent.Trim());
    }

    [Fact]
    public void AspectRatio_DefaultsToOneAndMergesTheConsumerStyle()
    {
        var cut = Render<AspectRatio>(parameters => parameters
            .Add(p => p.Ratio, 16d / 9d)
            .Add(p => p.Style, "max-width: 20rem")
            .AddChildContent("Image"));

        var ratio = cut.Find("[data-slot='aspect-ratio']");
        Assert.Contains("aspect-ratio: 1.7777777777777777", ratio.GetAttribute("style"));
        Assert.Contains("max-width: 20rem", ratio.GetAttribute("style"));
        Assert.Equal("Image", ratio.TextContent.Trim());

        var defaults = Render<AspectRatio>();
        Assert.Contains("aspect-ratio: 1", defaults.Find("[data-slot='aspect-ratio']").GetAttribute("style"));
    }

    [Fact]
    public void Kbd_RendersASemanticKeyboardElement()
    {
        var cut = Render<Kbd>(parameters => parameters.AddChildContent("Ctrl"));
        var kbd = cut.Find("kbd[data-slot='kbd']");
        Assert.Contains("cn-kbd", kbd.ClassName);
        Assert.Equal("Ctrl", kbd.TextContent.Trim());
    }

    [Fact]
    public void Label_LinksToItsControl()
    {
        var cut = Render<Label>(parameters => parameters
            .Add(p => p.For, "email")
            .AddChildContent("Email"));

        var label = cut.Find("label[data-slot='label']");
        Assert.Equal("email", label.GetAttribute("for"));
        Assert.Contains("cn-label", label.ClassName);
    }

    [Fact]
    public void Separator_IsDecorativeByDefaultAndCanBeSemantic()
    {
        var decorative = Render<Separator>();
        var first = decorative.Find("[data-slot='separator']");
        Assert.Equal("none", first.GetAttribute("role"));
        Assert.Null(first.GetAttribute("aria-orientation"));
        Assert.Equal("horizontal", first.GetAttribute("data-orientation"));

        var semantic = Render<Separator>(parameters => parameters
            .Add(p => p.Decorative, false)
            .Add(p => p.Orientation, ShadcnOrientation.Vertical));
        var second = semantic.Find("[data-slot='separator']");
        Assert.Equal("separator", second.GetAttribute("role"));
        Assert.Equal("vertical", second.GetAttribute("aria-orientation"));
        Assert.Contains("bg-border", second.ClassName);
        Assert.Contains("data-vertical:w-px", second.ClassName);
        Assert.Contains("data-vertical:self-stretch", second.ClassName);
    }

    [Fact]
    public void Separator_CanRenameItsSlotForCompositions()
    {
        var cut = Render<Separator>(parameters => parameters.Add(p => p.DataSlot, "item-separator"));
        Assert.Single(cut.FindAll("[data-slot='item-separator']"));
        Assert.Empty(cut.FindAll("[data-slot='separator']"));
    }

    [Fact]
    public void SkeletonAndSpinner_CarryTheirAnimationState()
    {
        var skeleton = Render<Skeleton>();
        Assert.Contains("animate-pulse", skeleton.Find("[data-slot='skeleton']").ClassName);

        var spinner = Render<Spinner>();
        var svg = spinner.Find("svg[data-slot='spinner']");
        Assert.Contains("animate-spin", svg.ClassName);
        Assert.Equal("status", svg.GetAttribute("role"));
    }

    [Theory]
    [InlineData(25d, 100d, 75)]
    [InlineData(0d, 100d, 100)]
    [InlineData(100d, 100d, 0)]
    [InlineData(150d, 100d, 0)]
    [InlineData(50d, 200d, 75)]
    public void Progress_TranslatesTheIndicator(double value, double max, double expectedOffset)
    {
        var cut = Render<Progress>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Max, max));

        var indicator = cut.Find("[data-slot='progress-indicator']");
        Assert.Contains(
            $"translateX(-{expectedOffset.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}%)",
            indicator.GetAttribute("style"));
        Assert.Equal(value.ToString(System.Globalization.CultureInfo.InvariantCulture),
            cut.Find("[data-slot='progress']").GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void Progress_NullValueRendersAnEmptyTrack()
    {
        var cut = Render<Progress>();
        Assert.Null(cut.Find("[data-slot='progress']").GetAttribute("aria-valuenow"));
        Assert.Contains("translateX(-100%)", cut.Find("[data-slot='progress-indicator']").GetAttribute("style"));
    }

    [Theory]
    [InlineData(AvatarSize.Default, "default")]
    [InlineData(AvatarSize.Sm, "sm")]
    [InlineData(AvatarSize.Lg, "lg")]
    public void Avatar_RendersItsSize(AvatarSize size, string value)
    {
        var cut = Render<Avatar>(parameters => parameters.Add(p => p.Size, size));
        Assert.Equal(value, cut.Find("[data-slot='avatar']").GetAttribute("data-size"));
    }

    [Fact]
    public async Task Avatar_ShowsTheFallbackUntilTheImageLoads()
    {
        var cut = RenderAvatar();

        Assert.Single(cut.FindAll("[data-slot='avatar-fallback']"));
        Assert.Empty(cut.FindAll("[data-slot='avatar-image']"));

        await cut.Find("img").TriggerEventAsync("onload", EventArgs.Empty);

        Assert.Single(cut.FindAll("[data-slot='avatar-image']"));
        Assert.Empty(cut.FindAll("[data-slot='avatar-fallback']"));
        Assert.True(cut.Instance.ImageLoaded);
    }

    [Fact]
    public async Task Avatar_KeepsTheFallbackWhenTheImageFails()
    {
        var cut = RenderAvatar();

        await cut.Find("img").TriggerEventAsync("onerror", EventArgs.Empty);

        Assert.Empty(cut.FindAll("[data-slot='avatar-image']"));
        Assert.Single(cut.FindAll("[data-slot='avatar-fallback']"));
        Assert.False(cut.Instance.ImageLoaded);
    }

    [Fact]
    public async Task Avatar_ResetsTheFallbackWhenTheSourceChanges()
    {
        var cut = Render<Avatar>(parameters => parameters
            .AddChildContent(AvatarTree("https://example.test/first.png")));

        await cut.Find("img").TriggerEventAsync("onload", EventArgs.Empty);
        Assert.Single(cut.FindAll("[data-slot='avatar-image']"));

        cut.Render(parameters => parameters
            .AddChildContent(AvatarTree("https://example.test/second.png")));

        Assert.False(cut.Instance.ImageLoaded);
        Assert.Single(cut.FindAll("[data-slot='avatar-fallback']"));
        Assert.Empty(cut.FindAll("[data-slot='avatar-image']"));
    }

    [Fact]
    public void Avatar_GroupCountAndBadgeRenderTheirSlots()
    {
        var cut = Render<AvatarGroup>(parameters => parameters
            .AddChildContent(builder =>
            {
                AddComponent<AvatarGroupCount>(builder, 0, count => count.AddContent(0, "+3"));
                AddComponent<AvatarBadge>(builder, 5);
            }));

        Assert.Equal("+3", cut.Find("[data-slot='avatar-group-count']").TextContent.Trim());
        Assert.NotNull(cut.Find("[data-slot='avatar-badge']"));
        Assert.Contains("cn-avatar-group", cut.Find("[data-slot='avatar-group']").ClassName);
    }

    private IRenderedComponent<Avatar> RenderAvatar()
    {
        return Render<Avatar>(parameters => parameters.AddChildContent(AvatarTree("https://example.test/avatar.png")));
    }

    private static RenderFragment AvatarTree(string src) => builder =>
    {
        builder.OpenComponent<AvatarImage>(0);
        builder.AddAttribute(1, "Src", src);
        builder.AddAttribute(2, "Alt", "Avatar");
        builder.CloseComponent();

        builder.OpenComponent<AvatarFallback>(5);
        builder.AddAttribute(6, "ChildContent", (RenderFragment)(fallback => fallback.AddContent(0, "AB")));
        builder.CloseComponent();
    };

    private static void AddComponent<TComponent>(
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
