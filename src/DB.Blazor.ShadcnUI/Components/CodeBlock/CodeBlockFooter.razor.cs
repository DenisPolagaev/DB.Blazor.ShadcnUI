using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CodeBlockFooter : ShadcnPart
{
    private string? Classes => MergeClass("cn-code-block-footer flex min-w-0 shrink-0 items-center");
}
