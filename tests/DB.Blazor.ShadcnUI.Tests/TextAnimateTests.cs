using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="TextAnimate"/> contract: the word/character split, the per-segment CSS
/// variables, the typing state machine and its cursor, the rotate/morph cycle, the host tag, the
/// accessible name and the Magic UI keyframes.
/// </summary>
public class TextAnimateTests : BunitContext
{
    public TextAnimateTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<TextAnimate> RenderText(
        Action<ComponentParameterCollectionBuilder<TextAnimate>>? configure = null)
    {
        return Render<TextAnimate>(parameters => configure?.Invoke(parameters));
    }

    [Fact]
    public void TextAnimate_ByWordSplitsWordsAndWhitespace()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "Hello brave world")
            .Add(text => text.Mode, TextAnimateMode.ByWord));

        var segments = cut.FindAll("[data-slot='text-animate-segment']");
        Assert.Equal(5, segments.Count);
        Assert.Equal("Hello", segments[0].TextContent);
        Assert.Equal(" ", segments[1].TextContent);
        Assert.Equal("world", segments[4].TextContent);
        Assert.Equal("Hello brave world", string.Concat(segments.Select(segment => segment.TextContent)));
    }

    [Fact]
    public void TextAnimate_PerCharacterSplitsGraphemes()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "A👋B")
            .Add(text => text.Mode, TextAnimateMode.PerCharacter));

        Assert.Equal(3, cut.FindAll("[data-slot='text-animate-segment']").Count);
        Assert.Equal(3, cut.Instance.Segments.Count);
        Assert.Equal("👋", cut.Instance.Segments[1]);
    }

    [Fact]
    public void TextAnimate_SegmentsCarryDelayAndDuration()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "one two three")
            .Add(text => text.Mode, TextAnimateMode.PerCharacter)
            .Add(text => text.Duration, 500)
            .Add(text => text.Delay, 100)
            .Add(text => text.Stagger, 50));

        var segments = cut.FindAll("[data-slot='text-animate-segment']");
        Assert.Contains("--cn-text-delay: 100ms", segments[0].GetAttribute("style"));
        Assert.Contains("--cn-text-delay: 150ms", segments[1].GetAttribute("style"));
        Assert.Contains("--cn-text-duration: 500ms", segments[0].GetAttribute("style"));
    }

    [Fact]
    public void TextAnimate_DefaultStaggerIsDurationOverSegments()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "a b")
            .Add(text => text.Mode, TextAnimateMode.ByWord));

        var segments = cut.FindAll("[data-slot='text-animate-segment']");
        Assert.Equal(3, segments.Count);
        Assert.Contains("--cn-text-delay: 100ms", segments[1].GetAttribute("style"));
    }

    [Fact]
    public void TextAnimate_TypingStartsEmptyWithACursor()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "Hi")
            .Add(text => text.Mode, TextAnimateMode.Typing)
            .Add(text => text.Duration, 60_000)
            .Add(text => text.AriaLabel, "Greeting"));

        Assert.Equal(string.Empty, cut.Instance.DisplayText);
        Assert.Equal(string.Empty, cut.Find("[data-slot='text-animate-typed']").TextContent);
        Assert.Equal("|", cut.Find("[data-slot='text-animate-cursor']").TextContent);
        Assert.Equal("Greeting", cut.Find("[data-slot='text-animate']").GetAttribute("aria-label"));
        Assert.Equal("typing", cut.Find("[data-slot='text-animate']").GetAttribute("data-mode"));
    }

    [Fact]
    public async Task TextAnimate_TypingAdvanceRevealsOneGrapheme()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "Hi")
            .Add(text => text.Mode, TextAnimateMode.Typing)
            .Add(text => text.Duration, 60_000));

        Assert.True(await cut.InvokeAsync(() => cut.Instance.Advance()));
        Assert.Equal("H", cut.Instance.DisplayText);
        Assert.Equal("H", cut.Find("[data-slot='text-animate-typed']").TextContent);

        Assert.True(await cut.InvokeAsync(() => cut.Instance.Advance()));
        Assert.Equal("Hi", cut.Instance.DisplayText);
    }

    [Fact]
    public async Task TextAnimate_TypingCompletesAndHidesTheCursor()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "Hi")
            .Add(text => text.Mode, TextAnimateMode.Typing)
            .Add(text => text.Duration, 60_000));

        await cut.InvokeAsync(() =>
        {
            while (cut.Instance.Advance())
            {
            }
        });

        Assert.True(cut.Instance.IsComplete);
        Assert.Empty(cut.FindAll("[data-slot='text-animate-cursor']"));
        Assert.Equal("Hi", cut.Instance.DisplayText);
    }

    [Fact]
    public async Task TextAnimate_TypingLoopsThroughEveryWord()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Items, ["A", "B"])
            .Add(text => text.Mode, TextAnimateMode.Typing)
            .Add(text => text.Loop, true)
            .Add(text => text.Duration, 60_000));

        await cut.InvokeAsync(() =>
        {
            for (var step = 0; step < 6; step++)
            {
                cut.Instance.Advance();
            }
        });

        Assert.Equal("B", cut.Instance.DisplayText);
        Assert.Equal(1, cut.Instance.CurrentIndex);

        await cut.InvokeAsync(() =>
        {
            for (var step = 0; step < 3; step++)
            {
                cut.Instance.Advance();
            }
        });

        Assert.Equal("A", cut.Instance.DisplayText);
        Assert.Equal(0, cut.Instance.CurrentIndex);
    }

    [Fact]
    public void TextAnimate_TypingAriaLabelIsTheCompleteText()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "Hello World")
            .Add(text => text.Mode, TextAnimateMode.Typing)
            .Add(text => text.Duration, 60_000));

        Assert.Equal("Hello World", cut.Find("[data-slot='text-animate']").GetAttribute("aria-label"));
        Assert.Equal("true", cut.Find("[data-slot='text-animate-typed']").GetAttribute("aria-hidden"));
    }

    [Fact]
    public async Task TextAnimate_RotateRendersTheFirstItemAndCycles()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Items, ["Word", "Rotate"])
            .Add(text => text.Mode, TextAnimateMode.Rotate)
            .Add(text => text.Duration, 60_000));

        Assert.Equal("Word", cut.Find("[data-slot='text-animate-item']").TextContent);
        Assert.Equal("Word", cut.Find("[data-slot='text-animate']").GetAttribute("aria-label"));

        Assert.True(await cut.InvokeAsync(() => cut.Instance.Next()));
        Assert.Equal("Rotate", cut.Find("[data-slot='text-animate-item']").TextContent);
        Assert.Equal("Rotate", cut.Find("[data-slot='text-animate']").GetAttribute("aria-label"));
        Assert.Equal("rotate", cut.Find("[data-slot='text-animate']").GetAttribute("data-mode"));
    }

    [Fact]
    public async Task TextAnimate_RotateStopsAtTheLastWordWithoutLoop()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Items, ["One", "Two"])
            .Add(text => text.Mode, TextAnimateMode.Rotate)
            .Add(text => text.Duration, 60_000));

        Assert.True(await cut.InvokeAsync(() => cut.Instance.Next()));
        Assert.False(await cut.InvokeAsync(() => cut.Instance.Next()));
        Assert.True(cut.Instance.IsComplete);
        Assert.Equal("Two", cut.Instance.CurrentItem);
    }

    [Fact]
    public void TextAnimate_MorphRendersTheCurrentItem()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Items, ["Design", "Ship"])
            .Add(text => text.Mode, TextAnimateMode.Morph)
            .Add(text => text.Duration, 60_000));

        Assert.Equal("morph", cut.Find("[data-slot='text-animate']").GetAttribute("data-mode"));
        Assert.Equal("Design", cut.Find("[data-slot='text-animate-item']").TextContent);
        Assert.Contains("cn-text-morph-in", cut.Markup);
    }

    [Theory]
    [InlineData("h1", "H1")]
    [InlineData("h2", "H2")]
    [InlineData("span", "SPAN")]
    [InlineData("blink", "P")]
    public void TextAnimate_AsRendersTheRequestedTag(string tag, string expected)
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "Title")
            .Add(text => text.As, tag));

        Assert.Equal(expected, cut.Find("[data-slot='text-animate']").TagName);
    }

    [Fact]
    public void TextAnimate_UsesTheExplicitAriaLabel()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "Hello")
            .Add(text => text.AriaLabel, "Greeting"));

        Assert.Equal("Greeting", cut.Find("[data-slot='text-animate']").GetAttribute("aria-label"));
    }

    [Fact]
    public void TextAnimate_OnceAndLoopDriveTheStylesheet()
    {
        var loop = RenderText(parameters => parameters
            .Add(text => text.Text, "a b")
            .Add(text => text.Loop, true)
            .Add(text => text.Once, false));

        Assert.Equal("true", loop.Find("[data-slot='text-animate']").GetAttribute("data-loop"));
        Assert.Equal("false", loop.Find("[data-slot='text-animate']").GetAttribute("data-once"));
        Assert.Contains("animation-iteration-count:infinite", loop.Markup);
        Assert.Contains("prefers-reduced-motion", loop.Markup);

        var once = RenderText(parameters => parameters
            .Add(text => text.Text, "a b")
            .Add(text => text.Loop, true)
            .Add(text => text.Once, true));

        Assert.Equal("true", once.Find("[data-slot='text-animate']").GetAttribute("data-once"));
    }

    [Theory]
    [InlineData(TextAnimateVariant.FadeIn, "fade-in", "cn-text-fade-in")]
    [InlineData(TextAnimateVariant.BlurInUp, "blur-in-up", "cn-text-blur-in-up")]
    [InlineData(TextAnimateVariant.SlideRight, "slide-right", "cn-text-slide-right")]
    [InlineData(TextAnimateVariant.ScaleDown, "scale-down", "cn-text-scale-down")]
    public void TextAnimate_MapsTheAnimationKeyframes(
        TextAnimateVariant animation,
        string name,
        string keyframes)
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "Hello")
            .Add(text => text.Animation, animation));

        Assert.Equal(name, cut.Find("[data-slot='text-animate']").GetAttribute("data-animation"));
        Assert.Contains(keyframes, cut.Markup);
    }

    [Fact]
    public void TextAnimate_UsesTheCustomCursorCharacter()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "Hi")
            .Add(text => text.Mode, TextAnimateMode.Typing)
            .Add(text => text.Duration, 60_000)
            .Add(text => text.CursorCharacter, "_"));

        Assert.Equal("_", cut.Find("[data-slot='text-animate-cursor']").TextContent);
    }

    [Fact]
    public void TextAnimate_MergesClassStyleAndExtraAttributes()
    {
        var cut = RenderText(parameters => parameters
            .Add(text => text.Text, "Hello")
            .Add(text => text.Class, "custom-text")
            .Add(text => text.Style, "color: red")
            .AddUnmatched("data-testid", "text-root"));

        var root = cut.Find("[data-slot='text-animate']");
        Assert.Contains("custom-text", root.GetAttribute("class"));
        Assert.Equal("color: red", root.GetAttribute("style"));
        Assert.Equal("text-root", root.GetAttribute("data-testid"));
    }

    [Fact]
    public void TextAnimate_DocsPageCompilesAndRenders()
    {
        var cut = Render<P2TextAnimateDocs>(parameters => parameters.Add(docs => docs.Slug, "text-animate"));

        Assert.Equal("Text Animate", cut.Find("h1").TextContent.Trim());
        Assert.True(cut.FindAll("[data-slot='text-animate']").Count >= 5);
        Assert.Contains("Blur in by character", cut.Markup);
    }
}
