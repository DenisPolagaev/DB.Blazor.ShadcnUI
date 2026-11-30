using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the U10 terminal variant: the root contract, the per-line prompt, the per-line override,
/// the caret, the CSS-only typing stagger, the prompt-free clipboard value and the regressions that
/// keep a non-terminal block byte-identical.
/// </summary>
public class CodeBlockTerminalTests : BunitContext
{
    public CodeBlockTerminalTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void CodeBlock_TerminalRendersTheUpstreamRootContract()
    {
        var cut = Render<CodeBlock>(parameters => parameters
            .Add(p => p.Variant, CodeBlockVariant.Terminal)
            .AddChildContent("code"));

        var root = cut.Find("[data-slot='code-block']");
        Assert.Equal("terminal", root.GetAttribute("data-variant"));
        Assert.Contains("cn-code-block-variant-terminal", root.ClassName);
        Assert.Equal("terminal", CodeBlockVariant.Terminal.ToDataValue());
    }

    [Fact]
    public void CodeBlockContent_TerminalPrefixesEveryLineWithThePrompt()
    {
        var cut = Render<CodeBlock>(parameters => parameters
            .Add(p => p.Variant, CodeBlockVariant.Terminal)
            .AddChildContent(builder => Add<CodeBlockContent>(builder, 0, ("Code", "echo one\necho two"))));

        var pre = cut.Find("pre[data-slot='code-block-content']");
        Assert.Equal("terminal", pre.GetAttribute("data-variant"));

        var prompts = cut.FindAll("[data-slot='code-block-prompt']");
        Assert.Equal(2, prompts.Count);
        Assert.All(prompts, prompt => Assert.Equal("$", prompt.TextContent));
        Assert.All(prompts, prompt => Assert.Equal("true", prompt.GetAttribute("aria-hidden")));
    }

    [Fact]
    public void CodeBlockContent_TerminalVariantCanBeSetWithoutACodeBlockParent()
    {
        var cut = Render<CodeBlockContent>(parameters => parameters
            .Add(p => p.Variant, CodeBlockVariant.Terminal)
            .Add(p => p.Code, "pnpm dev"));

        Assert.Equal("terminal", cut.Find("pre").GetAttribute("data-variant"));
        Assert.Equal("$", Assert.Single(cut.FindAll("[data-slot='code-block-prompt']")).TextContent);
    }

    [Fact]
    public void CodeBlockContent_TerminalWithoutAPromptRendersNoPrompt()
    {
        var cut = Render<CodeBlock>(parameters => parameters
            .Add(p => p.Variant, CodeBlockVariant.Terminal)
            .Add(p => p.Prompt, (string?)null)
            .AddChildContent(builder => Add<CodeBlockContent>(builder, 0, ("Code", "one\ntwo"))));

        Assert.Equal(2, cut.FindAll("[data-slot='code-block-line']").Count);
        Assert.Empty(cut.FindAll("[data-slot='code-block-prompt']"));
    }

    [Fact]
    public void CodeBlockLine_PromptOverridesTheInheritedPrompt()
    {
        var cut = Render<CodeBlockContent>(parameters => parameters
            .Add(p => p.Variant, CodeBlockVariant.Terminal)
            .Add(p => p.Prompt, "$")
            .AddChildContent(builder =>
            {
                Add<CodeBlockLine>(builder, 0, ("Text", "first"));
                Add<CodeBlockLine>(builder, 10, ("Text", "second"), ("Prompt", ">"));
            }));

        var prompts = cut.FindAll("[data-slot='code-block-prompt']");
        Assert.Equal(2, prompts.Count);
        Assert.Equal("$", prompts[0].TextContent);
        Assert.Equal(">", prompts[1].TextContent);
    }

    [Fact]
    public void CodeBlockContent_TerminalCaretEndsTheLastLine()
    {
        var cut = Render<CodeBlock>(parameters => parameters
            .Add(p => p.Variant, CodeBlockVariant.Terminal)
            .Add(p => p.ShowCaret, true)
            .AddChildContent(builder => Add<CodeBlockContent>(builder, 0, ("Code", "first\nsecond"))));

        var caret = Assert.Single(cut.FindAll("[data-slot='code-block-caret']"));
        Assert.Contains("animate-pulse", caret.ClassName);
        Assert.Contains("motion-reduce:animate-none", caret.ClassName);
        Assert.Equal("true", caret.GetAttribute("aria-hidden"));

        var lines = cut.FindAll("[data-slot='code-block-line']");
        Assert.Equal(0, lines[0].QuerySelectorAll("[data-slot='code-block-caret']").Length);
        Assert.Equal(1, lines[^1].QuerySelectorAll("[data-slot='code-block-caret']").Length);
    }

    [Fact]
    public void CodeBlockContent_TerminalTypingAddsTheCssStagger()
    {
        var cut = Render<CodeBlock>(parameters => parameters
            .Add(p => p.Variant, CodeBlockVariant.Terminal)
            .Add(p => p.Typing, true)
            .AddChildContent(builder => Add<CodeBlockContent>(builder, 0, ("Code", "one\ntwo"))));

        var pre = cut.Find("pre");
        Assert.Equal("true", pre.GetAttribute("data-typing"));
        Assert.Contains("cn-code-block-typing", pre.ClassName);

        var lines = cut.FindAll("[data-slot='code-block-line']");
        Assert.All(lines, line => Assert.Contains("animate-in", line.ClassName));
        Assert.Contains("animation-delay: 0ms", lines[0].GetAttribute("style"));
        Assert.Contains("animation-delay: 60ms", lines[1].GetAttribute("style"));
    }

    [Fact]
    public void CopyButton_StripsThePromptByDefault()
    {
        var cut = Render<CodeBlockCopyButton>(parameters => parameters
            .Add(p => p.Value, "$ pnpm dev\n$ pnpm build")
            .Add(p => p.Prompt, "$"));

        Assert.Equal("$ pnpm dev\n$ pnpm build", cut.Instance.Value);
        Assert.Equal("pnpm dev\npnpm build", cut.Instance.ClipboardValue);
    }

    [Fact]
    public void CopyButton_CopiesTheValueVerbatimWithoutAPromptOrWithIncludePrompt()
    {
        var plain = Render<CodeBlockCopyButton>(parameters => parameters
            .Add(p => p.Value, "pnpm dev"));
        Assert.Equal("pnpm dev", plain.Instance.ClipboardValue);

        var withPrompt = Render<CodeBlockCopyButton>(parameters => parameters
            .Add(p => p.Value, "$ pnpm dev")
            .Add(p => p.Prompt, "$")
            .Add(p => p.IncludePrompt, true));
        Assert.Equal("$ pnpm dev", withPrompt.Instance.ClipboardValue);
    }

    [Fact]
    public async Task CopyButton_WritesThePromptFreeValueToTheClipboard()
    {
        var cut = Render<CodeBlockCopyButton>(parameters => parameters
            .Add(p => p.Value, "$ pnpm dev")
            .Add(p => p.Prompt, "$"));

        await cut.Find("[data-slot='code-block-copy-button']").ClickAsync();

        var invocation = Assert.Single(JSInterop.Invocations["navigator.clipboard.writeText"]);
        Assert.Equal("pnpm dev", invocation.Arguments[0]);
    }

    [Fact]
    public void CodeBlockContent_TerminalKeepsLineNumbersAndStartLine()
    {
        var cut = Render<CodeBlock>(parameters => parameters
            .Add(p => p.Variant, CodeBlockVariant.Terminal)
            .AddChildContent(builder => Add<CodeBlockContent>(
                builder,
                0,
                ("Code", "a\nb"),
                ("LineNumbers", true),
                ("StartLine", 995))));

        var pre = cut.Find("pre");
        Assert.Equal("true", pre.GetAttribute("data-numbered"));
        Assert.Contains("counter-reset: line 994", pre.GetAttribute("style"));
        Assert.Equal(2, cut.FindAll("[data-slot='code-block-line']").Count);
        Assert.Equal(2, cut.FindAll("[data-slot='code-block-prompt']").Count);
    }

    [Fact]
    public void CodeBlockContent_TerminalKeepsTheDiffAndHighlightedVariants()
    {
        var cut = Render<CodeBlock>(parameters => parameters
            .Add(p => p.Variant, CodeBlockVariant.Terminal)
            .AddChildContent(builder => Add<CodeBlockContent>(
                builder,
                0,
                ("Code", "same\nremoved\nadded\nmarked"),
                ("LineVariants", new[]
                {
                    CodeBlockLineVariant.Default,
                    CodeBlockLineVariant.Removed,
                    CodeBlockLineVariant.Added,
                    CodeBlockLineVariant.Highlighted,
                }))));

        var lines = cut.FindAll("[data-slot='code-block-line']");
        Assert.Equal("default", lines[0].GetAttribute("data-variant"));
        Assert.Equal("removed", lines[1].GetAttribute("data-variant"));
        Assert.Equal("added", lines[2].GetAttribute("data-variant"));
        Assert.Equal("highlighted", lines[3].GetAttribute("data-variant"));
        Assert.Contains("cn-code-block-line-variant-added", lines[2].ClassName);
        Assert.Equal(4, cut.FindAll("[data-slot='code-block-prompt']").Count);
    }

    [Fact]
    public void CodeBlock_DefaultVariantStaysUntouched()
    {
        var cut = Render<CodeBlock>(parameters => parameters
            .AddChildContent(builder => Add<CodeBlockContent>(
                builder,
                0,
                ("Code", "a\nb"),
                ("LineNumbers", true))));

        var root = cut.Find("[data-slot='code-block']");
        Assert.Equal("default", root.GetAttribute("data-variant"));
        Assert.DoesNotContain("cn-code-block-variant-terminal", root.ClassName);

        var pre = cut.Find("pre");
        Assert.Null(pre.GetAttribute("data-variant"));
        Assert.Null(pre.GetAttribute("data-typing"));
        Assert.DoesNotContain("cn-code-block-typing", pre.ClassName);

        var lines = cut.FindAll("[data-slot='code-block-line']");
        Assert.Equal(2, lines.Count);
        Assert.All(lines, line => Assert.Null(line.GetAttribute("style")));
        Assert.Empty(cut.FindAll("[data-slot='code-block-prompt']"));
        Assert.Empty(cut.FindAll("[data-slot='code-block-caret']"));
        Assert.Empty(cut.FindAll("[data-slot='code-block-line-body']"));
    }

    private static void Add<TComponent>(
        RenderTreeBuilder builder,
        int sequence,
        params (string Name, object? Value)[] attributes)
        where TComponent : IComponent
    {
        builder.OpenComponent<TComponent>(sequence);
        for (var index = 0; index < attributes.Length; index++)
        {
            builder.AddAttribute(sequence + 1 + index, attributes[index].Name, attributes[index].Value);
        }

        builder.CloseComponent();
    }
}
