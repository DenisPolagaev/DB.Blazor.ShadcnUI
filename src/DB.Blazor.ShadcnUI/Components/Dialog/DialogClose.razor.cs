using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DialogClose : ShadcnComponent
{
    [CascadingParameter] private Dialog? Root { get; set; }

    /// <summary>Content of the close control (usually a <see cref="Button"/>).</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private Task CloseAsync() => Root?.CloseAsync() ?? Task.CompletedTask;
}
