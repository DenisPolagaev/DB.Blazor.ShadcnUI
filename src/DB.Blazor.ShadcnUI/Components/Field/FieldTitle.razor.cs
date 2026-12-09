using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class FieldTitle : ShadcnPart
{
    private string? Classes => MergeClass("cn-field-title flex w-fit items-center");
}
