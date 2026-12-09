using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NativeSelectOptGroup : ShadcnPart
{
    /// <summary>The visible group label.</summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>Disables every option in the group.</summary>
    [Parameter] public bool Disabled { get; set; }

    private string? Classes => MergeClass("bg-[Canvas] text-[CanvasText]");
}
