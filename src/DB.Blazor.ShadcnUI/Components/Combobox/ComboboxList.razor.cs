using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ComboboxList : ShadcnPart
{
    [CascadingParameter] private IComboboxContext? Root { get; set; }

}
