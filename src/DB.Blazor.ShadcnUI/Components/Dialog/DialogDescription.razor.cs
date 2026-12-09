using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DialogDescription : ShadcnPart
{
    [CascadingParameter] private Dialog? Root { get; set; }

    private string? Classes => MergeClass("cn-dialog-description");
}
