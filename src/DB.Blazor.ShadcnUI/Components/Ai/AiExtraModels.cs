using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>One todo of an <see cref="AiQueue"/>: the work item and the state the agent reported.</summary>
/// <param name="Title">The todo text.</param>
/// <param name="Description">Optional detail shown when the row is opened.</param>
/// <param name="Status">Current state of the todo; <see cref="AiPartStatus.Running"/> shimmers its title.</param>
/// <param name="Active">Marks the todo the agent is currently working on, rendered as <c>data-active</c>.</param>
public sealed record AiQueueItem(
    string Title,
    string? Description = null,
    AiPartStatus Status = AiPartStatus.Pending,
    bool Active = false);

/// <summary>One frame of an <see cref="AiStackTrace"/>.</summary>
/// <param name="Title">The frame text, for example <c>seedUsers in prisma/seed.ts:27</c>.</param>
/// <param name="Href">Optional link to the file and line; when set the frame renders as an anchor.</param>
/// <param name="IsFramework">
/// True for a frame the consumer cannot fix (a runtime or <c>node_modules</c> frame). Framework
/// frames are folded into their own collapsible line.
/// </param>
public sealed record AiStackFrame(
    string Title,
    string? Href = null,
    bool IsFramework = false);

/// <summary>The outcome of one test in an <see cref="AiTestResult"/>.</summary>
public enum AiTestStatus
{
    /// <summary>The test passed.</summary>
    Passed,

    /// <summary>The test failed; <see cref="AiTestResult.Error"/> is usually set.</summary>
    Failed,

    /// <summary>The test was skipped.</summary>
    Skipped,
}

/// <summary>One test in an <see cref="AiTestResults"/> run.</summary>
/// <param name="Name">The test name, as the runner printed it.</param>
/// <param name="Status">Whether the test passed, failed or was skipped.</param>
/// <param name="Error">The failure output; rendered in a code block when the status is failed.</param>
public sealed record AiTestResult(
    string Name,
    AiTestStatus Status = AiTestStatus.Passed,
    string? Error = null);

/// <summary>One entry of an <see cref="AiModelSelector"/>.</summary>
/// <param name="Id">Stable identifier sent to the agent, rendered as the radio item's value.</param>
/// <param name="Name">The name shown to the person.</param>
/// <param name="Provider">Optional provider name, used to group the menu.</param>
public sealed record AiModelOption(
    string Id,
    string Name,
    string? Provider = null);

/// <summary>One usage row inside the <see cref="AiContext"/> popover.</summary>
/// <param name="Label">Row label, for example <c>Input</c> or <c>Reasoning</c>.</param>
/// <param name="Tokens">The token count of the row.</param>
public sealed record AiContextItem(
    string Label,
    int Tokens);

/// <summary>One node of an <see cref="AiFileTree"/>: a file when it has no children, a folder otherwise.</summary>
/// <param name="Name">The file or folder name shown in the tree.</param>
/// <param name="Path">
/// The full path of a file. It is reported by <see cref="AiFileTree.OnSelect"/> and compared with
/// <see cref="AiFileTree.SelectedPath"/>; <see langword="null"/> falls back to <see cref="Name"/>.
/// </param>
/// <param name="Children">The folder's children; <see langword="null"/> or empty marks a file.</param>
public sealed record AiFileTreeNode(
    string Name,
    string? Path = null,
    IReadOnlyList<AiFileTreeNode>? Children = null)
{
    /// <summary>True when the node has children and renders as an expandable folder.</summary>
    public bool IsDirectory => Children is { Count: > 0 };
}

/// <summary>One command of an <see cref="AiTerminal"/> session.</summary>
/// <param name="Command">The command line the agent ran.</param>
/// <param name="Output">The captured output; <see langword="null"/> renders the line without a code block.</param>
/// <param name="Status">Whether the command is waiting, running, succeeded or failed.</param>
/// <param name="ExitCode">The process exit code; a non-zero code renders the failure title.</param>
/// <param name="DefaultOpen">Starts the command's output block open.</param>
public sealed record AiTerminalCommand(
    string Command,
    string? Output = null,
    AiPartStatus Status = AiPartStatus.Success,
    int? ExitCode = null,
    bool DefaultOpen = false);

/// <summary>One numbered step of an <see cref="AiChainOfThought"/>.</summary>
/// <param name="Title">The step title, written in the tense that matches <paramref name="Status"/>.</param>
/// <param name="Status">Current state of the step.</param>
/// <param name="Detail">Optional detail shown when the step is opened.</param>
public sealed record AiThoughtStep(
    string Title,
    AiPartStatus Status = AiPartStatus.Success,
    string? Detail = null);

/// <summary>
/// The presentation the AI extras need beyond <see cref="AiStatusNames"/>: the localized status
/// name used as accessible text and the decorative glyph next to it.
/// </summary>
internal static class AiExtraStatus
{
    /// <summary>The localized name of a status, used as the accessible text next to an icon.</summary>
    internal static string Label(AiPartStatus status) => status switch
    {
        AiPartStatus.Pending => ShadcnLocalizer.Get("Pending"),
        AiPartStatus.Running => ShadcnLocalizer.Get("Running"),
        AiPartStatus.Error => ShadcnLocalizer.Get("Error"),
        _ => ShadcnLocalizer.Get("Success"),
    };

    /// <summary>The decorative glyph of a status: circle, spinner, check or cross.</summary>
    internal static RenderFragment Glyph(AiPartStatus status) => status switch
    {
        AiPartStatus.Pending => PendingGlyph,
        AiPartStatus.Running => RunningGlyph,
        AiPartStatus.Error => ErrorGlyph,
        _ => SuccessGlyph,
    };

    private static readonly RenderFragment PendingGlyph = builder =>
    {
        builder.OpenComponent<CircleIcon>(0);
        builder.AddAttribute(1, "Class", "size-4");
        builder.CloseComponent();
    };

    private static readonly RenderFragment RunningGlyph = builder =>
    {
        builder.OpenComponent<LoaderIcon>(0);
        builder.AddAttribute(1, "Class", "size-4 animate-spin");
        builder.CloseComponent();
    };

    private static readonly RenderFragment SuccessGlyph = builder =>
    {
        builder.OpenComponent<CircleCheckIcon>(0);
        builder.AddAttribute(1, "Class", "size-4");
        builder.CloseComponent();
    };

    private static readonly RenderFragment ErrorGlyph = builder =>
    {
        builder.OpenComponent<XIcon>(0);
        builder.AddAttribute(1, "Class", "size-4");
        builder.CloseComponent();
    };
}
