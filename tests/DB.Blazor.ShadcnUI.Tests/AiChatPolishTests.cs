using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the polish of the built-in <see cref="AiChat"/> thread renderer: Markdown text parts with the
/// plain opt-out, attachment preview links (an image thumbnail for an image), per-name tool body
/// templates with the catch-all fallback, and a reasoning part whose own status decides the stream
/// instead of the message status. Also pins the thread-safety contract of
/// <see cref="ShadcnChatRuntime"/>: a transport callback may add or replace messages from any thread
/// while a reader enumerates a snapshot. No network client is involved.
/// </summary>
public class AiChatPolishTests : BunitContext
{
    public AiChatPolishTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void AiChat_RendersTextPartsAsMarkdownByDefault()
    {
        var runtime = new TestChatRuntime();
        runtime.Add(AiChatMessage.Create(
            AiChatRole.Assistant,
            [new AiTextPart("**bold** answer")],
            "assistant-1"));

        var cut = Render<AiChat>(parameters => parameters.Add(chat => chat.Runtime, runtime));

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='markdown']")));
        Assert.Contains("<strong>bold</strong>", cut.Markup);
        Assert.DoesNotContain("whitespace-pre-wrap", cut.Markup);
    }

    [Fact]
    public void AiChat_StreamingTextPartStreamsTheMarkdown()
    {
        var runtime = new TestChatRuntime();
        runtime.Add(AiChatMessage.Create(
            AiChatRole.Assistant,
            [new AiTextPart("partial **answ", Streaming: true)],
            "assistant-1"));

        var cut = Render<AiChat>(parameters => parameters.Add(chat => chat.Runtime, runtime));

        cut.WaitForAssertion(() => Assert.Equal(
            "true",
            cut.Find("[data-slot='markdown']").GetAttribute("data-streaming")));
    }

    [Fact]
    public void AiChat_UseMarkdownFalseKeepsThePlainPreWrappedPath()
    {
        var runtime = new TestChatRuntime();
        runtime.Add(AiChatMessage.Create(
            AiChatRole.Assistant,
            [new AiTextPart("**bold** answer")],
            "assistant-1"));

        var cut = Render<AiChat>(parameters => parameters
            .Add(chat => chat.Runtime, runtime)
            .Add(chat => chat.UseMarkdown, false));

        cut.WaitForAssertion(() => Assert.Contains(
            "**bold** answer",
            cut.Find("[data-slot='bubble-content']").TextContent));

        Assert.Empty(cut.FindAll("[data-slot='markdown']"));
        Assert.DoesNotContain("<strong>", cut.Markup);
        Assert.Contains("whitespace-pre-wrap", cut.Markup);
    }

    [Fact]
    public void AiChat_AttachmentUrlsBecomePreviewLinks()
    {
        var runtime = new TestChatRuntime();
        runtime.Add(AiChatMessage.Create(
            AiChatRole.User,
            [new AiTextPart("Look at these")],
            "user-1",
            attachments:
            [
                new AiChatAttachment("report.pdf", "application/pdf", "blob:report", 1024),
                new AiChatAttachment("chart.png", "image/png", "data:image/png;base64,AAAA"),
                new AiChatAttachment("diagram.webp", "application/octet-stream", "blob:diagram"),
                new AiChatAttachment("notes.txt", "text/plain", string.Empty),
            ]));

        var cut = Render<AiChat>(parameters => parameters.Add(chat => chat.Runtime, runtime));

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("[data-slot='attachment-link']").Count));

        var links = cut.FindAll("[data-slot='attachment-link']");

        // The non-image URL is a plain link that opens in a new tab.
        Assert.Equal("blob:report", links[0].GetAttribute("href"));
        Assert.Equal("_blank", links[0].GetAttribute("target"));
        Assert.Equal("noopener noreferrer", links[0].GetAttribute("rel"));

        // The image URL is a link with an <img> preview; the extension covers a generic MIME type.
        Assert.Equal("data:image/png;base64,AAAA", links[1].GetAttribute("href"));
        Assert.Equal("blob:diagram", links[2].GetAttribute("href"));

        var images = cut.FindAll("[data-slot='attachment-link'] img");
        Assert.Equal(2, images.Count);
        Assert.Equal(
            new[] { "data:image/png;base64,AAAA", "blob:diagram" },
            images.Select(image => image.GetAttribute("src")));
        Assert.Equal("chart.png", images[0].GetAttribute("alt"));

        // Every attachment keeps its title; the metadata-only one has no link to nowhere.
        Assert.Equal(4, cut.FindAll("[data-slot='attachment-title']").Count);
        Assert.Contains("notes.txt", cut.Markup);
    }

    [Fact]
    public void AiChat_ToolTemplatesWinByNameThenFallBackToTheCatchAll()
    {
        var runtime = new TestChatRuntime();
        runtime.Add(AiChatMessage.Create(
            AiChatRole.Assistant,
            [
                new AiToolPart(new AiToolCall("show_chart", Status: AiPartStatus.Error, Error: "no data")),
                new AiToolPart(new AiToolCall("run_command", Status: AiPartStatus.Error, Error: "denied")),
            ],
            "assistant-1"));

        RenderFragment<AiToolCall> perName = call => builder => builder.AddContent(0, $"chart-card:{call.Name}");
        RenderFragment<AiToolCall> catchAll = call => builder => builder.AddContent(0, $"generic-card:{call.Name}");

        var cut = Render<AiChat>(parameters => parameters
            .Add(chat => chat.Runtime, runtime)
            .Add(chat => chat.ToolTemplates, new Dictionary<string, RenderFragment<AiToolCall>>
            {
                ["show_chart"] = perName,
            })
            .Add(chat => chat.ToolContentTemplate, catchAll));

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='ai-tool']").Count));

        // The named call uses its own card, the other one with a template uses the catch-all.
        Assert.Contains("chart-card:show_chart", cut.Markup);
        Assert.Contains("generic-card:run_command", cut.Markup);
        Assert.DoesNotContain("generic-card:show_chart", cut.Markup);
        Assert.DoesNotContain("chart-card:run_command", cut.Markup);

        // Without either template the default input/output/error body still renders.
        var defaultRuntime = new TestChatRuntime();
        defaultRuntime.Add(AiChatMessage.Create(
            AiChatRole.Assistant,
            [
                new AiToolPart(new AiToolCall(
                    "read_file",
                    Status: AiPartStatus.Error,
                    Input: "cat notes.txt",
                    Error: "missing")),
            ],
            "assistant-2"));

        var fallback = Render<AiChat>(parameters => parameters
            .Add(chat => chat.Runtime, defaultRuntime)
            .Add(chat => chat.ToolTemplates, new Dictionary<string, RenderFragment<AiToolCall>>
            {
                ["show_chart"] = perName,
            }));

        Assert.Contains("cat notes.txt", fallback.Find("[data-slot='ai-tool-input']").TextContent);
        Assert.Contains("missing", fallback.Find("[data-slot='ai-tool-error']").TextContent);
    }

    [Fact]
    public void AiReasoningPart_DefaultsToSuccessAndKeepsThePositionalConstructor()
    {
        var bare = new AiReasoningPart("thinking");

        Assert.Equal(AiPartStatus.Success, bare.Status);
        Assert.Null(bare.Duration);

        // The pre-existing two-argument constructor still means (text, duration).
        var timed = new AiReasoningPart("thinking", TimeSpan.FromSeconds(4));

        Assert.Equal(TimeSpan.FromSeconds(4), timed.Duration);
        Assert.Equal(AiPartStatus.Success, timed.Status);

        var live = timed with { Status = AiPartStatus.Running };

        Assert.Equal(AiPartStatus.Running, live.Status);
        Assert.Equal("thinking", live.Text);
    }

    [Fact]
    public void AiChat_ReasoningPartStatusDrivesStreamingInsteadOfTheMessageStatus()
    {
        var streamingRuntime = new TestChatRuntime();
        streamingRuntime.Add(AiChatMessage.Create(
            AiChatRole.Assistant,
            [new AiReasoningPart("Still thinking", Status: AiPartStatus.Running)],
            "live"));

        var live = Render<AiChat>(parameters => parameters.Add(chat => chat.Runtime, streamingRuntime));

        live.WaitForAssertion(() => Assert.Equal(
            "running",
            live.Find("[data-slot='ai-reasoning']").GetAttribute("data-status")));
        Assert.Equal("true", live.Find("[data-slot='ai-reasoning']").GetAttribute("data-streaming"));

        // A finished part stays finished even while the message around it is still running.
        var finishedRuntime = new TestChatRuntime();
        finishedRuntime.Add(AiChatMessage.Create(
            AiChatRole.Assistant,
            [new AiReasoningPart("Thought it through.")],
            "done",
            AiPartStatus.Running));

        var finished = Render<AiChat>(parameters => parameters.Add(chat => chat.Runtime, finishedRuntime));

        finished.WaitForAssertion(() => Assert.Equal(
            "success",
            finished.Find("[data-slot='ai-reasoning']").GetAttribute("data-status")));
        Assert.Null(finished.Find("[data-slot='ai-reasoning']").GetAttribute("data-streaming"));
    }

    [Fact]
    public void Runtime_KeepsTheReplaceSemanticsAndTheRunningFlag()
    {
        var runtime = new TestChatRuntime();
        var changes = 0;
        runtime.Changed += () => changes++;

        runtime.Add(AiChatMessage.Create(AiChatRole.User, [new AiTextPart("One")], "a"));
        runtime.Add(AiChatMessage.Create(AiChatRole.Assistant, [new AiTextPart("Two")], "b"));
        runtime.Add(AiChatMessage.Create(AiChatRole.User, [new AiTextPart("Three")], "c"));

        runtime.Replace(runtime.Messages[1] with { Parts = [new AiTextPart("Two, done")] });

        // The id and the position survive the streamed token.
        Assert.Equal(new[] { "a", "b", "c" }, runtime.Messages.Select(message => message.Id));
        Assert.Equal("Two, done", Assert.IsType<AiTextPart>(runtime.Messages[1].Parts[0]).Text);

        // A repeated state is not a change: the second SetRunning(true) must not re-render.
        runtime.SetBusy(true);
        runtime.SetBusy(true);

        Assert.True(runtime.IsRunning);
        Assert.Equal(5, changes);
    }

    [Fact]
    public void Runtime_ConcurrentAddAndReplaceKeepAConsistentSnapshot()
    {
        var runtime = new TestChatRuntime();
        var changes = 0;
        runtime.Changed += () =>
        {
            Interlocked.Increment(ref changes);
            // A subscriber may read the thread from the transport thread: the snapshot must not
            // be the live list a concurrent AddMessage is mutating.
            _ = runtime.Messages.Count;
        };

        var streamed = AiChatMessage.Create(AiChatRole.Assistant, [new AiTextPart("0")], "streamed");
        runtime.Add(streamed);

        Parallel.For(0, 200, index =>
        {
            if (index % 2 == 0)
            {
                runtime.Add(AiChatMessage.Create(
                    AiChatRole.User,
                    [new AiTextPart($"turn-{index}")],
                    $"turn-{index}"));
            }
            else
            {
                runtime.Replace(streamed with { Parts = [new AiTextPart($"token-{index}")] });
            }
        });

        // 1 streamed message + 100 appends; every replace landed on the same row.
        Assert.Equal(101, runtime.Messages.Count);
        Assert.Equal(101, runtime.Messages.Select(message => message.Id).Distinct().Count());
        Assert.Equal(1, runtime.Messages.Count(message => message.Id == "streamed"));
        Assert.Equal("streamed", runtime.Messages[0].Id);
        Assert.Equal(201, Volatile.Read(ref changes));

        // A snapshot read before a mutation does not change under the reader.
        var snapshot = runtime.Messages;
        runtime.Add(AiChatMessage.Create(AiChatRole.User, [new AiTextPart("late")], "late"));

        Assert.Equal(101, snapshot.Count);
        Assert.Equal(102, runtime.Messages.Count);
        Assert.DoesNotContain("late", snapshot.Select(message => message.Id));
    }

    /// <summary>
    /// The runtime a SignalR or SSE host would write: the protected mutators are exposed so a test can
    /// play the transport side, including from the thread pool.
    /// </summary>
    private sealed class TestChatRuntime : ShadcnChatRuntime
    {
        public void Add(AiChatMessage message) => AddMessage(message);

        public void Replace(AiChatMessage message) => ReplaceMessage(message);

        public void SetBusy(bool running) => SetRunning(running);

        protected override Task SubmitCoreAsync(
            string text,
            IReadOnlyList<AiChatAttachment>? attachments,
            CancellationToken cancellationToken) => Task.CompletedTask;

        protected override Task CancelCoreAsync() => Task.CompletedTask;

        protected override Task RetryCoreAsync(string messageId) => Task.CompletedTask;
    }
}
