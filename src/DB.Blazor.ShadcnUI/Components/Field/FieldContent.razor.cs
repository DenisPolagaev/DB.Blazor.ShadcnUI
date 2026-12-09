using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class FieldContent : ShadcnPart
{
    private string? Classes => MergeClass("cn-field-content group/field-content flex flex-1 flex-col leading-snug");
}
