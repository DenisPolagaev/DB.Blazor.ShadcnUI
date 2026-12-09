using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TraceCollapsible : ShadcnComponent
{
    /// <summary>
    /// Controlled open state. Pair it with <see cref="OpenChanged"/>; without the callback the
    /// collapsible is uncontrolled and starts at <see cref="DefaultOpen"/>.
    /// </summary>
    [Parameter] public bool Open { get; set; }

    /// <summary>Open change callback (<c>@bind-Open</c>).</summary>
    [Parameter] public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Initial state of the uncontrolled collapsible.</summary>
    [Parameter] public bool DefaultOpen { get; set; }

    /// <summary>Disables the trigger.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>The trigger and the animated content.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-trace-collapsible flex w-full min-w-0 flex-col");
}
