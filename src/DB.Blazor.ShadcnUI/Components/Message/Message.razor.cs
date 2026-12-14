using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Message : ShadcnPart
{
    /// <summary><c>start</c> or <c>end</c>.</summary>
    [Parameter] public MessageAlign Align { get; set; } = MessageAlign.Start;

    /// <summary>
    /// Lifecycle of the message body: renders <c>data-status</c> and <c>aria-busy="true"</c> while
    /// <see cref="AiPartStatus.Running"/>. <see langword="null"/> (the default) renders neither.
    /// </summary>
    [Parameter] public AiPartStatus? Status { get; set; }

    /// <summary>Marks the message as <see cref="AiPartStatus.Running"/> while a reply streams in.</summary>
    [Parameter] public bool Streaming { get; set; }

    private AiPartStatus? EffectiveStatus => Status ?? (Streaming ? AiPartStatus.Running : null);

    private string? StatusName => EffectiveStatus?.ToDataValue();

    private string? Classes => MergeClass("cn-message group/message relative flex w-full min-w-0 data-[align=end]:flex-row-reverse");
}
