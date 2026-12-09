using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SheetTrigger : ShadcnPart
{
    [CascadingParameter] private Sheet? Root { get; set; }

    private Task OpenAsync() => Root?.ShowAsync() ?? Task.CompletedTask;
}
