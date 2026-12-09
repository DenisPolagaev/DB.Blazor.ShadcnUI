using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SelectScrollUpButton : ShadcnComponent
{
    private string? Classes => MergeClass("cn-select-scroll-up-button");

    private string? Styles => StyleWith("display: none");
}
