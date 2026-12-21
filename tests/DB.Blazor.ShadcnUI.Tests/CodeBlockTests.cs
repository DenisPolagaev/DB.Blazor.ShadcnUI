using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the CodeBlock family: the upstream slots/class lists, the plain-text fallback, line
/// numbers/diff variants and the optional shiki bridge (the module call is recorded, the component
/// never requires a highlighter to render).
/// </summary>
public class CodeBlockTests : BunitContext
{
    private const string CodeBlockModulePath = "./_content/DB.Blazor.ShadcnUI/dp-code-block.js";

    public CodeBlockTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void CodeBlock_RendersTheUpstreamRootContract()
    {
        var cut = Render<CodeBlock>(parameters => parameters
            .Add(p => p.Variant, CodeBlockVariant.Destructive)
            .Add(p => p.Size, CodeBlockSize.Sm)
            .AddChildContent("code"));

        var root = cut.Find("[data-slot='code-block']");
        Assert.Equal("destructive", root.GetAttribute("data-variant"));
        Assert.Equal("sm", root.GetAttribute("data-size"));
        Assert.Contains("cn-code-block", root.ClassName);
        Assert.Contains("cn-code-block-variant-destructive", root.ClassName);
        Assert.Contains("group/code-block", root.ClassName);
    }

    [Fact]
    public void CodeBlock_RendersHeaderTitleActionsAndFooter()
    {
        var cut = Render<CodeBlock>(parameters => parameters.AddChildContent(builder =>
        {
            Add<CodeBlockHeader>(builder, 0, header =>
            {
                Add<CodeBlockTitle>(header, 0, title => title.AddContent(0, "app.ts"));
                Add<CodeBlockActions>(header, 10, actions => actions.AddContent(0, "copy"));
            });
            Add<CodeBlockFooter>(builder, 20, footer => footer.AddContent(0, "footer"));
        }));

        Assert.Equal("app.ts", cut.Find("[data-slot='code-block-title']").TextContent.Trim());
        Assert.Equal("copy", cut.Find("[data-slot='code-block-actions']").TextContent.Trim());
        Assert.Equal("footer", cut.Find("[data-slot='code-block-footer']").TextContent.Trim());
    }

    [Fact]
    public void CodeBlockContent_WithoutLanguageKeepsThePlainTextChild()
    {
        var cut = Render<CodeBlockContent>(parameters => parameters
            .Add(p => p.Code, "const a = 1;\nconst b = 2;"));

        var pre = cut.Find("pre[data-slot='code-block-content']");
        Assert.Equal("ltr", pre.GetAttribute("dir"));
        Assert.Equal("0", pre.GetAttribute("tabindex"));
        Assert.Null(pre.GetAttribute("data-numbered"));
        Assert.Null(pre.GetAttribute("data-wrap"));
        Assert.Equal("const a = 1;\nconst b = 2;", cut.Find("[data-slot='code-block-code']").TextContent);
        Assert.Empty(cut.FindAll("[data-slot='code-block-line']"));
    }

    [Fact]
    public void CodeBlockContent_RendersLineSpansWithLineNumbersAndStartLine()
    {
        var cut = Render<CodeBlockContent>(parameters => parameters
            .Add(p => p.Code, "a\n\nb")
            .Add(p => p.Language, "ts")
            .Add(p => p.LineNumbers, true)
            .Add(p => p.StartLine, 995));

        var pre = cut.Find("pre");
        Assert.Equal("true", pre.GetAttribute("data-numbered"));
        Assert.Contains("counter-reset: line 994", pre.GetAttribute("style"));

        var lines = cut.FindAll("[data-slot='code-block-line']");
        Assert.Equal(3, lines.Count);
        Assert.Equal("default", lines[0].GetAttribute("data-variant"));
        Assert.Equal("\n", lines[1].TextContent);
    }

    [Fact]
    public void CodeBlockContent_RendersDiffAndHighlightedVariants()
    {
        var cut = Render<CodeBlockContent>(parameters => parameters
            .Add(p => p.Code, "same\nremoved\nadded\nmarked")
            .Add(p => p.Language, "tsx")
            .Add(p => p.LineVariants, new[]
            {
                CodeBlockLineVariant.Default,
                CodeBlockLineVariant.Removed,
                CodeBlockLineVariant.Added,
                CodeBlockLineVariant.Highlighted,
            }));

        var lines = cut.FindAll("[data-slot='code-block-line']");
        Assert.Equal("default", lines[0].GetAttribute("data-variant"));
        Assert.Equal("removed", lines[1].GetAttribute("data-variant"));
        Assert.Equal("added", lines[2].GetAttribute("data-variant"));
        Assert.Equal("highlighted", lines[3].GetAttribute("data-variant"));
        Assert.Contains("cn-code-block-line-variant-added", lines[2].ClassName);
    }

    [Fact]
    public void CodeBlockContent_WrapSetsTheUpstreamAttribute()
    {
        var cut = Render<CodeBlockContent>(parameters => parameters
            .Add(p => p.Code, "a long line")
            .Add(p => p.Wrap, true));

        Assert.Equal("true", cut.Find("pre").GetAttribute("data-wrap"));
        Assert.Contains("data-wrap:whitespace-pre-wrap", cut.Find("pre").ClassName);
    }

    [Fact]
    public void CodeBlockContent_UsesTheOptionalHighlighterModuleWhenLanguageIsSet()
    {
        var module = JSInterop.SetupModule(CodeBlockModulePath);
        module.SetupVoid("bindCodeBlockContent");

        var cut = Render<CodeBlockContent>(parameters => parameters
            .Add(p => p.Code, "const a = 1;")
            .Add(p => p.Language, "ts"));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCodeBlockContent"]));
        var call = module.Invocations["bindCodeBlockContent"][0];
        Assert.Equal("const a = 1;", call.Arguments[1]);
        Assert.Equal("ts", call.Arguments[2]);
    }

    [Fact]
    public void CodeBlockContent_AnsiLanguageIsHandledByTheBridgeWithoutAShikiProvider()
    {
        var module = JSInterop.SetupModule(CodeBlockModulePath);
        module.SetupVoid("bindCodeBlockContent");

        var cut = Render<CodeBlockContent>(parameters => parameters
            .Add(p => p.Code, "\u001b[32mok\u001b[0m\nplain")
            .Add(p => p.Language, "ansi"));

        Assert.Equal(2, cut.FindAll("[data-slot='code-block-line']").Count);
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindCodeBlockContent"]));
        var call = module.Invocations["bindCodeBlockContent"][0];
        Assert.Equal("ansi", call.Arguments[2]);
    }

    [Fact]
    public void CodeBlockContent_DoesNotCallTheHighlighterWithoutLanguage()
    {
        var module = JSInterop.SetupModule(CodeBlockModulePath);
        module.SetupVoid("bindCodeBlockContent");

        Render<CodeBlockContent>(parameters => parameters.Add(p => p.Code, "plain"));

        Assert.Empty(module.Invocations["bindCodeBlockContent"]);
    }

    [Fact]
    public async Task CopyButton_CopiesAndResetsTheCopiedState()
    {
        var cut = Render<CodeBlockCopyButton>(parameters => parameters
            .Add(p => p.Value, "pnpm dev")
            .Add(p => p.ResetDelayMilliseconds, 30));

        var button = cut.Find("[data-slot='code-block-copy-button']");
        Assert.Equal("Copy", button.GetAttribute("aria-label"));
        Assert.Contains("cn-code-block-copy-button", button.ClassName);
        Assert.Null(button.GetAttribute("data-copied"));

        await button.ClickAsync();

        Assert.Equal("true", cut.Find("[data-slot='code-block-copy-button']").GetAttribute("data-copied"));
        Assert.Equal("Copied", cut.Find("[data-slot='code-block-copy-button']").GetAttribute("aria-label"));
        Assert.Contains("Copied", cut.Markup);

        cut.WaitForAssertion(
            () => Assert.Null(cut.Find("[data-slot='code-block-copy-button']").GetAttribute("data-copied")),
            TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void CopyButton_ForwardsConsumerClickAndDisabled()
    {
        var clicks = 0;
        var cut = Render<CodeBlockCopyButton>(parameters => parameters
            .Add(p => p.Value, "x")
            .Add(p => p.OnClick, EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++))
            .Add(p => p.Disabled, true));

        Assert.True(cut.Find("button").HasAttribute("disabled"));
        Assert.Single(cut.FindAll("[data-slot='code-block-copy-button']"));
        Assert.Equal(0, clicks);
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
