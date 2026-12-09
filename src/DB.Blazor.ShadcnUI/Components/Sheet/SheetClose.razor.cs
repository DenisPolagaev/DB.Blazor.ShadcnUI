using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SheetClose : ShadcnPart
{
    [CascadingParameter] private Sheet? Root { get; set; }

    private Task CloseAsync() => Root?.CloseAsync() ?? Task.CompletedTask;
}
