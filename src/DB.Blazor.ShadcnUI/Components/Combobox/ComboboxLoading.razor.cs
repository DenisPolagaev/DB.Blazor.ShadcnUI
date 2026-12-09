using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ComboboxLoading : ShadcnPart
{
    [CascadingParameter] private IComboboxContext? Root { get; set; }

    /// <summary>The loading label; localized “Loading” when omitted.</summary>
    [Parameter] public string? Text { get; set; }

    private string? Classes => MergeClass(
        "cn-combobox-loading text-muted-foreground flex items-center gap-2 px-2 py-1.5 text-sm");
}
