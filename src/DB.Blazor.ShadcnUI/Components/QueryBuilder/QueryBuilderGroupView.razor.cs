using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QueryBuilderGroupView : ShadcnComponent
{
    private QueryLogicalOperator _logical;

    /// <summary>The cascading query builder root.</summary>
    [CascadingParameter] private QueryBuilderBase Parent { get; set; } = default!;

    /// <summary>The group rendered by this view.</summary>
    [Parameter, EditorRequired] public QueryGroup Group { get; set; } = default!;

    /// <summary>Zero for the root, one for the first nested level, and so on.</summary>
    [Parameter] public int Depth { get; set; }

    private string CombinatorValue => _logical == QueryLogicalOperator.And ? "and" : "or";

    private string CombinatorLabel => $"Combinator for group {Depth}";

    private string? Classes =>
        MergeClass(Depth == 0
            ? "cn-query-builder-group flex w-full flex-col gap-2"
            : "cn-query-builder-group mt-1 flex w-full flex-col gap-2 rounded-md border border-border/60 bg-muted/30 p-2 transition-colors");

    private string NegateClasses =>
        "cn-query-builder-negate inline-flex h-7 items-center rounded-md border px-2 text-xs font-medium outline-none transition-colors focus-visible:ring-2 focus-visible:ring-ring disabled:cursor-not-allowed disabled:opacity-50 " +
        (Group.IsNegated
            ? "border-destructive bg-destructive/10 text-destructive"
            : "border-input bg-transparent text-muted-foreground hover:bg-accent hover:text-accent-foreground");

    private static string ActionClasses =>
        "cn-query-builder-action inline-flex h-7 items-center gap-1 rounded-md border border-input bg-transparent px-2 text-xs font-medium outline-none transition-colors hover:bg-accent hover:text-accent-foreground focus-visible:ring-2 focus-visible:ring-ring disabled:cursor-not-allowed disabled:opacity-50";

    private static string RemoveClasses =>
        "cn-query-builder-remove inline-flex size-7 items-center justify-center rounded-md border border-input bg-transparent text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-destructive focus-visible:ring-2 focus-visible:ring-ring disabled:cursor-not-allowed disabled:opacity-50";

    /// <inheritdoc />
    protected override void OnParametersSet() => _logical = Group.LogicalOperator;

    private async Task HandleCombinatorChangedAsync(ChangeEventArgs args)
    {
        var value = args.Value?.ToString();
        var next = string.Equals(value, "or", StringComparison.OrdinalIgnoreCase)
            ? QueryLogicalOperator.Or
            : QueryLogicalOperator.And;

        if (next == _logical)
        {
            return;
        }

        _logical = next;
        await Parent.SetLogicalOperatorAsync(Group, next);
    }

    private Task ToggleNegateAsync() => Parent.ToggleNegationAsync(Group);

    private Task AddRuleAsync() => Parent.AddRuleAsync(Group);

    private Task AddGroupAsync() => Parent.AddGroupAsync(Group, Depth);

    private Task RemoveAsync() => Parent.RemoveNodeAsync(Group);
}
