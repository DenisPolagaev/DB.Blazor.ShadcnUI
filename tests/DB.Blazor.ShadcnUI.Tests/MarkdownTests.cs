using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>Markdown</c> contract: the Markdig pipeline (headings, lists, pipe tables, task
/// lists, autolinks, code fences), the escaped-by-default HTML, the sanitize pass, the streaming
/// throttle with its deterministic final render and the code-block renderer slot.
/// </summary>
public class MarkdownTests : BunitContext
{
    public MarkdownTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<Markdown> RenderMarkdown(
        Action<ComponentParameterCollectionBuilder<Markdown>>? configure = null) =>
        Render<Markdown>(parameters => configure?.Invoke(parameters));

    private static string Html(IRenderedComponent<Markdown> cut) =>
        cut.Find("[data-slot='markdown']").InnerHtml;

    [Fact]
    public void Markdown_RendersHeadingsAndLists()
    {
        var cut = RenderMarkdown(parameters => parameters.Add(p => p.Content,
            """
            # Title

            Intro paragraph.

            - one
            - two
            """));

        Assert.Equal("Title", cut.Find("h1").TextContent.Trim());
        Assert.Equal("Intro paragraph.", cut.Find("p").TextContent.Trim());
        Assert.Equal(2, cut.FindAll("ul > li").Count);
        Assert.Contains("[&_h1]:text-2xl", cut.Find("[data-slot='markdown']").ClassName ?? string.Empty);
    }

    [Fact]
    public void Markdown_TypesetSwitchesToTheShippedTypographyLayer()
    {
        var cut = RenderMarkdown(parameters => parameters
            .Add(p => p.Typeset, true)
            .Add(p => p.Content, "# Title"));

        var root = cut.Find("[data-slot='markdown']");
        Assert.Contains("typeset", root.ClassName!.Split(' '));
        Assert.DoesNotContain("[&_h1]:text-2xl", root.ClassName);
        Assert.Equal("Title", cut.Find("h1").TextContent.Trim());
    }

    [Fact]
    public void Markdown_RendersPipeTablesWithTheSlot()
    {
        var cut = RenderMarkdown(parameters => parameters.Add(p => p.Content,
            """
            | Name | Value |
            | --- | --- |
            | one | 1 |
            | two | 2 |
            """));

        var table = cut.Find("[data-slot='markdown-table']");
        Assert.Equal("TABLE", table.TagName);
        Assert.Equal(2, table.QuerySelectorAll("thead th").Length);
        Assert.Equal(2, table.QuerySelectorAll("tbody tr").Length);
    }

    [Fact]
    public void Markdown_RendersTaskListsAsDisabledCheckboxes()
    {
        var cut = RenderMarkdown(parameters => parameters.Add(p => p.Content,
            """
            - [ ] todo
            - [x] done
            """));

        var inputs = cut.FindAll("input[type='checkbox']");
        Assert.Equal(2, inputs.Count);
        Assert.All(inputs, input => Assert.True(input.HasAttribute("disabled")));
        Assert.True(inputs[1].HasAttribute("checked"));
        Assert.False(inputs[0].HasAttribute("checked"));
    }

    [Fact]
    public void Markdown_RendersFencedCodeAsACodeBlockWithACopyButton()
    {
        var cut = RenderMarkdown(parameters => parameters.Add(p => p.Content,
            """
            ```cs
            var x = 1;
            ```
            """));

        var wrapper = cut.Find("[data-slot='markdown-code']");
        Assert.Equal("cs", wrapper.GetAttribute("data-language"));
        Assert.NotNull(wrapper.QuerySelector("[data-slot='code-block']"));
        Assert.NotNull(wrapper.QuerySelector("[data-slot='code-block-copy-button']"));
        Assert.Contains("var x = 1;", wrapper.TextContent);
        Assert.Empty(cut.FindAll("pre > code.language-cs"));
    }

    [Fact]
    public void Markdown_RendersNestedCodeBlocksAsHtml()
    {
        var cut = RenderMarkdown(parameters => parameters.Add(p => p.Content,
            """
            - step

              ```js
              console.log(1);
              ```
            """));

        Assert.Empty(cut.FindAll("[data-slot='code-block']"));
        var pre = cut.Find("li pre[data-slot='markdown-code']");
        Assert.Contains("language-js", pre.QuerySelector("code")?.ClassName ?? string.Empty);
        Assert.Contains("console.log(1);", pre.TextContent);
    }

    [Fact]
    public void Markdown_AddsNoopenerToEveryLink()
    {
        var cut = RenderMarkdown(parameters => parameters.Add(p => p.Content,
            "[docs](https://example.com/docs)"));

        var link = cut.Find("a");
        Assert.Equal("https://example.com/docs", link.GetAttribute("href"));
        Assert.Equal("noopener", link.GetAttribute("rel"));
    }

    [Fact]
    public void Markdown_TurnsBareUrlsIntoAutolinks()
    {
        var cut = RenderMarkdown(parameters => parameters.Add(p => p.Content,
            "See https://example.com/path for details."));

        var link = cut.Find("a");
        Assert.Equal("https://example.com/path", link.GetAttribute("href"));
        Assert.Equal("noopener", link.GetAttribute("rel"));
    }

    [Fact]
    public void Markdown_EncodesRawHtmlWhenHtmlIsNotAllowed()
    {
        var cut = RenderMarkdown(parameters => parameters.Add(p => p.Content,
            "<script>alert(1)</script>\n\n<div onclick=\"x()\">raw</div>"));

        Assert.Empty(cut.FindAll("script"));
        Assert.Empty(cut.FindAll("div[onclick]"));
        var html = Html(cut);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("&lt;div", html);
    }

    [Fact]
    public void Markdown_RendersRawHtmlWhenItIsAllowed()
    {
        var cut = RenderMarkdown(parameters => parameters
            .Add(p => p.Content, "<b>bold</b>")
            .Add(p => p.AllowHtml, true));

        Assert.Equal("bold", cut.Find("b").TextContent);
    }

    [Fact]
    public void Markdown_DropsExecutableHtmlWhenSanitizingIsOn()
    {
        var cut = RenderMarkdown(parameters => parameters
            .Add(p => p.Content, "<script>alert(1)</script>\n\n<b>ok</b>")
            .Add(p => p.AllowHtml, true));

        Assert.Empty(cut.FindAll("script"));
        Assert.DoesNotContain("alert(1)", Html(cut), StringComparison.Ordinal);
        Assert.Equal("ok", cut.Find("b").TextContent);
    }

    [Fact]
    public void Markdown_WithoutGfmLeavesATableAsPlainParagraphs()
    {
        var cut = RenderMarkdown(parameters => parameters
            .Add(p => p.Content,
                """
                | a | b |
                | - | - |
                | 1 | 2 |
                """)
            .Add(p => p.Gfm, false)
            .Add(p => p.AutoLinks, false));

        Assert.Empty(cut.FindAll("table"));
        Assert.Contains("| a | b |", cut.Find("p").TextContent);
    }

    [Fact]
    public void Markdown_WithoutAutoLinksKeepsABareUrlAsText()
    {
        var cut = RenderMarkdown(parameters => parameters
            .Add(p => p.Content, "See https://example.com now.")
            .Add(p => p.AutoLinks, false));

        Assert.Empty(cut.FindAll("a"));
    }

    [Fact]
    public void Markdown_StripsUnsafeUrlsWhenSanitizing()
    {
        var cut = RenderMarkdown(parameters => parameters.Add(p => p.Content,
            "[click](javascript:alert(1))"));

        var link = cut.Find("a");
        Assert.Null(link.GetAttribute("href"));
        Assert.DoesNotContain("javascript:", Html(cut), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("click", cut.Find("[data-slot='markdown']").TextContent);
    }

    [Fact]
    public void Markdown_KeepsUnsafeUrlsWhenSanitizingIsOff()
    {
        var cut = RenderMarkdown(parameters => parameters
            .Add(p => p.Content, "[click](javascript:alert(1))")
            .Add(p => p.Sanitize, false));

        Assert.Equal("javascript:alert(1)", cut.Find("a").GetAttribute("href"));
    }

    [Fact]
    public void Markdown_UsesTheCustomCodeBlockRenderer()
    {
        var cut = RenderMarkdown(parameters => parameters
            .Add(p => p.Content, "```cs\nvar x = 1;\n```")
            .Add(p => p.CodeBlockRenderer, code => builder =>
            {
                builder.OpenElement(0, "div");
                builder.AddAttribute(1, "data-testid", "custom-code");
                builder.AddContent(2, code);
                builder.CloseElement();
            }));

        Assert.Empty(cut.FindAll("[data-slot='code-block']"));
        var custom = cut.Find("[data-testid='custom-code']");
        Assert.Equal("var x = 1;", custom.TextContent);
        Assert.NotNull(cut.Find("[data-slot='markdown-code'] [data-testid='custom-code']"));
    }

    [Fact]
    public void Markdown_RendersNothingForAnEmptyDocument()
    {
        var cut = RenderMarkdown(parameters => parameters.Add(p => p.Content, "   "));

        Assert.Equal(string.Empty, Html(cut));
        Assert.Equal(string.Empty, cut.Find("[data-slot='markdown']").TextContent);
    }

    [Fact]
    public void Markdown_ForwardsAriaLabelClassAndAttributes()
    {
        var cut = RenderMarkdown(parameters => parameters
            .Add(p => p.Content, "hello")
            .Add(p => p.AriaLabel, "Assistant answer")
            .Add(p => p.Class, "prose-sm")
            .AddUnmatched("data-testid", "answer"));

        var root = cut.Find("[data-slot='markdown']");
        Assert.Equal("Assistant answer", root.GetAttribute("aria-label"));
        Assert.Contains("cn-markdown", root.ClassName ?? string.Empty);
        Assert.Contains("prose-sm", root.ClassName ?? string.Empty);
        Assert.Equal("answer", root.GetAttribute("data-testid"));
    }

    [Fact]
    public void Markdown_StreamingShowsTheNextChunkAfterTheInterval()
    {
        var cut = RenderMarkdown(parameters => parameters
            .Add(p => p.Content, "# One")
            .Add(p => p.Streaming, true)
            .Add(p => p.StreamingIntervalMs, 20));

        // The first chunk is rendered immediately, so the composer never flashes empty.
        Assert.Equal("One", cut.Find("h1").TextContent.Trim());

        cut.Render(parameters => parameters
            .Add(p => p.Content, "# One\n\nThe second paragraph.")
            .Add(p => p.Streaming, true)
            .Add(p => p.StreamingIntervalMs, 20));

        cut.WaitForAssertion(
            () => Assert.Contains("The second paragraph.", cut.Find("[data-slot='markdown']").TextContent),
            TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Markdown_StopsStreamingRendersOnceTheFinalContentArrives()
    {
        var cut = RenderMarkdown(parameters => parameters
            .Add(p => p.Content, "# One")
            .Add(p => p.Streaming, true)
            .Add(p => p.StreamingIntervalMs, 5));

        cut.Render(parameters => parameters
            .Add(p => p.Content, "# One\n\nThe final paragraph.")
            .Add(p => p.Streaming, false));

        // The final value is rendered in the same render, without waiting for a timer tick.
        Assert.Contains("The final paragraph.", cut.Find("[data-slot='markdown']").TextContent);
        Assert.False(cut.Instance.IsTimerActive);
        Assert.Equal("# One\n\nThe final paragraph.", cut.Instance.RenderedContent);
    }

    [Fact]
    public void Markdown_DisposesTheStreamingTimer()
    {
        var cut = RenderMarkdown(parameters => parameters
            .Add(p => p.Content, "streaming")
            .Add(p => p.Streaming, true)
            .Add(p => p.StreamingIntervalMs, 10));

        Assert.True(cut.Instance.IsTimerActive);

        cut.Instance.Dispose();

        Assert.False(cut.Instance.IsTimerActive);
        Assert.Equal("streaming", cut.Instance.RenderedContent);
    }

    [Fact]
    public void Markdown_RerendersWhenOnlyTheOptionsChange()
    {
        var cut = RenderMarkdown(parameters => parameters
            .Add(p => p.Content, "<b>bold</b>")
            .Add(p => p.AllowHtml, false));

        Assert.Empty(cut.FindAll("b"));

        cut.Render(parameters => parameters
            .Add(p => p.Content, "<b>bold</b>")
            .Add(p => p.AllowHtml, true));

        Assert.Equal("bold", cut.Find("b").TextContent);
    }

    [Fact]
    public void Markdown_ToHtmlRendersTheDocumentWithoutAComponent()
    {
        var html = Markdown.ToHtml(
            """
            # Title

            | a | b |
            | - | - |
            | 1 | 2 |

            [docs](https://example.com)

            ```cs
            var x = 1 < 2;
            ```
            """);

        Assert.Contains("<h1>Title</h1>", html);
        Assert.Contains("data-slot=\"markdown-table\"", html);
        Assert.Contains("rel=\"noopener\"", html);
        Assert.Contains("data-slot=\"markdown-code\"", html);
        Assert.Contains("data-slot=\"markdown-pre\"", html);
        Assert.Contains("&lt; 2", html);
    }

    [Fact]
    public void Markdown_ToHtmlReturnsAnEmptyStringForEmptyInput()
    {
        Assert.Equal(string.Empty, Markdown.ToHtml(null));
        Assert.Equal(string.Empty, Markdown.ToHtml(string.Empty));
        Assert.Equal(string.Empty, Markdown.ToHtml("   "));
    }

    [Fact]
    public void Markdown_ToHtmlHonoursTheOptionsRecord()
    {
        var trusted = Markdown.ToHtml("<b>bold</b>", new MarkdownOptions(AllowHtml: true));

        Assert.Contains("<b>bold</b>", trusted);
        Assert.Equal(string.Empty, Markdown.ToHtml("", new MarkdownOptions()));
    }
}

