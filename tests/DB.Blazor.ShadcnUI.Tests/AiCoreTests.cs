using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the AI core contract: the <see cref="AiPartStatus"/>/<see cref="AiToolCall"/> models, the
/// <c>data-status</c>/<c>aria-busy</c> state on the existing chat parts, the copy/retry/edit toolbar
/// and the composed Tool, Reasoning, Sources, Task and Plan elements.
/// </summary>
public class AiCoreTests : BunitContext
{
    public AiCoreTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void ExistingParts_RenderStatusAndBusyOnlyWhileRunning()
    {
        var running = Render<Message>(parameters => parameters
            .Add(message => message.Status, AiPartStatus.Running)
            .AddChildContent("Hello"));
        var message = running.Find("[data-slot='message']");
        Assert.Equal("running", message.GetAttribute("data-status"));
        Assert.Equal("true", message.GetAttribute("aria-busy"));

        var quiet = Render<Message>(parameters => parameters
            .Add(message => message.Status, AiPartStatus.Success)
            .AddChildContent("Hello"));
        var quietMessage = quiet.Find("[data-slot='message']");
        Assert.Equal("success", quietMessage.GetAttribute("data-status"));
        Assert.Null(quietMessage.GetAttribute("aria-busy"));

        var plain = Render<Message>(parameters => parameters.AddChildContent("Hello"));
        Assert.Null(plain.Find("[data-slot='message']").GetAttribute("data-status"));
        Assert.Null(plain.Find("[data-slot='message']").GetAttribute("aria-busy"));
    }

    [Fact]
    public void StreamingParts_RenderRunningAndBusy()
    {
        var content = Render<MessageContent>(parameters => parameters
            .Add(part => part.Streaming, true)
            .AddChildContent("Token"));
        var contentRoot = content.Find("[data-slot='message-content']");
        Assert.Equal("running", contentRoot.GetAttribute("data-status"));
        Assert.Equal("true", contentRoot.GetAttribute("aria-busy"));

        var composer = Render<PromptInput>(parameters => parameters.Add(input => input.IsStreaming, true));
        var composerRoot = composer.Find("[data-slot='prompt-input']");
        Assert.Equal("running", composerRoot.GetAttribute("data-status"));
        Assert.Equal("true", composerRoot.GetAttribute("aria-busy"));
        Assert.Equal("true", composerRoot.GetAttribute("data-streaming"));

        var stream = Render<ResponseStream>(parameters => parameters
            .Add(response => response.Content, "Hello")
            .Add(response => response.Streaming, true));
        var streamRoot = stream.Find("[data-slot='response-stream']");
        Assert.Equal("running", streamRoot.GetAttribute("data-status"));
        Assert.Equal("true", streamRoot.GetAttribute("aria-busy"));
    }

    [Fact]
    public void BubbleTraceAttachmentAndMarker_CarryTheStatusState()
    {
        var bubble = Render<Bubble>(parameters => parameters
            .Add(item => item.Status, AiPartStatus.Success)
            .AddChildContent("Done"));
        Assert.Equal("success", bubble.Find("[data-slot='bubble']").GetAttribute("data-status"));
        Assert.Null(bubble.Find("[data-slot='bubble']").GetAttribute("aria-busy"));

        var trace = Render<Trace>(parameters => parameters
            .Add(item => item.Status, AiPartStatus.Running)
            .AddChildContent("Step"));
        Assert.Equal("running", trace.Find("[data-slot='trace']").GetAttribute("data-status"));
        Assert.Equal("true", trace.Find("[data-slot='trace']").GetAttribute("aria-busy"));

        var attachment = Render<Attachment>(parameters => parameters
            .Add(item => item.Status, AiPartStatus.Running)
            .Add(item => item.State, AttachmentState.Uploading));
        var attachmentRoot = attachment.Find("[data-slot='attachment']");
        Assert.Equal("running", attachmentRoot.GetAttribute("data-status"));
        Assert.Equal("true", attachmentRoot.GetAttribute("aria-busy"));
        Assert.Equal("uploading", attachmentRoot.GetAttribute("data-state"));

        var marker = Render<Marker>(parameters => parameters
            .Add(item => item.Status, AiPartStatus.Running)
            .AddChildContent("Context"));
        Assert.Equal("running", marker.Find("[data-slot='marker']").GetAttribute("data-status"));
        Assert.Equal("true", marker.Find("[data-slot='marker']").GetAttribute("aria-busy"));

        var line = Render<TraceLine>(parameters => parameters
            .Add(item => item.Status, TraceStatus.Running)
            .AddChildContent("Running"));
        Assert.Equal("true", line.Find("[data-slot='trace-line']").GetAttribute("aria-busy"));

        var pending = Render<TraceLine>(parameters => parameters
            .Add(item => item.Status, TraceStatus.Pending)
            .AddChildContent("Waiting"));
        Assert.Null(pending.Find("[data-slot='trace-line']").GetAttribute("aria-busy"));
    }

    [Fact]
    public void AiMessageActions_RendersOnlyWiredActionsAndRaisesThem()
    {
        var copies = 0;
        var cut = Render<AiMessageActions>(parameters => parameters
            .Add(actions => actions.Copy, () => copies++));

        var buttons = cut.FindAll("[data-slot='ai-message-action']");
        Assert.Single(buttons);
        Assert.Equal("copy", buttons[0].GetAttribute("data-action"));
        Assert.Equal("Copy", buttons[0].GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("[data-action='retry']"));
        Assert.Empty(cut.FindAll("[data-action='edit']"));

        buttons[0].Click();

        Assert.Equal(1, copies);
    }

    [Fact]
    public void AiMessageActions_RaisesEachActionOnce()
    {
        var copies = 0;
        var retries = 0;
        var edits = 0;
        var cut = Render<AiMessageActions>(parameters => parameters
            .Add(actions => actions.Copy, () => copies++)
            .Add(actions => actions.Retry, () => retries++)
            .Add(actions => actions.Edit, () => edits++));

        Assert.Equal(3, cut.FindAll("[data-slot='ai-message-action']").Count);

        cut.Find("[data-action='copy']").Click();
        cut.Find("[data-action='retry']").Click();
        cut.Find("[data-action='edit']").Click();

        Assert.Equal(1, copies);
        Assert.Equal(1, retries);
        Assert.Equal(1, edits);
    }

    [Fact]
    public void AiMessageActions_RendersNothingWithoutCallbacks()
    {
        var cut = Render<AiMessageActions>();

        Assert.Empty(cut.FindAll("[data-slot='ai-message-actions']"));
    }

    [Fact]
    public void AiTool_RendersStateAndInputOutputErrorBodies()
    {
        var call = new AiToolCall(
            "run_command",
            Status: AiPartStatus.Error,
            Input: "pnpm --version",
            Output: "11.6.2",
            Error: "command not found: pnpm");

        var cut = Render<AiTool>(parameters => parameters
            .Add(tool => tool.Call, call)
            .Add(tool => tool.DefaultOpen, true));

        var root = cut.Find("[data-slot='ai-tool']");
        Assert.Equal("run_command", root.GetAttribute("data-tool"));
        Assert.Equal("error", root.GetAttribute("data-status"));
        Assert.Equal("output-error", root.GetAttribute("data-state"));
        Assert.Null(root.GetAttribute("aria-busy"));

        Assert.Contains("pnpm --version", cut.Find("[data-slot='ai-tool-input']").TextContent);
        Assert.Contains("11.6.2", cut.Find("[data-slot='ai-tool-output']").TextContent);
        Assert.Contains("command not found: pnpm", cut.Find("[data-slot='ai-tool-error']").TextContent);
        Assert.Contains("Failed to run run_command", cut.Find("[data-slot='trace-title']").TextContent);
        Assert.Equal(
            "true",
            cut.Find("[data-slot='trace-collapsible-trigger']").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void AiTool_RunningMarksBusyAndWaitsForTheOutput()
    {
        var cut = Render<AiTool>(parameters => parameters
            .Add(tool => tool.Call, new AiToolCall("search", Status: AiPartStatus.Running, Input: "query")));

        var root = cut.Find("[data-slot='ai-tool']");
        Assert.Equal("running", root.GetAttribute("data-status"));
        Assert.Equal("input-available", root.GetAttribute("data-state"));
        Assert.Equal("true", root.GetAttribute("aria-busy"));
        Assert.Empty(cut.FindAll("[data-slot='ai-tool-input']"));
        Assert.Equal(
            "false",
            cut.Find("[data-slot='trace-collapsible-trigger']").GetAttribute("aria-expanded"));

        var error = Render<AiTool>(parameters => parameters
            .Add(tool => tool.Call, new AiToolCall("rm", Status: AiPartStatus.Error, Error: "denied")));
        Assert.Equal(
            "true",
            error.Find("[data-slot='trace-collapsible-trigger']").GetAttribute("aria-expanded"));

        var empty = Render<AiTool>();
        Assert.Empty(empty.FindAll("[data-slot='ai-tool']"));
    }

    [Fact]
    public void AiReasoning_RendersThoughtStatusAndStreams()
    {
        var cut = Render<AiReasoning>(parameters => parameters
            .Add(item => item.Text, "The deploy is slow.")
            .Add(item => item.Duration, TimeSpan.FromSeconds(12)));

        var root = cut.Find("[data-slot='ai-reasoning']");
        Assert.Equal("success", root.GetAttribute("data-status"));
        Assert.Null(root.GetAttribute("aria-busy"));
        Assert.Equal("Thought", cut.Find("[data-slot='trace-title']").TextContent.Trim());
        Assert.Equal("12s", cut.Find("[data-slot='trace-description']").TextContent.Trim());
        Assert.Contains("The deploy is slow.", cut.Find("[data-slot='response-stream-text']").TextContent);

        var streaming = Render<AiReasoning>(parameters => parameters
            .Add(item => item.Text, "Looking at the log.")
            .Add(item => item.Streaming, true));
        var streamingRoot = streaming.Find("[data-slot='ai-reasoning']");
        Assert.Equal("running", streamingRoot.GetAttribute("data-status"));
        Assert.Equal("true", streamingRoot.GetAttribute("aria-busy"));
        Assert.Equal("Thinking", streaming.Find("[data-slot='trace-title']").TextContent.Trim());
    }

    [Fact]
    public void AiSources_RendersOneLinkPerSource()
    {
        var items = new[]
        {
            new AiSourceItem("https://docs.astro.build/en/install/", "Install Astro"),
            new AiSourceItem("https://pnpm.io/cli/create"),
        };

        var cut = Render<AiSources>(parameters => parameters.Add(sources => sources.Items, items));

        var root = cut.Find("[data-slot='ai-sources']");
        Assert.Equal("2", root.GetAttribute("data-count"));
        Assert.Contains("Used 2 sources", cut.Find("[data-slot='trace-title']").TextContent);

        var links = cut.FindAll("[data-slot='ai-source']");
        Assert.Equal(2, links.Count);
        Assert.Equal("https://docs.astro.build/en/install/", links[0].GetAttribute("href"));
        Assert.Equal("_blank", links[0].GetAttribute("target"));
        Assert.Equal("noreferrer", links[0].GetAttribute("rel"));
        Assert.Contains("Install Astro", links[0].TextContent);
        Assert.Contains("opens in a new tab", links[0].TextContent);
        // A source without a title falls back to the host of its URL.
        Assert.Contains("pnpm.io", links[1].TextContent);
    }

    [Fact]
    public void AiTask_RendersStepsWithTheirStatus()
    {
        var steps = new[]
        {
            new AiTaskStep("Searched for generateMetadata", AiPartStatus.Success),
            new AiTaskStep("Reading app/layout.tsx", AiPartStatus.Running),
            new AiTaskStep("Editing app/page.tsx", AiPartStatus.Pending),
        };

        var cut = Render<AiTask>(parameters => parameters
            .Add(task => task.Title, "Updating the page metadata")
            .Add(task => task.Steps, steps)
            .Add(task => task.DefaultOpen, true));

        var root = cut.Find("[data-slot='ai-task']");
        Assert.Equal("running", root.GetAttribute("data-status"));
        Assert.Equal("1", root.GetAttribute("data-completed"));
        Assert.Equal("3", root.GetAttribute("data-total"));
        Assert.Equal("true", root.GetAttribute("aria-busy"));

        Assert.Contains("1 of 3 done", cut.Find("[data-slot='trace-description']").TextContent);

        var lines = cut.FindAll("[data-slot='trace-line']");
        Assert.Equal(4, lines.Count);
        Assert.Equal("running", lines[0].GetAttribute("data-status"));
        Assert.Equal("running", lines[2].GetAttribute("data-status"));
        // A finished step is neutral: no data-status at all.
        Assert.Null(lines[1].GetAttribute("data-status"));
        Assert.Equal("pending", lines[3].GetAttribute("data-status"));
        Assert.Contains("Searched for generateMetadata", cut.Markup);
        Assert.Contains("Editing app/page.tsx", cut.Markup);
    }

    [Fact]
    public void AiPlan_RendersProgressDescriptionAndPendingSteps()
    {
        var steps = new[]
        {
            new AiTaskStep("Install @base-ui/react", AiPartStatus.Success),
            new AiTaskStep("Replace the Radix imports", AiPartStatus.Success),
            new AiTaskStep("Run the type checker", AiPartStatus.Pending),
        };

        var cut = Render<AiPlan>(parameters => parameters
            .Add(plan => plan.Title, "migrate to Base UI")
            .Add(plan => plan.Description, "Rename asChild to render.")
            .Add(plan => plan.Steps, steps)
            .Add(plan => plan.DefaultOpen, true));

        var root = cut.Find("[data-slot='ai-plan']");
        Assert.Equal("pending", root.GetAttribute("data-status"));
        Assert.Equal("2", root.GetAttribute("data-completed"));
        Assert.Equal("3", root.GetAttribute("data-total"));
        Assert.Null(root.GetAttribute("aria-busy"));

        Assert.Contains("Plan: migrate to Base UI", cut.Find("[data-slot='trace-title']").TextContent);
        Assert.Contains("2 of 3 done", cut.Find("[data-slot='trace-description']").TextContent);
        Assert.Contains("Rename asChild to render.", cut.Find("[data-slot='ai-plan-description']").TextContent);

        var lines = cut.FindAll("[data-slot='trace-line']");
        Assert.Equal(4, lines.Count);
        Assert.Null(lines[1].GetAttribute("data-status"));
        Assert.Null(lines[2].GetAttribute("data-status"));
        Assert.Equal("pending", lines[3].GetAttribute("data-status"));
    }

    [Fact]
    public void AiToolCall_DerivesTheToolStateFromTheKnownSide()
    {
        Assert.Equal(AiToolState.InputAvailable, new AiToolCall("run").State);
        Assert.Equal(AiToolState.OutputAvailable, new AiToolCall("run", Output: "ok").State);
        Assert.Equal(AiToolState.OutputError, new AiToolCall("run", Error: "boom").State);
        Assert.Equal(AiToolState.OutputError, new AiToolCall("run", Status: AiPartStatus.Error).State);
        Assert.Equal("output-available", AiToolState.OutputAvailable.ToDataValue());
        Assert.Equal("running", AiPartStatus.Running.ToDataValue());
        Assert.True(AiPartStatus.Error.ToTraceStatus() == TraceStatus.Error);
        Assert.Null(AiPartStatus.Success.ToTraceStatus());
        Assert.True(AiPartStatus.Running.IsBusy());
        Assert.False(((AiPartStatus?)null).IsBusy());
    }
}
