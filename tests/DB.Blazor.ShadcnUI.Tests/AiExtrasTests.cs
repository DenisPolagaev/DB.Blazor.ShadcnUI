using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the AI extras added on top of the core AI parts: every root <c>data-slot</c>, the
/// <c>data-status</c>/<c>aria-busy</c> contract, the accessible names of the answers and the
/// callbacks the compositions expose. The floating engines themselves are covered by the Playwright
/// suite; these tests pin the C# and markup contract.
/// </summary>
public class AiExtrasTests : BunitContext
{
    public AiExtrasTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void AiQueue_RendersSummaryActiveAndRunningState()
    {
        AiQueueItem[] items =
        [
            new("Add a dark variant", Status: AiPartStatus.Success),
            new("Fix the focus ring", "It is clipped by overflow-hidden", AiPartStatus.Running, Active: true),
        ];

        var cut = Render<AiQueue>(parameters => parameters.Add(p => p.Items, items));

        var root = cut.Find("[data-slot='ai-queue']");
        Assert.Equal("running", root.GetAttribute("data-state"));
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("Queue", root.GetAttribute("aria-label"));
        Assert.Contains("1 of 2 completed", cut.Markup);

        var active = cut.Find("[data-active='true']");
        Assert.Equal("running", active.GetAttribute("data-status"));
        Assert.Equal("true", active.GetAttribute("aria-busy"));
        Assert.Contains("Fix the focus ring", active.TextContent);
    }

    [Fact]
    public async Task AiConfirmation_AnswersInvokeTheCallbacks()
    {
        var approved = 0;
        var rejected = 0;

        var cut = Render<AiConfirmation>(parameters => parameters
            .Add(p => p.Title, "Run rm -rf dist?")
            .Add(p => p.Request, "The command runs in this project.")
            .Add(p => p.OnApprove, () => { approved++; })
            .Add(p => p.OnReject, () => { rejected++; }));

        var root = cut.Find("[data-slot='ai-confirmation']");
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("Run rm -rf dist?", root.GetAttribute("aria-label"));

        await cut.Find("button[aria-label='Approve Run rm -rf dist?']").ClickAsync();
        await cut.Find("button[aria-label='Deny Run rm -rf dist?']").ClickAsync();

        Assert.Equal(1, approved);
        Assert.Equal(1, rejected);
    }

    [Fact]
    public async Task AiCheckpoint_RestoreInvokesTheCallback()
    {
        var restored = 0;

        var cut = Render<AiCheckpoint>(parameters => parameters
            .Add(p => p.Label, "Button renamed")
            .Add(p => p.OnRestore, () => { restored++; }));

        Assert.NotNull(cut.Find("[data-slot='ai-checkpoint']"));
        Assert.Contains("Button renamed", cut.Markup);

        await cut.Find("button[aria-label='Restore to Button renamed']").ClickAsync();

        Assert.Equal(1, restored);
    }

    [Fact]
    public void AiStackTrace_RendersLinksAndFoldsFrameworkFrames()
    {
        AiStackFrame[] frames =
        [
            new("seedUsers in prisma/seed.ts:27", "#prisma/seed.ts:27"),
            new("main in prisma/seed.ts:51"),
            new("at Module._compile (node:internal/modules/cjs/loader:1554:14)", IsFramework: true),
            new("at Module.load (node:internal/modules/cjs/loader:1289:32)", IsFramework: true),
        ];

        var cut = Render<AiStackTrace>(parameters => parameters
            .Add(p => p.Error, "TypeError: boom")
            .Add(p => p.Frames, frames));

        Assert.NotNull(cut.Find("[data-slot='ai-stack-trace']"));
        Assert.Contains("Failed: TypeError: boom", cut.Markup);

        var link = cut.Find("a[href='#prisma/seed.ts:27']");
        Assert.Contains("seedUsers in prisma/seed.ts:27", link.TextContent);

        Assert.Contains("2 framework frames", cut.Markup);
        Assert.DoesNotContain("node:internal/modules/cjs/loader:1554:14", cut.Markup);
    }

    [Fact]
    public void AiSubagent_ReportsStatusAndRendersItsTrace()
    {
        var cut = Render<AiSubagent>(parameters => parameters
            .Add(p => p.Name, "Running the research agent")
            .Add(p => p.Description, "Find out why image optimization reruns.")
            .Add(p => p.Status, AiPartStatus.Running)
            .Add(p => p.Model, "anthropic/claude-sonnet-4.5")
            .Add(p => p.Tools, new[] { "runCommand" })
            .Add(p => p.Duration, "48s")
            .AddChildContent("grep -rn cacheKey scripts"));

        var root = cut.Find("[data-slot='ai-subagent']");
        Assert.Equal("running", root.GetAttribute("data-status"));
        Assert.Equal("true", root.GetAttribute("aria-busy"));

        Assert.Contains("anthropic/claude-sonnet-4.5", cut.Markup);
        Assert.Contains("runCommand", cut.Markup);
        Assert.Contains("grep -rn cacheKey scripts", cut.Markup);
    }

    [Fact]
    public async Task AiSuggestion_ReportsTheClickedLabel()
    {
        string? selected = null;

        var cut = Render<AiSuggestion>(parameters => parameters
            .Add(p => p.Suggestions, new[] { "Add a dark mode toggle", "Fix the failing build" })
            .Add(p => p.OnSelect, value => selected = value));

        var root = cut.Find("[data-slot='ai-suggestion']");
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("Suggestions", root.GetAttribute("aria-label"));

        await cut.FindAll("button")[1].ClickAsync();

        Assert.Equal("Fix the failing build", selected);
    }

    [Fact]
    public void AiTerminal_RendersCommandOutputAndExitStatus()
    {
        AiTerminalCommand[] commands =
        [
            new("pnpm build", "compiled in 4.2s", DefaultOpen: true),
            new("pnpm lint", null, AiPartStatus.Running),
        ];

        var cut = Render<AiTerminal>(parameters => parameters.Add(p => p.Commands, commands));

        Assert.NotNull(cut.Find("[data-slot='ai-terminal']"));
        Assert.Contains("Ran pnpm build", cut.Markup);
        Assert.Contains("compiled in 4.2s", cut.Markup);
        Assert.Contains("Running pnpm lint", cut.Markup);

        var running = cut.Find("[data-status='running']");
        Assert.Equal("true", running.GetAttribute("aria-busy"));
    }

    [Fact]
    public void AiTestResults_RendersCountsAndFailureOutput()
    {
        AiTestResult[] results =
        [
            new("adds an item"),
            new("retries a declined card", AiTestStatus.Failed, "Expected 2 charge attempts, received 1"),
            new("deletes a user", AiTestStatus.Skipped),
        ];

        var cut = Render<AiTestResults>(parameters => parameters
            .Add(p => p.Results, results)
            .Add(p => p.DefaultOpen, true));

        var root = cut.Find("[data-slot='ai-test-results']");
        Assert.Equal("failed", root.GetAttribute("data-state"));

        Assert.Contains("Ran 3 tests, 1 failed, 1 skipped", cut.Markup);
        Assert.Contains("1 passed", cut.Markup);
        Assert.Contains("1 failed", cut.Markup);
        Assert.Contains("1 skipped", cut.Markup);
        Assert.Contains("Expected 2 charge attempts, received 1", cut.Markup);
        Assert.NotNull(cut.Find("[data-test-status='failed']"));
        Assert.NotNull(cut.Find("[data-test-status='skipped']"));
    }

    [Fact]
    public async Task AiModelSelector_SelectsAModel()
    {
        AiModelOption[] models =
        [
            new("gpt-5", "GPT-5", "OpenAI"),
            new("gpt-5-mini", "GPT-5 mini", "OpenAI"),
        ];

        string? selected = null;
        var cut = Render<AiModelSelector>(parameters => parameters
            .Add(p => p.Models, models)
            .Add(p => p.ValueChanged, value => selected = value));

        Assert.NotNull(cut.Find("[data-slot='ai-model-selector']"));
        Assert.Equal("Model: GPT-5", cut.Find("button").GetAttribute("aria-label"));

        cut.Find("[data-slot='dropdown-menu-trigger']").Click();
        var items = cut.FindAll("[data-slot='dropdown-menu-radio-item']");
        Assert.Equal(2, items.Count);

        await items[1].ClickAsync();

        Assert.Equal("gpt-5-mini", selected);
        Assert.Contains("GPT-5 mini", cut.Markup);
    }

    [Fact]
    public void AiContext_RendersTheUsedPercentage()
    {
        AiContextItem[] items =
        [
            new("Input", 30),
            new("Output", 20),
        ];

        var cut = Render<AiContext>(parameters => parameters
            .Add(p => p.Items, items)
            .Add(p => p.UsedTokens, 50)
            .Add(p => p.Limit, 100));

        Assert.NotNull(cut.Find("[data-slot='ai-context']"));
        var trigger = cut.Find("button");
        Assert.Equal("50% context", trigger.TextContent.Trim());
        Assert.Equal("50% context", trigger.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task AiFileTree_SelectsAFileByPath()
    {
        AiFileTreeNode[] nodes =
        [
            new("app",
                Children:
                [
                    new("page.tsx", "app/page.tsx"),
                ]),
            new("components",
                Children:
                [
                    new("ui",
                        Children:
                        [
                            new("button.tsx", "components/ui/button.tsx"),
                        ]),
                ]),
        ];

        string? selected = null;
        var cut = Render<AiFileTree>(parameters => parameters
            .Add(p => p.Items, nodes)
            .Add(p => p.OnSelect, path => selected = path));

        var root = cut.Find("[data-slot='ai-file-tree']");
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("File tree", root.GetAttribute("aria-label"));

        var fileButton = cut.FindAll("button").Single(button => button.TextContent.Trim() == "button.tsx");
        await fileButton.ClickAsync();

        Assert.Equal("components/ui/button.tsx", selected);
        Assert.Equal("true", cut.FindAll("button")
            .Single(button => button.TextContent.Trim() == "button.tsx")
            .GetAttribute("aria-current"));
    }

    [Fact]
    public void AiInlineCitation_RendersANumberedLink()
    {
        var cut = Render<AiInlineCitation>(parameters => parameters
            .Add(p => p.Href, "https://nextjs.org/docs")
            .Add(p => p.Number, 2)
            .Add(p => p.Title, "Next.js docs"));

        var link = cut.Find("[data-slot='ai-inline-citation']");
        Assert.Equal("A", link.TagName);
        Assert.Equal("https://nextjs.org/docs", link.GetAttribute("href"));
        Assert.Equal("_blank", link.GetAttribute("target"));
        Assert.Equal("noreferrer", link.GetAttribute("rel"));
        Assert.Equal("2", link.TextContent.Trim());
        Assert.Equal("Next.js docs (opens in a new tab)", link.GetAttribute("aria-label"));
    }

    [Fact]
    public void AiChainOfThought_NumbersTheStepsAndDerivesTheStatus()
    {
        AiThoughtStep[] steps =
        [
            new("Read the build log"),
            new("Searched the web", AiPartStatus.Error),
            new("Checked the code", Detail: "next.config.ts"),
        ];

        var cut = Render<AiChainOfThought>(parameters => parameters
            .Add(p => p.Steps, steps)
            .Add(p => p.DefaultOpen, true));

        var root = cut.Find("[data-slot='ai-chain-of-thought']");
        Assert.Equal("error", root.GetAttribute("data-status"));
        Assert.Contains("Reasoning in 3 steps", cut.Markup);
        Assert.Contains("Read the build log", cut.Markup);
        Assert.Contains("Searched the web", cut.Markup);
        Assert.True(cut.FindAll("[data-status='error']").Count >= 2);
    }

    [Fact]
    public void AiChat_RendersHeaderMessagesAndComposer()
    {
        var cut = Render<AiChat>(parameters => parameters
            .Add(p => p.Title, "New Thread")
            .Add(p => p.Description, "Ask the agent to change your code.")
            .Add(p => p.Composer, builder => builder.AddContent(0, "composer"))
            .AddChildContent("messages"));

        Assert.NotNull(cut.Find("[data-slot='ai-chat']"));
        Assert.Contains("New Thread", cut.Find("[data-slot='ai-chat-header']").TextContent);
        Assert.Equal("messages", cut.Find("[data-slot='ai-chat-messages']").TextContent.Trim());
        Assert.Equal("composer", cut.Find("[data-slot='ai-chat-composer']").TextContent.Trim());
    }
}
