using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class FieldSet : ShadcnPart
{
    private string? Classes => MergeClass("cn-field-set flex flex-col");
}
