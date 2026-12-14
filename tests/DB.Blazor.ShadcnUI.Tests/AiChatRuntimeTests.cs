using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the transport-agnostic chat runtime: the way <see cref="ShadcnChatRuntime"/> owns the message
/// list, raises <see cref="IShadcnChatRuntime.Changed"/> on every mutation and forwards the three
/// commands to the transport, plus the <see cref="AiChat"/> integration that renders
/// <see cref="AiChat.RuntimeContent"/> and re-renders on the event. No network client is involved:
/// <see cref="ProbeRuntime"/> is what a SignalR or SSE host would write.
/// </summary>
public class AiChatRuntimeTests : BunitContext
{
    public AiChatRuntimeTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    /// <summary>The test's cancellation token, as the xUnit1051 analyzer requires.</summary>
    private static CancellationToken Token => Xunit.TestContext.Current.CancellationToken;

    [Fact]
    public void BaseRuntime_RaisesChangedForAddReplaceAndRunning()
    {
        var runtime = new ProbeRuntime();
        var changes = 0;
        runtime.Changed += () => changes++;

        Assert.Empty(runtime.Messages);
        Assert.False(runtime.IsRunning);
        Assert.Equal(0, changes);

        var message = AiChatMessage.Create(AiChatRole.User, [new AiTextPart("Hello")], "turn-1");
        runtime.Add(message);

        Assert.Equal(1, changes);
        Assert.Same(message, Assert.Single(runtime.Messages));

        runtime.SetBusy(true);

        Assert.Equal(2, changes);
        Assert.True(runtime.IsRunning);

        // A repeated SetRunning with the same value is not a state change and must not re-render.
        runtime.SetBusy(true);
        Assert.Equal(2, changes);

        runtime.Replace(message with
        {
            Parts = [new AiTextPart("Hello world", Streaming: true)],
            Status = AiPartStatus.Running,
        });

        Assert.Equal(3, changes);
        Assert.Equal(AiPartStatus.Running, Assert.Single(runtime.Messages).Status);

        // Derived state the base does not know about still has a notification path.
        runtime.Notify();
        Assert.Equal(4, changes);
    }

    [Fact]
    public void ReplaceMessage_KeepsTheIdAndThePosition()
    {
        var runtime = new ProbeRuntime();
        runtime.Add(AiChatMessage.Create(AiChatRole.User, [new AiTextPart("One")], "a"));
        runtime.Add(AiChatMessage.Create(AiChatRole.Assistant, [new AiTextPart("Two")], "b"));
        runtime.Add(AiChatMessage.Create(AiChatRole.User, [new AiTextPart("Three")], "c"));

        var streamed = runtime.Messages[1];
        runtime.Replace(streamed with
        {
            Parts = [new AiTextPart("Two, finished")],
            Status = AiPartStatus.Success,
        });

        Assert.Equal(new[] { "a", "b", "c" }, runtime.Messages.Select(message => message.Id));
        Assert.Equal("Two, finished", Assert.IsType<AiTextPart>(runtime.Messages[1].Parts[0]).Text);
        Assert.Equal(streamed.CreatedAt, runtime.Messages[1].CreatedAt);
        Assert.Equal(3, runtime.Messages.Count);
    }

    [Fact]
    public void ReplaceMessage_AppendsAMessageWithAnUnknownId()
    {
        var runtime = new ProbeRuntime();
        runtime.Add(AiChatMessage.Create(AiChatRole.User, [new AiTextPart("One")], "a"));

        runtime.Replace(AiChatMessage.Create(AiChatRole.Assistant, [new AiTextPart("Two")], "b"));

        Assert.Equal(new[] { "a", "b" }, runtime.Messages.Select(message => message.Id));
    }

    [Fact]
    public async Task Commands_AreForwardedToTheTransportCores()
    {
        var runtime = new ProbeRuntime();
        AiChatAttachment[] attachments =
        [
            new("report.pdf", "application/pdf", "blob:report", 1024),
        ];

        await runtime.SubmitAsync("Summarize the report", attachments, Token);

        Assert.Equal("Summarize the report", runtime.LastText);
        Assert.Same(attachments, runtime.LastAttachments);
        Assert.Equal(Token, runtime.LastToken);

        await runtime.SubmitAsync("No files this time", cancellationToken: Token);

        Assert.Equal("No files this time", runtime.LastText);
        Assert.Null(runtime.LastAttachments);

        await runtime.CancelAsync();
        Assert.Equal(1, runtime.Cancels);

        await runtime.RetryAsync("turn-1");
        Assert.Equal("turn-1", runtime.LastRetriedId);
    }

    [Fact]
    public void Commands_RejectMissingArgumentsBeforeTheTransportSeesThem()
    {
        var runtime = new ProbeRuntime();

        Assert.Throws<ArgumentNullException>(() =>
        {
            _ = runtime.SubmitAsync(null!, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        });
        Assert.Throws<ArgumentNullException>(() => { _ = runtime.RetryAsync(null!); });
        Assert.Throws<ArgumentNullException>(() => { _ = AiChatMessage.Create(AiChatRole.User, null!); });

        Assert.Equal(0, runtime.Cancels);
        Assert.Null(runtime.LastText);
    }

    [Fact]
    public async Task AiChat_RendersRuntimeContentWithTheRuntimeAndFollowsChanged()
    {
        var runtime = new ProbeRuntime();
        IShadcnChatRuntime? received = null;

        RenderFragment<IShadcnChatRuntime> content = chat =>
        {
            received = chat;
            var ids = chat.Messages.Count == 0
                ? "-"
                : string.Join(",", chat.Messages.Select(message => message.Id));
            var text = chat.Messages
                .SelectMany(message => message.Parts)
                .OfType<AiTextPart>()
                .Select(part => part.Text)
                .LastOrDefault() ?? "-";

            return builder => builder.AddContent(
                0,
                $"{chat.Messages.Count}|{(chat.IsRunning ? "running" : "idle")}|{ids}|{text}");
        };

        var cut = Render<AiChat>(parameters => parameters
            .Add(chat => chat.Runtime, runtime)
            .Add(chat => chat.RuntimeContent, content)
            .AddChildContent("fallback"));

        Assert.Same(runtime, received);
        Assert.Equal("0|idle|-|-", cut.Find("[data-slot='ai-chat-messages']").TextContent.Trim());
        Assert.DoesNotContain("fallback", cut.Markup);

        var message = AiChatMessage.Create(AiChatRole.User, [new AiTextPart("Hello")], "turn-1");
        await cut.InvokeAsync(() => runtime.Add(message));

        cut.WaitForAssertion(() =>
            Assert.Equal("1|idle|turn-1|Hello", cut.Find("[data-slot='ai-chat-messages']").TextContent.Trim()));

        // A streamed token updates the message in place: same id, same position, new text.
        await cut.InvokeAsync(() => runtime.Replace(message with { Parts = [new AiTextPart("Hello world")] }));

        cut.WaitForAssertion(() =>
            Assert.Equal("1|idle|turn-1|Hello world", cut.Find("[data-slot='ai-chat-messages']").TextContent.Trim()));

        await cut.InvokeAsync(() => runtime.SetBusy(true));

        cut.WaitForAssertion(() =>
            Assert.Equal("1|running|turn-1|Hello world", cut.Find("[data-slot='ai-chat-messages']").TextContent.Trim()));
    }

    [Fact]
    public void AiChat_KeepsTheSlotsWhenThereIsNoRuntime()
    {
        RenderFragment<IShadcnChatRuntime> content =
            chat => builder => builder.AddContent(0, $"runtime:{chat.Messages.Count}");

        var empty = Render<AiChat>(parameters => parameters
            .Add(chat => chat.RuntimeContent, content)
            .Add(chat => chat.EmptyContent, builder => builder.AddContent(0, "empty")));

        Assert.Equal("empty", empty.Find("[data-slot='ai-chat-messages']").TextContent.Trim());

        var block = Render<AiChat>(parameters => parameters
            .Add(chat => chat.RuntimeContent, content)
            .AddChildContent("messages"));

        Assert.Equal("messages", block.Find("[data-slot='ai-chat-messages']").TextContent.Trim());
    }

    [Fact]
    public void AiChat_SubscribesOnceAndDetachesOnDispose()
    {
        var first = new ProbeRuntime();
        var second = new ProbeRuntime();

        var cut = Render<AiChat>(parameters => parameters.Add(chat => chat.Runtime, first));
        Assert.Equal(1, first.SubscriberCount);

        // The same instance on a new parameter set must not subscribe twice.
        cut.Render(parameters => parameters.Add(chat => chat.Runtime, first));
        Assert.Equal(1, first.SubscriberCount);

        // A new runtime moves the subscription instead of keeping both.
        cut.Render(parameters => parameters.Add(chat => chat.Runtime, second));
        Assert.Equal(0, first.SubscriberCount);
        Assert.Equal(1, second.SubscriberCount);

        cut.Instance.Dispose();
        Assert.Equal(0, second.SubscriberCount);

        // A late transport callback after disposal is ignored rather than rendered.
        second.Notify();
        first.Notify();
    }

    /// <summary>
    /// The runtime a SignalR or SSE host would write: it records what the components asked for and
    /// exposes the protected mutators so a test can play the transport side.
    /// </summary>
    private sealed class ProbeRuntime : ShadcnChatRuntime
    {
        public string? LastText { get; private set; }

        public IReadOnlyList<AiChatAttachment>? LastAttachments { get; private set; }

        public CancellationToken LastToken { get; private set; }

        public int Cancels { get; private set; }

        public string? LastRetriedId { get; private set; }

        public void Add(AiChatMessage message) => AddMessage(message);

        public void Replace(AiChatMessage message) => ReplaceMessage(message);

        public void SetBusy(bool running) => SetRunning(running);

        public void Notify() => RaiseChanged();

        protected override Task SubmitCoreAsync(
            string text,
            IReadOnlyList<AiChatAttachment>? attachments,
            CancellationToken cancellationToken)
        {
            LastText = text;
            LastAttachments = attachments;
            LastToken = cancellationToken;
            return Task.CompletedTask;
        }

        protected override Task CancelCoreAsync()
        {
            Cancels++;
            return Task.CompletedTask;
        }

        protected override Task RetryCoreAsync(string messageId)
        {
            LastRetriedId = messageId;
            return Task.CompletedTask;
        }
    }
}
