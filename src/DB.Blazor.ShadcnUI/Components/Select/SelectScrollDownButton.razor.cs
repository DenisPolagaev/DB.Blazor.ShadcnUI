using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SelectScrollDownButton : ShadcnComponent
{
    private string? Classes => MergeClass("cn-select-scroll-down-button");

    private string? Styles => StyleWith("display: none");
}
