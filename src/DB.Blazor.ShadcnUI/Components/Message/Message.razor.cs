using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Message : ShadcnComponent
{
    /// <summary><c>start</c> or <c>end</c>.</summary>
    [Parameter] public MessageAlign Align { get; set; } = MessageAlign.Start;

    /// <summary>Avatar, content and footer of the message.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-message group/message relative flex w-full min-w-0 data-[align=end]:flex-row-reverse");
}
