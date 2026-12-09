using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SheetFooter : ShadcnPart
{
    private string? Classes => MergeClass("cn-sheet-footer mt-auto flex flex-col");
}
