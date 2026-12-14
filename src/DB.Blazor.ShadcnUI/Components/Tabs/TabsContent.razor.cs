using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TabsContent<TItem> : ShadcnPart
{
    [CascadingParameter] private Tabs<TItem>? Owner { get; set; }

    /// <summary>The value this panel belongs to.</summary>
    [Parameter] public TItem? Value { get; set; }

    /// <summary>
    /// Mounts the panel only when it is active or has been visited. <c>false</c> (the default) keeps
    /// the original behaviour: every panel is rendered and inactive panels are hidden.
    /// </summary>
    [Parameter] public bool Lazy { get; set; }

    /// <summary>Always mounts the panel, even when it is inactive and lazy.</summary>
    [Parameter] public bool ForceMount { get; set; }

    /// <summary>
    /// Keeps a visited lazy panel mounted after the selection moves away. Without it a visited panel
    /// is recreated the next time it becomes active.
    /// </summary>
    [Parameter] public bool KeepMounted { get; set; }

    private bool Active => Owner?.IsActive(Value) ?? false;

    private bool Closed => Owner?.IsClosed(Value) ?? false;

    private bool Mounted =>
        !Closed
        && (!Lazy
            || ForceMount
            || Active
            || (KeepMounted && Owner?.HasVisited(Value) == true));

    protected override void OnParametersSet()
    {
        if (Active)
        {
            Owner?.MarkVisited(Value);
        }

        // A lazy panel that has never been visited is not in the document; the root uses this to
        // keep the trigger's aria-controls from pointing at an element that does not exist.
        Owner?.SetPanelMounted(Value, Mounted);
    }

    /// <inheritdoc />
    public void Dispose() => Owner?.ForgetPanel(Value);

    private string? Classes => MergeClass("cn-tabs-content flex-1 outline-none");
}
