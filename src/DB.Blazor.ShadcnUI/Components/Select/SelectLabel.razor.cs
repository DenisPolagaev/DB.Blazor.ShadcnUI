using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SelectLabel : ShadcnPart
{
    [CascadingParameter] private SelectGroup? Group { get; set; }

    private string? Classes => MergeClass("cn-select-label");
}
