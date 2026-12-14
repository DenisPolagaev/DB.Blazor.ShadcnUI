using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageContent : ShadcnPart
{
    /// <summary>
    /// Lifecycle of the content: renders <c>data-status</c> and <c>aria-busy="true"</c> while
    /// <see cref="AiPartStatus.Running"/>. <see langword="null"/> (the default) renders neither.
    /// </summary>
    [Parameter] public AiPartStatus? Status { get; set; }

    /// <summary>Marks the content as <see cref="AiPartStatus.Running"/> while a reply streams in.</summary>
    [Parameter] public bool Streaming { get; set; }

    private AiPartStatus? EffectiveStatus => Status ?? (Streaming ? AiPartStatus.Running : null);

    private string? StatusName => EffectiveStatus?.ToDataValue();

    private string? Classes => MergeClass("cn-message-content flex w-full min-w-0 flex-col wrap-break-word");
}
