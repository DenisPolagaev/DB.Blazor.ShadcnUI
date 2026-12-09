using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DialogFooter : ShadcnPart
{
    [CascadingParameter] private Dialog? Root { get; set; }

    /// <summary>Renders a shadcn "Close" outline button (shadcn's <c>showCloseButton</c>).</summary>
    [Parameter] public bool ShowCloseButton { get; set; }

    private Task CloseAsync() => Root?.CloseAsync() ?? Task.CompletedTask;

    private string? Classes => MergeClass("cn-dialog-footer flex flex-col-reverse gap-2 sm:flex-row sm:justify-end");
}
