using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the built-in thread renderer of <see cref="AiChat"/>: with a runtime and no
/// <see cref="AiChat.RuntimeContent"/> the messages slot maps every <see cref="AiChatPart"/> onto the
/// message primitives and follows the runtime's <see cref="IShadcnChatRuntime.Changed"/> event. Also
/// covers the two escape hatches a host gets — <see cref="AiChat.MessageTemplate"/> for a single
/// message and <see cref="AiTool.ContentTemplate"/> for one tool card — and the attachment metadata an
/// echo of the composer needs. No network client is involved: <see cref="TestRuntime"/> is what a
/// SignalR or SSE host would write.
/// </summary>
public class AiChatThreadTests : BunitContext
{
    public AiChatThreadTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ChatMessage_CarriesTheAttachmentsOfTheTurn()
    {
        AiChatAttachment[] attachments =
        [
            new("report.pdf", "application/pdf", "blob:report", 1024),
            new("chart.png", "image/png", "data:image/png;base64,AAAA"),
        ];

        var message = AiChatMessage.Create(
            AiChatRole.User,
            [new AiTextPart("Summarize the report")],
            "turn-1",
            attachments: attachments);

        Assert.Same(attachments, message.Attachments);
        Assert.Equal("report.pdf", message.Attachments[0].Name);
        Assert.Equal("application/pdf", message.Attachments[0].ContentType);
        Assert.Equal("blob:report", message.Attachments[0].Url);
        Assert.Equal(1024L, message.Attachments[0].Size!.Value);

        // A message without attachments stays empty rather than null, on both construction paths.
        Assert.Empty(new AiChatMessage("plain", AiChatRole.Assistant, [new AiTextPart("Hi")]).Attachments);
        Assert.Empty(AiChatMessage.Create(AiChatRole.User, [new AiTextPart("Hi")]).Attachments);

        // A streamed token replaces the parts and keeps the files the turn was sent with.
        var streamed = message with { Parts = [new AiTextPart("Summarize the report", Streaming: true)] };

        Assert.Same(attachments, streamed.Attachments);
        Assert.Equal("turn-1", streamed.Id);
    }

    [Fact]
    public void AiTool_ContentTemplateReplacesTheDefaultBody()
    {
        var call = new AiToolCall(
            "show_chart",
            Status: AiPartStatus.Success,
            Input: """{"series":[1,2]}""",
            Output: "42");

        RenderFragment<AiToolCall> template = tool => builder =>
            builder.AddContent(0, $"custom-card:{tool.Name}");

        var cut = Render<AiTool>(parameters => parameters
            .Add(tool => tool.Call, call)
            .Add(tool => tool.ContentTemplate, template)
            .Add(tool => tool.DefaultOpen, true));

        // The trace line is unchanged: the template only replaces the body.
        Assert.Equal("show_chart", cut.Find("[data-slot='ai-tool']").GetAttribute("data-tool"));
        Assert.Contains("Ran show_chart", cut.Find("[data-slot='trace-title']").TextContent);
        Assert.Contains("custom-card:show_chart", cut.Markup);

        // The default input/output/error sections are not rendered next to the custom card.
        Assert.Empty(cut.FindAll("[data-slot='ai-tool-input']"));
        Assert.Empty(cut.FindAll("[data-slot='ai-tool-output']"));
        Assert.Empty(cut.FindAll("[data-slot='ai-tool-error']"));
    }

    [Fact]
    public void AiTool_KeepsTheDefaultBodyWithoutATemplate()
    {
        var call = new AiToolCall("run_command", Status: AiPartStatus.Error, Input: "pnpm --version", Error: "denied");

        var cut = Render<AiTool>(parameters => parameters
            .Add(tool => tool.Call, call)
            .Add(tool => tool.DefaultOpen, true));

        Assert.Contains("pnpm --version", cut.Find("[data-slot='ai-tool-input']").TextContent);
        Assert.Contains("denied", cut.Find("[data-slot='ai-tool-error']").TextContent);
    }

    [Fact]
    public async Task AiChat_RendersEveryPartKindAndFollowsTheRuntime()
    {
        var runtime = new TestRuntime();
        var cut = Render<AiChat>(parameters => parameters.Add(chat => chat.Runtime, runtime));

        // An empty runtime renders the empty thread, not a stray scroller.
        Assert.Empty(cut.FindAll("[data-slot='ai-chat-thread']"));

        var message = AiChatMessage.Create(
            AiChatRole.Assistant,
            [
                new AiTextPart("Done."),
                new AiReasoningPart("Checked the log first.", TimeSpan.FromSeconds(3)),
                new AiToolPart(new AiToolCall("run_command", Status: AiPartStatus.Success, Input: "ls", Output: "a.txt")),
                new AiSourcePart(new AiSourceItem("https://example.test/doc", "Docs")),
            ],
            "turn-1");

        await cut.InvokeAsync(() => runtime.Add(message));

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='message-scroller-item']")));

        Assert.Equal("assistant", cut.Find("[data-slot='message']").GetAttribute("data-role"));
        Assert.Contains("Done.", cut.Find("[data-slot='bubble-content']").TextContent);
        Assert.Equal("success", cut.Find("[data-slot='ai-reasoning']").GetAttribute("data-status"));
        Assert.Equal("run_command", cut.Find("[data-slot='ai-tool']").GetAttribute("data-tool"));
        Assert.Equal(
            "https://example.test/doc",
            cut.Find("[data-slot='ai-source']").GetAttribute("href"));

        // The parts keep the order the transport produced: text, reasoning, tool, source.
        var parts = cut.FindAll(
            "[data-slot='bubble-content'], [data-slot='ai-reasoning'], [data-slot='ai-tool'], [data-slot='ai-source']");
        Assert.Equal(
            new[] { "bubble-content", "ai-reasoning", "ai-tool", "ai-source" },
            parts.Select(part => part.GetAttribute("data-slot")));

        // A streamed token replaces the parts in place: same row, new text.
        await cut.InvokeAsync(() => runtime.Replace(message with { Parts = [new AiTextPart("Done. All clear.")] }));

        cut.WaitForAssertion(() =>
        {
            Assert.Single(cut.FindAll("[data-slot='message-scroller-item']"));
            Assert.Contains("Done. All clear.", cut.Find("[data-slot='bubble-content']").TextContent);
        });

        Assert.Empty(cut.FindAll("[data-slot='ai-tool']"));
    }

    [Fact]
    public void AiChat_RendersTheUserTurnWithItsAttachments()
    {
        var runtime = new TestRuntime();
        runtime.Add(AiChatMessage.Create(
            AiChatRole.User,
            [new AiTextPart("Summarize the report")],
            "user-1",
            attachments: [new AiChatAttachment("report.pdf", "application/pdf", "blob:report", 1024)]));

        var cut = Render<AiChat>(parameters => parameters.Add(chat => chat.Runtime, runtime));

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='message']")));

        var message = cut.Find("[data-slot='message']");
        Assert.Equal("end", message.GetAttribute("data-align"));
        Assert.Equal("user", message.GetAttribute("data-role"));
        Assert.Contains("report.pdf", cut.Find("[data-slot='attachment-title']").TextContent);
        Assert.Contains("application/pdf", cut.Markup);
    }

    [Fact]
    public void AiChat_MessageTemplateOverridesOneMessageAndKeepsTheRest()
    {
        var runtime = new TestRuntime();
        runtime.Add(AiChatMessage.Create(AiChatRole.User, [new AiTextPart("Hello")], "user-1"));
        runtime.Add(AiChatMessage.Create(AiChatRole.Assistant, [new AiTextPart("Hi there")], "assistant-1"));

        // The null-forgiving operator is the documented way to say "keep the default body".
        RenderFragment<AiChatMessage> template = message => message.Id == "assistant-1"
            ? builder =>
            {
                builder.OpenElement(0, "div");
                builder.AddAttribute(1, "data-testid", "custom-message");
                builder.AddContent(2, $"card:{message.Id}");
                builder.CloseElement();
            }
            : null!;

        var cut = Render<AiChat>(parameters => parameters
            .Add(chat => chat.Runtime, runtime)
            .Add(chat => chat.MessageTemplate, template));

        Assert.Equal("card:assistant-1", cut.Find("[data-testid='custom-message']").TextContent.Trim());

        // The user turn was not overridden and still renders through the built-in body.
        Assert.Contains("Hello", cut.Find("[data-slot='bubble-content']").TextContent);
        Assert.Single(cut.FindAll("[data-slot='message']"));
        Assert.Equal("end", cut.Find("[data-slot='message']").GetAttribute("data-align"));
    }

    [Fact]
    public void AiChat_RuntimeContentWinsOverTheBuiltInThread()
    {
        var runtime = new TestRuntime();
        runtime.Add(AiChatMessage.Create(AiChatRole.User, [new AiTextPart("Hello")], "user-1"));

        RenderFragment<IShadcnChatRuntime> content = chat =>
            builder => builder.AddContent(0, $"custom:{chat.Messages.Count}");

        var cut = Render<AiChat>(parameters => parameters
            .Add(chat => chat.Runtime, runtime)
            .Add(chat => chat.RuntimeContent, content));

        Assert.Equal("custom:1", cut.Find("[data-slot='ai-chat-messages']").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-slot='ai-chat-thread']"));
        Assert.Empty(cut.FindAll("[data-slot='message']"));
    }

    [Fact]
    public void AiChat_WithoutARuntimeKeepsChildContentAndEmptyContent()
    {
        var empty = Render<AiChat>(parameters => parameters
            .Add(chat => chat.EmptyContent, builder => builder.AddContent(0, "empty")));

        Assert.Equal("empty", empty.Find("[data-slot='ai-chat-messages']").TextContent.Trim());
        Assert.Empty(empty.FindAll("[data-slot='ai-chat-thread']"));

        var block = Render<AiChat>(parameters => parameters.AddChildContent("messages"));

        Assert.Equal("messages", block.Find("[data-slot='ai-chat-messages']").TextContent.Trim());
        Assert.Empty(block.FindAll("[data-slot='ai-chat-thread']"));
    }

    [Fact]
    public void AiChat_ShowsTheEmptyContentWhileTheRuntimeHasNoMessages()
    {
        var runtime = new TestRuntime();

        var cut = Render<AiChat>(parameters => parameters
            .Add(chat => chat.Runtime, runtime)
            .Add(chat => chat.EmptyContent, builder => builder.AddContent(0, "ask something")));

        Assert.Equal("ask something", cut.Find("[data-slot='ai-chat-messages']").TextContent.Trim());
    }

    /// <summary>
    /// The runtime a SignalR or SSE host would write: it records nothing (this suite does not submit)
    /// and exposes the protected mutators so a test can play the transport side.
    /// </summary>
    private sealed class TestRuntime : ShadcnChatRuntime
    {
        public void Add(AiChatMessage message) => AddMessage(message);

        public void Replace(AiChatMessage message) => ReplaceMessage(message);

        protected override Task SubmitCoreAsync(
            string text,
            IReadOnlyList<AiChatAttachment>? attachments,
            CancellationToken cancellationToken) => Task.CompletedTask;

        protected override Task CancelCoreAsync() => Task.CompletedTask;

        protected override Task RetryCoreAsync(string messageId) => Task.CompletedTask;
    }
}
