using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class DropdownMenuSubTrigger : ShadcnComponent
{
    [CascadingParameter] private DropdownMenuSub? Owner { get; set; }

    /// <summary>Indents the item to line up with items that have an indicator.</summary>
    [Parameter] public bool Inset { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private Task ToggleAsync() => Owner?.ToggleAsync() ?? Task.CompletedTask;

    private Task OpenAsync() => Owner?.ShowAsync() ?? Task.CompletedTask;

    private Task HandleKeyDownAsync(KeyboardEventArgs args) =>
        args.Key is "Enter" or " " ? ToggleAsync() : Task.CompletedTask;

    private void ScheduleClose() => Owner?.ScheduleClose();

    private string? Classes => MergeClass("cn-dropdown-menu-sub-trigger flex cursor-default items-center outline-hidden select-none [&_svg]:pointer-events-none [&_svg]:shrink-0");
}
