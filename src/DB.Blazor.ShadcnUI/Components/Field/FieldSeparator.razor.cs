using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class FieldSeparator : ShadcnPart
{
    private string? Classes => MergeClass("cn-field-separator relative");
}
