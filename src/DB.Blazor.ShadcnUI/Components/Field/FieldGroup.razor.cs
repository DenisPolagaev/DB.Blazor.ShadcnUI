using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class FieldGroup : ShadcnPart
{
    private string? Classes => MergeClass("cn-field-group group/field-group @container/field-group flex w-full flex-col");
}
