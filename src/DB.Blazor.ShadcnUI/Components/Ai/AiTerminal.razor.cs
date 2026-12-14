using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A shell session the agent ran. Each <see cref="AiTerminalCommand"/> is a
/// <see cref="TraceLine"/> and, when it has output, a <see cref="CodeBlock"/> under it. A running
/// command shimmers; a non-zero exit code turns the line destructive.
/// </summary>
public partial class AiTerminal : ShadcnPart
{
    /// <summary>The commands, in the order the agent ran them.</summary>
    [Parameter]
    public IReadOnlyList<AiTerminalCommand>? Commands { get; set; }

    private string? Classes => MergeClass("flex w-full min-w-0 flex-col text-sm");

    private static string TitleOf(AiTerminalCommand command) => command.Status switch
    {
        AiPartStatus.Running => ShadcnLocalizer.Format("Running {0}", command.Command),
        AiPartStatus.Error when command.ExitCode is { } code =>
            ShadcnLocalizer.Format("{0} exited with code {1}", command.Command, code),
        AiPartStatus.Error => ShadcnLocalizer.Format("Failed: {0}", command.Command),
        _ => ShadcnLocalizer.Format("Ran {0}", command.Command),
    };
}
