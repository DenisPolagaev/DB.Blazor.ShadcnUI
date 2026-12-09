using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SheetHeader : ShadcnPart
{
    private string? Classes => MergeClass("cn-sheet-header flex flex-col");
}
