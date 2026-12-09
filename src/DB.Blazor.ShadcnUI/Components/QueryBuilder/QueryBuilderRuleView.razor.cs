using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QueryBuilderRuleView : ShadcnComponent
{
    /// <summary>The cascading query builder root.</summary>
    [CascadingParameter] private QueryBuilderBase Parent { get; set; } = default!;

    /// <summary>The rule rendered by this view.</summary>
    [Parameter, EditorRequired] public QueryRule Rule { get; set; } = default!;

    private QueryField? Field => Parent.Field(Rule.FieldId);

    private IReadOnlyList<QueryFieldOption> Options =>
        Field is null ? [] : Parent.OptionsFor(Field);

    private IReadOnlyList<QueryOperator> Operators =>
        Field is null ? [] : QueryBuilderDefaults.OperatorsFor(Field);

    private string OperatorValue => OperatorValueOf(Rule.Operator);

    private string RuleLabel => $"Rule {Rule.FieldId}";

    private bool IsBetween => Rule.Operator == QueryOperator.IsBetween;

    private bool IsList => Rule.Operator is QueryOperator.InArray or QueryOperator.NotInArray;

    private bool IsEmptyOperator => Rule.Operator is QueryOperator.IsEmpty or QueryOperator.IsNotEmpty;

    private string InputType => Field?.Type switch
    {
        QueryFieldType.Number => "number",
        QueryFieldType.Date => "date",
        _ => "text",
    };

    private int ListSize => Math.Clamp(Options.Count, 1, 4);

    private string? Classes =>
        MergeClass("cn-query-builder-rule flex flex-wrap items-center gap-1.5 rounded-md border border-border/60 bg-background p-1.5 transition-colors");

    private static string PickerClasses =>
        "cn-query-builder-picker h-8 max-w-48 min-w-24 rounded-sm border border-input bg-transparent px-2 text-sm outline-none transition-colors focus-visible:ring-2 focus-visible:ring-ring disabled:cursor-not-allowed disabled:opacity-50";

    private static string InputClasses =>
        "cn-query-builder-input h-8 w-36 rounded-sm border border-input bg-transparent px-2 text-sm outline-none transition-colors placeholder:text-muted-foreground focus-visible:ring-2 focus-visible:ring-ring disabled:cursor-not-allowed disabled:opacity-50";

    private static string ListClasses =>
        "cn-query-builder-value-list h-8 min-w-40 rounded-sm border border-input bg-transparent px-1 text-sm outline-none transition-colors focus-visible:ring-2 focus-visible:ring-ring disabled:cursor-not-allowed disabled:opacity-50";

    private static string RemoveClasses =>
        "cn-query-builder-remove inline-flex size-8 items-center justify-center rounded-sm border border-input bg-transparent text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-destructive focus-visible:ring-2 focus-visible:ring-ring disabled:cursor-not-allowed disabled:opacity-50";

    private static string OperatorValueOf(QueryOperator @operator)
    {
        var name = @operator.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    private static QueryOperator ParseOperator(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return QueryOperator.Eq;
        }

        return Enum.TryParse<QueryOperator>(value, ignoreCase: true, out var parsed)
            ? parsed
            : QueryOperator.Eq;
    }

    private bool IsSelected(string value) => Rule.Values?.Contains(value, StringComparer.Ordinal) == true;

    private Task HandleFieldChangedAsync(ChangeEventArgs args) =>
        Parent.SetFieldAsync(Rule, args.Value?.ToString());

    private Task HandleOperatorChangedAsync(ChangeEventArgs args) =>
        Parent.SetOperatorAsync(Rule, ParseOperator(args.Value?.ToString()));

    private Task HandleValueChangedAsync(ChangeEventArgs args) =>
        Parent.SetValueAsync(Rule, args.Value?.ToString());

    private Task HandleValue2ChangedAsync(ChangeEventArgs args) =>
        Parent.SetValue2Async(Rule, args.Value?.ToString());

    private Task HandleValuesChangedAsync(ChangeEventArgs args)
    {
        var values = args.Value switch
        {
            string[] array => array,
            IEnumerable<string> sequence => sequence.ToArray(),
            string single when !string.IsNullOrEmpty(single) => [single],
            _ => [],
        };

        return Parent.SetValuesAsync(Rule, values);
    }

    private Task RemoveAsync() => Parent.RemoveNodeAsync(Rule);
}
