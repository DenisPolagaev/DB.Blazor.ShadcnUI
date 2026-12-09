using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class MessageFooter : ShadcnPart
{
    private string? Classes => MergeClass(
        "cn-message-footer flex max-w-full min-w-0 items-center group-data-[align=end]/message:justify-end");
}
