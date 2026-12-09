using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DialogClose : ShadcnPart
{
    [CascadingParameter] private Dialog? Root { get; set; }

    private Task CloseAsync() => Root?.CloseAsync() ?? Task.CompletedTask;
}
