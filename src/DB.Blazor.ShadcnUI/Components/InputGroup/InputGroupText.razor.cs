using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class InputGroupText : ShadcnPart
{
    private string? Classes => MergeClass("cn-input-group-text flex items-center [&_svg]:pointer-events-none");
}
