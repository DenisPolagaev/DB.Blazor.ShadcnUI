using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the markup contract of the <c>Attachment</c> family: the <c>data-slot</c> names, the
/// <c>data-state</c>/<c>data-size</c>/<c>data-orientation</c>/<c>data-variant</c> values, the shadcn
/// class lists and the <c>asChild</c> (<see cref="AttachmentTrigger.Href"/>) switch.
/// </summary>
public class AttachmentTests : BunitContext
{
    public AttachmentTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void Attachment_RendersRootSlotsAndDefaults()
    {
        var cut = Render<Attachment>(parameters => parameters.AddChildContent("Report.pdf"));

        var root = cut.Find("div[data-slot='attachment']");
        Assert.Equal("done", root.GetAttribute("data-state"));
        Assert.Equal("default", root.GetAttribute("data-size"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.Contains("cn-attachment", root.ClassName);
        Assert.Contains("cn-attachment-size-default", root.ClassName);
        Assert.Contains("cn-attachment-orientation-horizontal", root.ClassName);
        Assert.Contains("group/attachment", root.ClassName);
        Assert.Contains("border", root.ClassName);
        Assert.Contains("has-[>a,>button]:hover:bg-muted/50", root.ClassName);
        Assert.Contains("data-[state=error]:border-destructive/30", root.ClassName);
        Assert.Contains("data-[state=idle]:border-dashed", root.ClassName);
        Assert.Equal("Report.pdf", root.TextContent.Trim());
    }

    [Theory]
    [InlineData(AttachmentState.Idle, "idle")]
    [InlineData(AttachmentState.Uploading, "uploading")]
    [InlineData(AttachmentState.Processing, "processing")]
    [InlineData(AttachmentState.Error, "error")]
    [InlineData(AttachmentState.Done, "done")]
    public void Attachment_RendersEveryState(AttachmentState state, string expected)
    {
        var cut = Render<Attachment>(parameters => parameters.Add(p => p.State, state));

        Assert.Equal(expected, cut.Find("[data-slot='attachment']").GetAttribute("data-state"));
    }

    [Theory]
    [InlineData(AttachmentSize.Default, "default", "cn-attachment-size-default")]
    [InlineData(AttachmentSize.Sm, "sm", "cn-attachment-size-sm")]
    [InlineData(AttachmentSize.Xs, "xs", "cn-attachment-size-xs")]
    public void Attachment_RendersEverySize(AttachmentSize size, string expectedValue, string expectedClass)
    {
        var cut = Render<Attachment>(parameters => parameters.Add(p => p.Size, size));

        var root = cut.Find("[data-slot='attachment']");
        Assert.Equal(expectedValue, root.GetAttribute("data-size"));
        Assert.Contains(expectedClass, root.ClassName);
    }

    [Theory]
    [InlineData(ShadcnOrientation.Horizontal, "horizontal", "cn-attachment-orientation-horizontal", "items-center")]
    [InlineData(ShadcnOrientation.Vertical, "vertical", "cn-attachment-orientation-vertical", "flex-col")]
    public void Attachment_RendersEveryOrientation(
        ShadcnOrientation orientation,
        string expectedValue,
        string expectedClass,
        string expectedUtility)
    {
        var cut = Render<Attachment>(parameters => parameters.Add(p => p.Orientation, orientation));

        var root = cut.Find("[data-slot='attachment']");
        Assert.Equal(expectedValue, root.GetAttribute("data-orientation"));
        Assert.Contains(expectedClass, root.ClassName);
        Assert.Contains(expectedUtility, root.ClassName);
    }

    [Fact]
    public void Attachment_RendersEveryPartSlot()
    {
        var cut = Render<Attachment>(parameters => parameters
            .AddChildContent(builder =>
            {
                builder.OpenComponent<AttachmentMedia>(0);
                builder.CloseComponent();

                builder.OpenComponent<AttachmentContent>(1);
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(content =>
                {
                    content.OpenComponent<AttachmentTitle>(0);
                    content.AddAttribute(1, "ChildContent", (RenderFragment)(title => title.AddContent(0, "Report.pdf")));
                    content.CloseComponent();

                    content.OpenComponent<AttachmentDescription>(2);
                    content.AddAttribute(3, "ChildContent", (RenderFragment)(description => description.AddContent(0, "2.4 MB")));
                    content.CloseComponent();
                }));
                builder.CloseComponent();

                builder.OpenComponent<AttachmentActions>(3);
                builder.AddAttribute(4, "ChildContent", (RenderFragment)(actions =>
                {
                    actions.OpenComponent<AttachmentAction>(0);
                    actions.AddAttribute(1, "ChildContent", (RenderFragment)(action => action.AddContent(0, "Remove")));
                    actions.CloseComponent();
                }));
                builder.CloseComponent();

                builder.OpenComponent<AttachmentTrigger>(5);
                builder.CloseComponent();
            }));

        Assert.NotNull(cut.Find("[data-slot='attachment']"));
        Assert.NotNull(cut.Find("[data-slot='attachment-media']"));
        Assert.NotNull(cut.Find("[data-slot='attachment-content']"));
        Assert.NotNull(cut.Find("[data-slot='attachment-title']"));
        Assert.NotNull(cut.Find("[data-slot='attachment-description']"));
        Assert.NotNull(cut.Find("[data-slot='attachment-actions']"));
        Assert.NotNull(cut.Find("[data-slot='attachment-action']"));
        Assert.NotNull(cut.Find("[data-slot='attachment-trigger']"));
        Assert.Equal("Report.pdf", cut.Find("[data-slot='attachment-title']").TextContent.Trim());
        Assert.Equal("2.4 MB", cut.Find("[data-slot='attachment-description']").TextContent.Trim());

        Assert.Contains("cn-attachment-content", cut.Find("[data-slot='attachment-content']").ClassName);
        Assert.Contains("cn-attachment-title", cut.Find("[data-slot='attachment-title']").ClassName);
        Assert.Contains("cn-attachment-description", cut.Find("[data-slot='attachment-description']").ClassName);
        Assert.Contains("cn-attachment-actions", cut.Find("[data-slot='attachment-actions']").ClassName);
        Assert.Contains("cn-attachment-trigger", cut.Find("[data-slot='attachment-trigger']").ClassName);
        Assert.Contains(
            "group-data-[state=error]/attachment:text-destructive/80",
            cut.Find("[data-slot='attachment-description']").ClassName);
    }

    [Fact]
    public void AttachmentGroup_RendersScrollSnapClasses()
    {
        var cut = Render<AttachmentGroup>(parameters => parameters.AddChildContent("items"));

        var group = cut.Find("div[data-slot='attachment-group']");
        Assert.Contains("cn-attachment-group", group.ClassName);
        Assert.Contains("scroll-fade-x", group.ClassName);
        Assert.Contains("snap-x", group.ClassName);
        Assert.Contains("scrollbar-none", group.ClassName);
        Assert.Contains("overflow-x-auto", group.ClassName);
        Assert.Contains("overscroll-x-contain", group.ClassName);
        Assert.Contains("*:data-[slot=attachment]:flex-none", group.ClassName);
        Assert.Contains("*:data-[slot=attachment]:snap-start", group.ClassName);
    }

    [Theory]
    [InlineData(AttachmentMediaVariant.Icon, "icon", "cn-attachment-media-variant-icon")]
    [InlineData(AttachmentMediaVariant.Image, "image", "cn-attachment-media-variant-image")]
    public void AttachmentMedia_RendersVariant(
        AttachmentMediaVariant variant,
        string expectedValue,
        string expectedClass)
    {
        var cut = Render<AttachmentMedia>(parameters => parameters.Add(p => p.Variant, variant));

        var media = cut.Find("div[data-slot='attachment-media']");
        Assert.Equal(expectedValue, media.GetAttribute("data-variant"));
        Assert.Contains("cn-attachment-media", media.ClassName);
        Assert.Contains(expectedClass, media.ClassName);
        Assert.Contains("group-data-[state=error]/attachment:bg-destructive/10", media.ClassName);
    }

    [Fact]
    public void AttachmentAction_RendersGhostIconXsButtonByDefault()
    {
        var cut = Render<AttachmentAction>(parameters => parameters.AddChildContent("Remove"));

        var button = cut.Find("button[data-slot='attachment-action']");
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal("ghost", button.GetAttribute("data-variant"));
        Assert.Equal("icon-xs", button.GetAttribute("data-size"));
        Assert.Contains("cn-attachment-action", button.ClassName);
        Assert.Contains("cn-button-variant-ghost", button.ClassName);
        Assert.Contains("cn-button-size-icon-xs", button.ClassName);
        Assert.Equal("Remove", button.TextContent.Trim());
    }

    [Fact]
    public void AttachmentAction_ConsumerOverridesVariantAndSize()
    {
        var cut = Render<AttachmentAction>(parameters => parameters
            .Add(p => p.Variant, ButtonVariant.Secondary)
            .Add(p => p.Size, ButtonSize.Sm)
            .Add(p => p.Class, "rounded-none")
            .AddChildContent("Remove"));

        var button = cut.Find("button[data-slot='attachment-action']");
        Assert.Equal("secondary", button.GetAttribute("data-variant"));
        Assert.Equal("sm", button.GetAttribute("data-size"));
        Assert.Contains("cn-button-variant-secondary", button.ClassName);
        Assert.Contains("cn-button-size-sm", button.ClassName);
        Assert.DoesNotContain("cn-button-variant-ghost", button.ClassName);
        Assert.DoesNotContain("cn-button-size-icon-xs", button.ClassName);
        Assert.Contains("cn-attachment-action", button.ClassName);
        Assert.Contains("rounded-none", button.ClassName);
    }

    [Fact]
    public void AttachmentTrigger_RendersAButtonByDefault()
    {
        var cut = Render<AttachmentTrigger>(parameters => parameters.AddChildContent("Open"));

        var button = cut.Find("button[data-slot='attachment-trigger']");
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Contains("cn-attachment-trigger", button.ClassName);
        Assert.Contains("absolute", button.ClassName);
        Assert.Contains("inset-0", button.ClassName);
        Assert.Contains("z-10", button.ClassName);
        Assert.Contains("outline-none", button.ClassName);
        Assert.Empty(cut.FindAll("a"));
    }

    [Fact]
    public void AttachmentTrigger_RendersALinkAndOmitsTypeWhenHrefIsSet()
    {
        var cut = Render<AttachmentTrigger>(parameters => parameters
            .Add(p => p.Href, "/files/report.pdf")
            .AddChildContent("Open"));

        var link = cut.Find("a[data-slot='attachment-trigger']");
        Assert.Equal("/files/report.pdf", link.GetAttribute("href"));
        Assert.Null(link.GetAttribute("type"));
        Assert.Contains("cn-attachment-trigger", link.ClassName);
        Assert.Empty(cut.FindAll("button[data-slot='attachment-trigger']"));
    }

    [Fact]
    public void Attachment_ConsumerClassMergesWithDefaults()
    {
        // The class list carries no gap utility (gap lives in `.cn-attachment-size-*` in
        // styles/style-nova.css), so the consumer's gap wins there; the markup conflicts below
        // prove that consumer classes go through tailwind-merge instead of being appended.
        var cut = Render<Attachment>(parameters => parameters
            .Add(p => p.Class, "gap-4 items-start border-0")
            .AddChildContent("Report.pdf"));

        var tokens = (cut.Find("[data-slot='attachment']").ClassName ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains("gap-4", tokens);
        Assert.Contains("items-start", tokens);
        Assert.DoesNotContain("items-center", tokens);
        Assert.Contains("border-0", tokens);
        Assert.DoesNotContain("border", tokens);
        Assert.Contains("cn-attachment-size-default", tokens);
    }
}
