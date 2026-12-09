using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ButtonGroupText : ShadcnPart
{
    private string? Classes => MergeClass("cn-button-group-text flex items-center [&_svg]:pointer-events-none");
}
