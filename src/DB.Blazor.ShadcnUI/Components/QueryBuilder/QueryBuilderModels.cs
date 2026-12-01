namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The kind of value a <see cref="QueryField"/> holds.</summary>
public enum QueryFieldType
{
    /// <summary>Free text, filtered with <see cref="QueryOperator.ILike"/> by default.</summary>
    Text,
    /// <summary>A numeric value.</summary>
    Number,
    /// <summary>An ISO date (<c>yyyy-MM-dd</c>).</summary>
    Date,
    /// <summary><c>true</c> or <c>false</c>.</summary>
    Boolean,
    /// <summary>One value out of <see cref="QueryField.Values"/>.</summary>
    Select,
    /// <summary>Any number of values out of <see cref="QueryField.Values"/>.</summary>
    MultiSelect,
}

/// <summary>How a <see cref="QueryRule"/> compares the field with its value.</summary>
public enum QueryOperator
{
    /// <summary>Case-insensitive contains.</summary>
    ILike,
    /// <summary>Case-insensitive does not contain.</summary>
    NotILike,
    /// <summary>Equal.</summary>
    Eq,
    /// <summary>Not equal.</summary>
    Ne,
    /// <summary>Less than.</summary>
    Lt,
    /// <summary>Less than or equal.</summary>
    Lte,
    /// <summary>Greater than.</summary>
    Gt,
    /// <summary>Greater than or equal.</summary>
    Gte,
    /// <summary>Inclusive range between <see cref="QueryRule.Value"/> and <see cref="QueryRule.Value2"/>.</summary>
    IsBetween,
    /// <summary>Any of <see cref="QueryRule.Values"/>.</summary>
    InArray,
    /// <summary>None of <see cref="QueryRule.Values"/>.</summary>
    NotInArray,
    /// <summary>The field is null or an empty string.</summary>
    IsEmpty,
    /// <summary>The field is neither null nor an empty string.</summary>
    IsNotEmpty,
}

/// <summary>How the conditions of a <see cref="QueryGroup"/> are combined.</summary>
public enum QueryLogicalOperator
{
    /// <summary>Every condition must match.</summary>
    And,
    /// <summary>At least one condition must match.</summary>
    Or,
}

/// <summary>The SQL dialect used by <see cref="QueryBuilderSql"/>.</summary>
public enum QuerySqlDialect
{
    /// <summary>PostgreSQL: double-quoted identifiers and <c>$1</c> parameters.</summary>
    Postgres,
    /// <summary>MySQL: backtick identifiers and <c>?</c> parameters.</summary>
    MySql,
    /// <summary>SQLite: double-quoted identifiers and <c>?</c> parameters.</summary>
    Sqlite,
}

/// <summary>One selectable value of a <see cref="QueryField"/>.</summary>
public sealed class QueryFieldOption
{
    /// <summary>The text rendered for the option.</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>The value stored by a rule.</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>Optional icon: a <see cref="Microsoft.AspNetCore.Components.RenderFragment"/> or text.</summary>
    public object? Icon { get; set; }

    /// <summary>Consumer payload; the component never reads it.</summary>
    public object? Data { get; set; }
}

/// <summary>
/// One field of a <see cref="QueryBuilderBase"/>: its id, label, value type and optional static or
/// lazily loaded values.
/// </summary>
public sealed class QueryField
{
    /// <summary>Stable identifier stored by <see cref="QueryRule.FieldId"/>.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The text rendered in the field picker.</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>The kind of value the field accepts.</summary>
    public QueryFieldType Type { get; set; }

    /// <summary>The SQL column; defaults to <see cref="Id"/>.</summary>
    public string? Column { get; set; }

    /// <summary>The operators offered for the field; defaults to the operators of <see cref="Type"/>.</summary>
    public IReadOnlyList<QueryOperator>? Operators { get; set; }

    /// <summary>Static values for <see cref="QueryFieldType.Select"/> and <see cref="QueryFieldType.MultiSelect"/>.</summary>
    public IReadOnlyList<QueryFieldOption>? Values { get; set; }

    /// <summary>
    /// Loads the selectable values once, for a field whose options are not known up front (for
    /// example a list of projects fetched from the server).
    /// </summary>
    public Func<CancellationToken, Task<IReadOnlyList<QueryFieldOption>>>? Lookup { get; set; }

    /// <summary>Placeholder of the free-text value input.</summary>
    public string? Placeholder { get; set; }
}

/// <summary>One node of a <see cref="QueryGroup"/>: a rule or a nested group.</summary>
public abstract class QueryNode
{
    /// <summary>Stable identifier used by the renderer and the mutation helpers.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Negates this rule or the whole subtree of a group.</summary>
    public bool IsNegated { get; set; }

    /// <summary>Creates a deep copy of the node.</summary>
    /// <returns>A node that can be mutated without touching the original.</returns>
    public abstract QueryNode Clone();
}

/// <summary>One comparison inside a <see cref="QueryGroup"/>.</summary>
public sealed class QueryRule : QueryNode
{
    /// <summary>The id of the <see cref="QueryField"/> this rule filters.</summary>
    public string FieldId { get; set; } = string.Empty;

    /// <summary>The comparison operator.</summary>
    public QueryOperator Operator { get; set; }

    /// <summary>The first value; the only value unless the operator is <see cref="QueryOperator.IsBetween"/>.</summary>
    public string? Value { get; set; }

    /// <summary>The upper bound of <see cref="QueryOperator.IsBetween"/>.</summary>
    public string? Value2 { get; set; }

    /// <summary>The values of <see cref="QueryOperator.InArray"/> and <see cref="QueryOperator.NotInArray"/>.</summary>
    public IReadOnlyList<string>? Values { get; set; }

    /// <inheritdoc />
    public override QueryNode Clone() => new QueryRule
    {
        Id = Id,
        IsNegated = IsNegated,
        FieldId = FieldId,
        Operator = Operator,
        Value = Value,
        Value2 = Value2,
        Values = Values is null ? null : [.. Values],
    };
}

/// <summary>A nested AND/OR group of rules and subgroups.</summary>
public sealed class QueryGroup : QueryNode
{
    /// <summary>How <see cref="Rules"/> are combined.</summary>
    public QueryLogicalOperator LogicalOperator { get; set; } = QueryLogicalOperator.And;

    /// <summary>The rules and nested groups, in render order.</summary>
    public List<QueryNode> Rules { get; set; } = [];

    /// <summary>Read-only alias of <see cref="Rules"/> for consumers that prefer the Dice name.</summary>
    public IReadOnlyList<QueryNode> Conditions => Rules;

    /// <inheritdoc />
    public override QueryNode Clone()
    {
        var clone = new QueryGroup
        {
            Id = Id,
            IsNegated = IsNegated,
            LogicalOperator = LogicalOperator,
        };

        foreach (var rule in Rules)
        {
            clone.Rules.Add(rule.Clone());
        }

        return clone;
    }
}

/// <summary>The parameterized SQL produced by <see cref="QueryBuilderSql"/>.</summary>
/// <param name="Sql">The WHERE expression, without the <c>WHERE</c> keyword; empty when no rule is active.</param>
/// <param name="Parameters">The values of the positional parameters, in placeholder order.</param>
public sealed record QuerySqlResult(string Sql, IReadOnlyList<object?> Parameters);

/// <summary>The default operator list, labels and factories used by <see cref="QueryBuilderBase"/>.</summary>
public static class QueryBuilderDefaults
{
    private static readonly IReadOnlyDictionary<QueryFieldType, IReadOnlyList<QueryOperator>> OperatorsByType =
        new Dictionary<QueryFieldType, IReadOnlyList<QueryOperator>>
        {
            [QueryFieldType.Text] =
            [
                QueryOperator.ILike,
                QueryOperator.NotILike,
                QueryOperator.Eq,
                QueryOperator.Ne,
                QueryOperator.IsEmpty,
                QueryOperator.IsNotEmpty,
            ],
            [QueryFieldType.Number] =
            [
                QueryOperator.Eq,
                QueryOperator.Ne,
                QueryOperator.Lt,
                QueryOperator.Lte,
                QueryOperator.Gt,
                QueryOperator.Gte,
                QueryOperator.IsBetween,
                QueryOperator.IsEmpty,
                QueryOperator.IsNotEmpty,
            ],
            [QueryFieldType.Date] =
            [
                QueryOperator.Eq,
                QueryOperator.Ne,
                QueryOperator.Lt,
                QueryOperator.Gt,
                QueryOperator.Lte,
                QueryOperator.Gte,
                QueryOperator.IsBetween,
                QueryOperator.IsEmpty,
                QueryOperator.IsNotEmpty,
            ],
            [QueryFieldType.Boolean] = [QueryOperator.Eq, QueryOperator.Ne],
            [QueryFieldType.Select] =
            [
                QueryOperator.Eq,
                QueryOperator.Ne,
                QueryOperator.InArray,
                QueryOperator.NotInArray,
                QueryOperator.IsEmpty,
                QueryOperator.IsNotEmpty,
            ],
            [QueryFieldType.MultiSelect] =
            [
                QueryOperator.InArray,
                QueryOperator.NotInArray,
                QueryOperator.IsEmpty,
                QueryOperator.IsNotEmpty,
            ],
        };

    private static readonly IReadOnlyDictionary<QueryOperator, string> Labels =
        new Dictionary<QueryOperator, string>
        {
            [QueryOperator.ILike] = "contains",
            [QueryOperator.NotILike] = "does not contain",
            [QueryOperator.Eq] = "is",
            [QueryOperator.Ne] = "is not",
            [QueryOperator.Lt] = "is less than",
            [QueryOperator.Lte] = "is at most",
            [QueryOperator.Gt] = "is greater than",
            [QueryOperator.Gte] = "is at least",
            [QueryOperator.IsBetween] = "is between",
            [QueryOperator.InArray] = "is any of",
            [QueryOperator.NotInArray] = "is none of",
            [QueryOperator.IsEmpty] = "is empty",
            [QueryOperator.IsNotEmpty] = "is not empty",
        };

    private static readonly IReadOnlyDictionary<QueryOperator, string> DateLabels =
        new Dictionary<QueryOperator, string>
        {
            [QueryOperator.Lt] = "is before",
            [QueryOperator.Lte] = "is on or before",
            [QueryOperator.Gt] = "is after",
            [QueryOperator.Gte] = "is on or after",
        };

    /// <summary>The operators valid for <paramref name="field"/>.</summary>
    /// <param name="field">The field definition.</param>
    public static IReadOnlyList<QueryOperator> OperatorsFor(QueryField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return field.Operators is { Count: > 0 } ? field.Operators : OperatorsByType[field.Type];
    }

    /// <summary>The label of <paramref name="operator"/> in the context of <paramref name="type"/>.</summary>
    /// <param name="operator">The operator.</param>
    /// <param name="type">The field type; dates use "before"/"after" instead of "less"/"greater".</param>
    public static string OperatorLabel(QueryOperator @operator, QueryFieldType type = QueryFieldType.Text) =>
        type == QueryFieldType.Date && DateLabels.TryGetValue(@operator, out var dateLabel)
            ? dateLabel
            : Labels[@operator];

    /// <summary>Creates a rule for <paramref name="field"/> with its default operator and value.</summary>
    /// <param name="field">The field definition.</param>
    public static QueryRule CreateRule(QueryField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var rule = new QueryRule
        {
            Id = ShadcnId.New("query-rule"),
            FieldId = field.Id,
            Operator = OperatorsFor(field)[0],
        };

        ApplyDefaultValue(rule, field);
        return rule;
    }

    /// <summary>Creates an empty group with a generated id.</summary>
    /// <param name="logicalOperator">How the conditions combine.</param>
    public static QueryGroup CreateGroup(QueryLogicalOperator logicalOperator = QueryLogicalOperator.And) =>
        new()
        {
            Id = ShadcnId.New("query-group"),
            LogicalOperator = logicalOperator,
        };

    /// <summary>Gives <paramref name="rule"/> the value shape its operator expects.</summary>
    /// <param name="rule">The rule to update.</param>
    /// <param name="field">The field the rule filters.</param>
    public static void ApplyDefaultValue(QueryRule rule, QueryField field)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(field);

        rule.Value = null;
        rule.Value2 = null;
        rule.Values = null;

        switch (rule.Operator)
        {
            case QueryOperator.IsEmpty:
            case QueryOperator.IsNotEmpty:
                return;
            case QueryOperator.IsBetween:
                rule.Value = string.Empty;
                rule.Value2 = string.Empty;
                return;
            case QueryOperator.InArray:
            case QueryOperator.NotInArray:
                rule.Values = [];
                return;
        }

        if (field.Type == QueryFieldType.Boolean)
        {
            rule.Value = "true";
        }
        else
        {
            rule.Value = string.Empty;
        }
    }

    /// <summary>True when the rule has enough data to take part in a filter or in SQL.</summary>
    /// <param name="rule">The rule to inspect.</param>
    /// <param name="field">The field the rule filters.</param>
    public static bool IsRuleActive(QueryRule rule, QueryField? field)
    {
        ArgumentNullException.ThrowIfNull(rule);

        if (field is null || !OperatorsFor(field).Contains(rule.Operator))
        {
            return false;
        }

        return rule.Operator switch
        {
            QueryOperator.IsEmpty or QueryOperator.IsNotEmpty => true,
            QueryOperator.IsBetween => IsFilled(rule.Value) || IsFilled(rule.Value2),
            QueryOperator.InArray or QueryOperator.NotInArray => rule.Values is { Count: > 0 },
            _ when field.Type == QueryFieldType.Number =>
                IsFilled(rule.Value) && double.TryParse(
                    rule.Value,
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var number)
                && double.IsFinite(number),
            _ => IsFilled(rule.Value),
        };
    }

    private static bool IsFilled(string? value) => !string.IsNullOrWhiteSpace(value);
}
