using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DialogTrigger : ShadcnComponent
{
    [CascadingParameter] private Dialog? Root { get; set; }

    /// <summary>The control that opens the dialog (typically a <see cref="Button"/>).</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private Task OpenAsync() => Root?.ShowAsync() ?? Task.CompletedTask;
}
