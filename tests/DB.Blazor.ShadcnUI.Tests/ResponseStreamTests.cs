using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins prompt-kit's <c>ResponseStream</c> contract: the reveal pace, the restart/append rules, the
/// cursor, the three modes, the Markdown option and the completion callback. The reveal is driven
/// explicitly through <see cref="ResponseStream.AdvanceAsync"/> so the tests never race the timer.
/// </summary>
public class ResponseStreamTests : BunitContext
{
    private IRenderedComponent<ResponseStream> RenderStream(
        Action<ComponentParameterCollectionBuilder<ResponseStream>>? configure = null,
        string? content = "Hello world",
        int speed = 1)
    {
        return Render<ResponseStream>(parameters =>
        {
            parameters.Add(stream => stream.Content, content);
            parameters.Add(stream => stream.Speed, speed);
            configure?.Invoke(parameters);
        });
    }

    private static string Visible(IRenderedComponent<ResponseStream> cut) =>
        cut.Find("[data-slot='response-stream-text']").TextContent.Trim();

    [Fact]
    public void ResponseStream_NonStreamingShowsTheWholeValueAndCompletes()
    {
        var completions = 0;
        var cut = RenderStream(parameters => parameters
            .Add(stream => stream.Streaming, false)
            .Add(stream => stream.Completed, () => completions++));

        Assert.Equal("Hello world", Visible(cut));
        Assert.True(cut.Instance.IsComplete);
        Assert.False(cut.Instance.IsStreaming);
        Assert.Equal("true", cut.Find("[data-slot='response-stream']").GetAttribute("data-complete"));
        cut.WaitForAssertion(() => Assert.Equal(1, completions));
    }

    [Fact]
    public void ResponseStream_StreamingStartsEmptyAndShowsTheCursor()
    {
        var cut = RenderStream(parameters => parameters.Add(stream => stream.Streaming, true));

        Assert.Equal(string.Empty, Visible(cut));
        Assert.Equal(0, cut.Instance.RevealedCharacters);
        Assert.True(cut.Instance.IsStreaming);
        Assert.NotNull(cut.Find("[data-slot='response-stream-cursor']"));
        Assert.Equal("true", cut.Find("[data-slot='response-stream']").GetAttribute("data-streaming"));
    }

    [Fact]
    public async Task ResponseStream_AdvanceRevealsTheNextCharacter()
    {
        var cut = RenderStream(parameters => parameters.Add(stream => stream.Streaming, true));

        await cut.Instance.AdvanceAsync();

        Assert.Equal(1, cut.Instance.RevealedCharacters);
        Assert.Equal("H", Visible(cut));
        Assert.True(cut.Instance.IsStreaming);
    }

    [Fact]
    public async Task ResponseStream_ReachesTheEndAndRaisesCompletedOnce()
    {
        var completions = 0;
        var cut = RenderStream(parameters => parameters
            .Add(stream => stream.Streaming, true)
            .Add(stream => stream.CharsPerTick, 64)
            .Add(stream => stream.Completed, () => completions++));

        Assert.True(await cut.Instance.AdvanceAsync());
        Assert.Equal("Hello world", Visible(cut));
        Assert.True(cut.Instance.IsComplete);
        Assert.False(cut.Instance.IsStreaming);
        Assert.Empty(cut.FindAll("[data-slot='response-stream-cursor']"));

        await cut.Instance.AdvanceAsync();
        Assert.Equal(1, completions);
    }

    [Fact]
    public void ResponseStream_CharsPerTickOverridesTheSpeedChunk()
    {
        var cut = RenderStream(
            speed: 100,
            configure: parameters => parameters.Add(stream => stream.CharsPerTick, 4));

        Assert.Equal(4, cut.Instance.EffectiveCharsPerTick);
    }

    [Fact]
    public void ResponseStream_SpeedDerivesThePromptKitChunk()
    {
        var slow = RenderStream(speed: 1);
        var normal = RenderStream(speed: 20);
        var fast = RenderStream(speed: 100);

        Assert.Equal(1, slow.Instance.EffectiveCharsPerTick);
        Assert.Equal(1, normal.Instance.EffectiveCharsPerTick);
        Assert.Equal(8, fast.Instance.EffectiveCharsPerTick);

        Assert.Equal(100, slow.Instance.IntervalMilliseconds);
        Assert.Equal(22, normal.Instance.IntervalMilliseconds);
        Assert.Equal(10, fast.Instance.IntervalMilliseconds);
    }

    [Fact]
    public void ResponseStream_SpeedIsClampedToTheScale()
    {
        var low = RenderStream(speed: -20);
        var high = RenderStream(speed: 900);

        Assert.Equal(100, low.Instance.IntervalMilliseconds);
        Assert.Equal(8, high.Instance.EffectiveCharsPerTick);
        Assert.Equal(10, high.Instance.IntervalMilliseconds);
    }

    [Fact]
    public async Task ResponseStream_AChangedContentRestartsTheReveal()
    {
        var cut = RenderStream(
            content: "Hello",
            configure: parameters => parameters
                .Add(stream => stream.Streaming, true)
                .Add(stream => stream.CharsPerTick, 2));

        await cut.Instance.AdvanceAsync();
        Assert.Equal(2, cut.Instance.RevealedCharacters);

        cut.Render(parameters => parameters
            .Add(stream => stream.Streaming, true)
            .Add(stream => stream.Content, "World")
            .Add(stream => stream.CharsPerTick, 2));

        Assert.Equal(0, cut.Instance.RevealedCharacters);
        Assert.Equal(string.Empty, Visible(cut));
    }

    [Fact]
    public async Task ResponseStream_AnAppendedContentContinuesTheReveal()
    {
        var cut = RenderStream(
            content: "He",
            configure: parameters => parameters
                .Add(stream => stream.Streaming, true)
                .Add(stream => stream.CharsPerTick, 2));

        await cut.Instance.AdvanceAsync();

        cut.Render(parameters => parameters
            .Add(stream => stream.Streaming, true)
            .Add(stream => stream.Content, "Hello")
            .Add(stream => stream.CharsPerTick, 2));

        Assert.Equal(2, cut.Instance.RevealedCharacters);
        Assert.Equal("He", Visible(cut));
        Assert.True(cut.Instance.IsStreaming);
    }

    [Fact]
    public void ResponseStream_CursorHonoursShowCursorAndCompletion()
    {
        var hidden = RenderStream(parameters => parameters
            .Add(stream => stream.Streaming, true)
            .Add(stream => stream.ShowCursor, false));
        Assert.Empty(hidden.FindAll("[data-slot='response-stream-cursor']"));

        var done = RenderStream(parameters => parameters.Add(stream => stream.Streaming, false));
        Assert.Empty(done.FindAll("[data-slot='response-stream-cursor']"));
    }

    [Fact]
    public async Task ResponseStream_FadeModeWrapsTheWords()
    {
        var cut = RenderStream(parameters => parameters
            .Add(stream => stream.Streaming, true)
            .Add(stream => stream.Mode, StreamMode.Fade)
            .Add(stream => stream.CharsPerTick, 64));

        await cut.Instance.AdvanceAsync();

        Assert.Contains("cn-response-stream-fade", cut.Find("[data-slot='response-stream']").ClassName);
        Assert.Equal("fade", cut.Find("[data-slot='response-stream']").GetAttribute("data-mode"));
        var segments = cut.FindAll(".cn-response-stream-segment");
        Assert.Equal(3, segments.Count);
        Assert.Contains("animation-delay", segments[^1].GetAttribute("style"));
    }

    [Fact]
    public async Task ResponseStream_SlideModeUsesTheSlideClass()
    {
        var cut = RenderStream(parameters => parameters
            .Add(stream => stream.Streaming, true)
            .Add(stream => stream.Mode, StreamMode.Slide)
            .Add(stream => stream.CharsPerTick, 64));

        await cut.Instance.AdvanceAsync();

        Assert.Contains("cn-response-stream-slide", cut.Find("[data-slot='response-stream']").ClassName);
        Assert.Equal("slide", cut.Find("[data-slot='response-stream']").GetAttribute("data-mode"));
        Assert.NotEmpty(cut.FindAll(".cn-response-stream-segment"));
    }

    [Fact]
    public void ResponseStream_TypingModeRendersPlainText()
    {
        var cut = RenderStream(parameters => parameters.Add(stream => stream.Streaming, false));

        Assert.NotNull(cut.Find("[data-slot='response-stream-typing']"));
        Assert.Empty(cut.FindAll(".cn-response-stream-segment"));
        Assert.Equal("typing", cut.Find("[data-slot='response-stream']").GetAttribute("data-mode"));
    }

    [Fact]
    public void ResponseStream_MarkdownOptionRendersThroughTheMarkdownComponent()
    {
        var cut = RenderStream(
            content: "**bold**",
            configure: parameters => parameters
                .Add(stream => stream.Streaming, false)
                .Add(stream => stream.Markdown, true));

        Assert.NotNull(cut.Find("[data-slot='markdown']"));
        Assert.Contains("<strong>bold</strong>", cut.Markup);
        Assert.Empty(cut.FindAll("[data-slot='response-stream-typing']"));
    }

    [Fact]
    public void ResponseStream_AppliesAriaLiveAndBusy()
    {
        var streaming = RenderStream(parameters => parameters
            .Add(stream => stream.Streaming, true)
            .Add(stream => stream.AriaLive, "assertive")
            .Add(stream => stream.AriaLabel, "Assistant answer"));

        var live = streaming.Find("[data-slot='response-stream-text']");
        Assert.Equal("assertive", live.GetAttribute("aria-live"));
        Assert.Equal("true", live.GetAttribute("aria-busy"));
        Assert.Equal("Assistant answer", live.GetAttribute("aria-label"));

        var done = RenderStream(parameters => parameters.Add(stream => stream.Streaming, false));
        Assert.Equal("false", done.Find("[data-slot='response-stream-text']").GetAttribute("aria-busy"));
    }

    [Fact]
    public void ResponseStream_NullContentIsAnEmptyCompletedValue()
    {
        var completions = 0;
        var cut = RenderStream(
            content: null,
            configure: parameters => parameters
                .Add(stream => stream.Streaming, false)
                .Add(stream => stream.Completed, () => completions++));

        Assert.Equal(0, cut.Instance.RevealedCharacters);
        Assert.True(cut.Instance.IsComplete);
        Assert.Empty(cut.FindAll("[data-slot='response-stream-cursor']"));
        cut.WaitForAssertion(() => Assert.Equal(0, completions));
    }

    [Fact]
    public void ResponseStream_DisposeStopsTheTimer()
    {
        var cut = RenderStream(parameters => parameters.Add(stream => stream.Streaming, true));
        var instance = cut.Instance;

        Assert.True(instance.IsTimerActive);
        instance.Dispose();
        Assert.False(instance.IsTimerActive);
    }
}
