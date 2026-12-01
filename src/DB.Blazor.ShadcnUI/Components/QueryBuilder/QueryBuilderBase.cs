using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Base of <see cref="QueryBuilder{TItem}"/>: the data-driven, arbitrarily nested AND/OR filter tree
/// with typed fields, operators, values and an optional parameterized SQL preview.
/// </summary>
/// <remarks>
/// <para>
/// The tree is the <see cref="QueryGroup"/> model: every <see cref="QueryGroup"/> combines its
/// <see cref="QueryGroup.Rules"/> with <see cref="QueryGroup.LogicalOperator"/> and can negate the
/// whole subtree; every <see cref="QueryRule"/> compares a <see cref="QueryField"/> through a
/// <see cref="QueryOperator"/>. Groups nest until <see cref="MaxDepth"/> is reached.
/// </para>
/// <para>
/// State is controlled when <see cref="Value"/> is supplied: every edit clones the tree, mutates the
/// clone and raises <see cref="ValueChanged"/> with it, so the consumer's instance is never modified
/// in place. Without a callback the builder keeps the clone internally.
/// </para>
/// </remarks>
public abstract class QueryBuilderBase : ShadcnComponent
{
    private QueryGroup? _valueReference;
    private bool _initialized;
    protected QueryGroup _current = QueryBuilderDefaults.CreateGroup();
    private readonly Dictionary<string, IReadOnlyList<QueryFieldOption>> _lookups = new(StringComparer.Ordinal);
    private readonly HashSet<string> _lookupStarted = new(StringComparer.Ordinal);

    /// <summary>The field definitions offered by the builder.</summary>
    [Parameter]
    public IReadOnlyList<QueryField> Fields { get; set; } = [];

    /// <summary>The controlled query tree. Use <c>@bind-Value</c>.</summary>
    [Parameter]
    public QueryGroup? Value { get; set; }

    /// <summary>Raised with a new tree after every edit.</summary>
    [Parameter]
    public EventCallback<QueryGroup> ValueChanged { get; set; }

    /// <summary>How many nested groups the user may add; the root group is depth zero.</summary>
    [Parameter]
    public int MaxDepth { get; set; } = 2;

    /// <summary>Shows the "Add group" action; set to <c>false</c> for a flat rule list.</summary>
    [Parameter]
    public bool AllowGroups { get; set; } = true;

    /// <summary>Shows the "Not" toggle on every group header.</summary>
    [Parameter]
    public bool ShowNot { get; set; } = true;

    /// <summary>Accessible name of the builder root; localizes to "Query builder" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Disables every picker and action.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Renders the parameterized SQL of the active rules under the tree.</summary>
    [Parameter]
    public bool SqlPreview { get; set; }

    /// <summary>The SQL dialect of <see cref="SqlPreview"/>.</summary>
    [Parameter]
    public QuerySqlDialect Dialect { get; set; } = QuerySqlDialect.Postgres;

    /// <summary>Expression for validation messages and <c>aria-invalid</c> inside an <c>EditForm</c>.</summary>
    [Parameter]
    public System.Linq.Expressions.Expression<Func<QueryGroup?>>? ValueExpression { get; set; }

    /// <summary>Pre-formatted SQL shown by <see cref="SqlPreview"/>.</summary>
    public QuerySqlResult Sql => QueryBuilderSql.Format(_current, Fields, Dialect);

    /// <inheritdoc />
    protected override string SlotName => "query-builder";

    /// <summary>The tree currently rendered.</summary>
    public QueryGroup Current => _current;

    protected string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Query builder");

    protected string? Classes => MergeClass("cn-query-builder flex w-full flex-col gap-3 text-sm outline-none");

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!_initialized || !ReferenceEquals(_valueReference, Value))
        {
            _initialized = true;
            _valueReference = Value;
            _current = (Value?.Clone() as QueryGroup) ?? CreateInitialGroup();
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (Fields.Count == 0)
        {
            return;
        }

        foreach (var field in Fields)
        {
            if (field.Lookup is null || _lookupStarted.Contains(field.Id))
            {
                continue;
            }

            _lookupStarted.Add(field.Id);
            try
            {
                var values = await field.Lookup(CancellationToken.None);
                _lookups[field.Id] = values ?? [];
            }
            catch (Exception)
            {
                // A failed lookup leaves an empty list; the consumer owns reporting the failure.
                _lookups[field.Id] = [];
            }

            await InvokeAsync(StateHasChanged);
        }
    }

    /// <summary>The selectable values of <paramref name="field"/>: static options or the async lookup result.</summary>
    /// <param name="field">The field definition.</param>
    public IReadOnlyList<QueryFieldOption> OptionsFor(QueryField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (field.Values is { Count: > 0 })
        {
            return field.Values;
        }

        if (_lookups.TryGetValue(field.Id, out var lookedUp))
        {
            return lookedUp;
        }

        return field.Type == QueryFieldType.Boolean
            ? [new() { Label = "True", Value = "true" }, new() { Label = "False", Value = "false" }]
            : [];
    }

    /// <summary>Resolves the field with <paramref name="fieldId"/>; <c>null</c> when it disappeared.</summary>
    /// <param name="fieldId">The field id.</param>
    public QueryField? Field(string? fieldId) =>
        fieldId is null
            ? null
            : Fields.FirstOrDefault(field => string.Equals(field.Id, fieldId, StringComparison.Ordinal));

    internal bool CanAddGroup(int depth) => AllowGroups && depth < MaxDepth;

    internal async Task SetFieldAsync(QueryRule rule, string? fieldId)
    {
        if (Disabled || fieldId is null)
        {
            return;
        }

        var field = Field(fieldId);
        if (field is null)
        {
            return;
        }

        await MutateNodeAsync(rule.Id, node =>
        {
            if (node is not QueryRule target || string.Equals(target.FieldId, fieldId, StringComparison.Ordinal))
            {
                return;
            }

            var previousField = Field(target.FieldId);
            var operators = QueryBuilderDefaults.OperatorsFor(field);
            target.FieldId = fieldId;

            if (previousField is null || previousField.Type != field.Type || !operators.Contains(target.Operator))
            {
                target.Operator = operators[0];
                QueryBuilderDefaults.ApplyDefaultValue(target, field);
                return;
            }

            if (field.Type is not (QueryFieldType.Select or QueryFieldType.MultiSelect))
            {
                return;
            }

            // A select that kept the same type must drop values the new list does not offer.
            var allowed = OptionsFor(field).Select(option => option.Value).ToHashSet(StringComparer.Ordinal);
            if (target.Values is not null)
            {
                target.Values = [.. target.Values.Where(allowed.Contains)];
            }
            else if (target.Value is not null && !allowed.Contains(target.Value))
            {
                target.Value = allowed.FirstOrDefault() ?? string.Empty;
            }
        });
    }

    internal async Task SetOperatorAsync(QueryRule rule, QueryOperator @operator)
    {
        if (Disabled)
        {
            return;
        }

        var field = Field(rule.FieldId);
        if (field is null || !QueryBuilderDefaults.OperatorsFor(field).Contains(@operator))
        {
            return;
        }

        await MutateNodeAsync(rule.Id, node =>
        {
            if (node is not QueryRule target || target.Operator == @operator)
            {
                return;
            }

            var wasBetween = target.Operator == QueryOperator.IsBetween;
            var wasList = target.Operator is QueryOperator.InArray or QueryOperator.NotInArray;
            var isBetween = @operator == QueryOperator.IsBetween;
            var isList = @operator is QueryOperator.InArray or QueryOperator.NotInArray;
            var wasEmpty = target.Operator is QueryOperator.IsEmpty or QueryOperator.IsNotEmpty;
            var isEmpty = @operator is QueryOperator.IsEmpty or QueryOperator.IsNotEmpty;

            target.Operator = @operator;
            if (isEmpty)
            {
                target.Value = null;
                target.Value2 = null;
                target.Values = null;
                return;
            }

            if (isBetween)
            {
                target.Value = wasBetween ? target.Value : string.Empty;
                target.Value2 = wasBetween ? target.Value2 : string.Empty;
                target.Values = null;
                return;
            }

            if (isList)
            {
                target.Values = wasList ? target.Values ?? [] : (wasEmpty ? [] : ToValues(target.Value));
                target.Value = null;
                target.Value2 = null;
                return;
            }

            target.Value = wasList
                ? target.Values?.FirstOrDefault() ?? string.Empty
                : wasBetween || wasEmpty
                    ? string.Empty
                    : target.Value ?? string.Empty;
            target.Value2 = null;
            target.Values = null;
        });
    }

    internal async Task SetValueAsync(QueryRule rule, string? value)
    {
        if (Disabled)
        {
            return;
        }

        await MutateNodeAsync(rule.Id, node =>
        {
            if (node is QueryRule target)
            {
                target.Value = value;
            }
        });
    }

    internal async Task SetValue2Async(QueryRule rule, string? value)
    {
        if (Disabled)
        {
            return;
        }

        await MutateNodeAsync(rule.Id, node =>
        {
            if (node is QueryRule target)
            {
                target.Value2 = value;
            }
        });
    }

    internal async Task SetValuesAsync(QueryRule rule, IReadOnlyList<string> values)
    {
        if (Disabled)
        {
            return;
        }

        await MutateNodeAsync(rule.Id, node =>
        {
            if (node is QueryRule target)
            {
                target.Values = [.. values];
            }
        });
    }

    internal async Task SetLogicalOperatorAsync(QueryGroup group, QueryLogicalOperator logicalOperator)
    {
        if (Disabled)
        {
            return;
        }

        await MutateNodeAsync(group.Id, node =>
        {
            if (node is QueryGroup target)
            {
                target.LogicalOperator = logicalOperator;
            }
        });
    }

    internal async Task ToggleNegationAsync(QueryGroup group)
    {
        if (Disabled || !ShowNot)
        {
            return;
        }

        await MutateNodeAsync(group.Id, node => node.IsNegated = !node.IsNegated);
    }

    internal async Task AddRuleAsync(QueryGroup group)
    {
        if (Disabled || Fields.Count == 0)
        {
            return;
        }

        await MutateNodeAsync(group.Id, node =>
        {
            if (node is QueryGroup target)
            {
                target.Rules.Add(QueryBuilderDefaults.CreateRule(Fields[0]));
            }
        });
    }

    internal async Task AddGroupAsync(QueryGroup group, int depth)
    {
        if (Disabled || !CanAddGroup(depth) || Fields.Count == 0)
        {
            return;
        }

        await MutateNodeAsync(group.Id, node =>
        {
            if (node is not QueryGroup target)
            {
                return;
            }

            var nested = QueryBuilderDefaults.CreateGroup();
            nested.Rules.Add(QueryBuilderDefaults.CreateRule(Fields[0]));
            target.Rules.Add(nested);
        });
    }

    internal async Task RemoveNodeAsync(QueryNode node)
    {
        if (Disabled || ReferenceEquals(node, _current))
        {
            return;
        }

        var next = (QueryGroup)_current.Clone();
        if (RemoveNode(next, node.Id))
        {
            await PublishAsync(next);
        }
    }

    internal string ParameterText(string? value, QueryField? field)
    {
        if (value is null)
        {
            return "null";
        }

        return field?.Type == QueryFieldType.Number && double.TryParse(
            value,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var number)
            ? number.ToString(CultureInfo.InvariantCulture)
            : value;
    }

    private QueryGroup CreateInitialGroup()
    {
        var root = QueryBuilderDefaults.CreateGroup();
        if (Fields.Count > 0)
        {
            root.Rules.Add(QueryBuilderDefaults.CreateRule(Fields[0]));
        }

        return root;
    }

    private static IReadOnlyList<string> ToValues(string? value) =>
        string.IsNullOrWhiteSpace(value) ? [] : [value];

    private async Task MutateNodeAsync(string id, Action<QueryNode> mutate)
    {
        var next = (QueryGroup)_current.Clone();
        var node = FindNode(next, id);
        if (node is null)
        {
            return;
        }

        mutate(node);
        await PublishAsync(next);
    }

    private async Task PublishAsync(QueryGroup next)
    {
        _current = next;
        await ValueChanged.InvokeAsync(next);
        await InvokeAsync(StateHasChanged);
    }

    private static QueryNode? FindNode(QueryGroup root, string id)
    {
        if (string.Equals(root.Id, id, StringComparison.Ordinal))
        {
            return root;
        }

        foreach (var node in root.Rules)
        {
            if (string.Equals(node.Id, id, StringComparison.Ordinal))
            {
                return node;
            }

            if (node is QueryGroup nested && FindNode(nested, id) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static bool RemoveNode(QueryGroup group, string id)
    {
        for (var index = 0; index < group.Rules.Count; index++)
        {
            var node = group.Rules[index];
            if (string.Equals(node.Id, id, StringComparison.Ordinal))
            {
                group.Rules.RemoveAt(index);
                return true;
            }

            if (node is QueryGroup nested && RemoveNode(nested, id))
            {
                return true;
            }
        }

        return false;
    }

    protected static string FormatParameter(object? value) => value switch
    {
        null => "null",
        string text => $"\"{text.Replace("\"", "\\\"", StringComparison.Ordinal)}\"",
        bool flag => flag ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "null",
    };
}
