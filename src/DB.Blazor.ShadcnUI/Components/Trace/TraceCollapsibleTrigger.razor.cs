using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TraceCollapsibleTrigger : ShadcnComponent
{
    [CascadingParameter] private Collapsible? Owner { get; set; }

    /// <summary>The trigger label, usually a <see cref="TraceLine"/>.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(
        "cn-trace-collapsible-trigger group/trace-collapsible-trigger flex w-fit max-w-full min-w-0 " +
        "cursor-pointer items-center text-left text-muted-foreground transition-colors outline-none " +
        "hover:text-foreground has-[[data-status=error]]:text-destructive");

    private Task ToggleAsync() => Owner?.ToggleAsync() ?? Task.CompletedTask;
}
