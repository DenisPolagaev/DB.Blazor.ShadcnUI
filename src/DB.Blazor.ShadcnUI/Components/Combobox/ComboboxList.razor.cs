using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ComboboxList : ShadcnComponent
{
    [CascadingParameter] private IComboboxContext? Root { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }
}
