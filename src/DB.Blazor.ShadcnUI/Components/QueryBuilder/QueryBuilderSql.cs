using System.Globalization;
using System.Text;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Builds the parameterized SQL of a <see cref="QueryGroup"/> — the C# port of Dice's
/// <c>formatQuery</c>. Only active rules (see <see cref="QueryBuilderDefaults.IsRuleActive"/>) are
/// rendered; nested groups are parenthesized and a negated group or rule becomes <c>NOT (…)</c>.
/// </summary>
public static class QueryBuilderSql
{
    /// <summary>Formats <paramref name="query"/> as a WHERE expression with positional parameters.</summary>
    /// <param name="query">The group to render.</param>
    /// <param name="fields">The field definitions, used to resolve the column and the value type.</param>
    /// <param name="dialect">The SQL dialect; PostgreSQL by default.</param>
    public static QuerySqlResult Format(
        QueryGroup query,
        IEnumerable<QueryField> fields,
        QuerySqlDialect dialect = QuerySqlDialect.Postgres)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(fields);

        var parameters = new List<object?>();
        var sql = FormatGroup(query, fields as IReadOnlyList<QueryField> ?? [.. fields], dialect, parameters);
        return new QuerySqlResult(sql ?? string.Empty, parameters);
    }

    private static string? FormatGroup(
        QueryGroup group,
        IReadOnlyList<QueryField> fields,
        QuerySqlDialect dialect,
        List<object?> parameters)
    {
        var parts = new List<string>();
        foreach (var node in group.Rules)
        {
            if (node is QueryGroup nested)
            {
                if (FormatGroup(nested, fields, dialect, parameters) is { Length: > 0 } nestedSql)
                {
                    parts.Add($"({nestedSql})");
                }

                continue;
            }

            if (node is not QueryRule rule)
            {
                continue;
            }

            var field = FindField(fields, rule.FieldId);
            if (field is null || !QueryBuilderDefaults.IsRuleActive(rule, field))
            {
                continue;
            }

            if (FormatRule(rule, field, dialect, parameters) is { Length: > 0 } ruleSql)
            {
                parts.Add(ruleSql);
            }
        }

        if (parts.Count == 0)
        {
            return null;
        }

        var separator = group.LogicalOperator == QueryLogicalOperator.Or ? " OR " : " AND ";
        var sql = string.Join(separator, parts);
        return group.IsNegated ? $"NOT ({sql})" : sql;
    }

    private static string? FormatRule(
        QueryRule rule,
        QueryField field,
        QuerySqlDialect dialect,
        List<object?> parameters)
    {
        var column = QuoteIdentifier(field.Column ?? field.Id, dialect);
        var isText = field.Type is QueryFieldType.Text or QueryFieldType.Select or QueryFieldType.MultiSelect;

        if (rule.Operator is QueryOperator.IsEmpty or QueryOperator.IsNotEmpty)
        {
            if (isText)
            {
                return rule.Operator == QueryOperator.IsEmpty
                    ? $"({column} IS NULL OR {column} = '')"
                    : $"({column} IS NOT NULL AND {column} <> '')";
            }

            return rule.Operator == QueryOperator.IsEmpty
                ? $"{column} IS NULL"
                : $"{column} IS NOT NULL";
        }

        if (rule.Operator is QueryOperator.InArray or QueryOperator.NotInArray)
        {
            var values = rule.Values ?? [];
            if (values.Count == 0)
            {
                return null;
            }

            var list = string.Join(", ", values.Select(value => AddParameter(parameters, value, dialect)));
            return rule.Operator == QueryOperator.InArray
                ? $"{column} IN ({list})"
                : $"{column} NOT IN ({list})";
        }

        if (rule.Operator is QueryOperator.ILike or QueryOperator.NotILike)
        {
            var pattern = AddParameter(parameters, $"%{EscapeLike(rule.Value ?? string.Empty)}%", dialect);
            var negate = rule.Operator == QueryOperator.NotILike ? "NOT " : string.Empty;
            return dialect == QuerySqlDialect.Postgres
                ? $"{column} {negate}ILIKE {pattern} ESCAPE '!'"
                : $"LOWER({column}) {negate}LIKE LOWER({pattern}) ESCAPE '!'";
        }

        if (field.Type == QueryFieldType.Date)
        {
            return FormatDateRule(rule, column, dialect, parameters);
        }

        if (rule.Operator == QueryOperator.IsBetween)
        {
            var parts = new List<string>(2);
            if (IsFilled(rule.Value))
            {
                parts.Add($"{column} >= {AddParameter(parameters, ConvertValue(rule.Value, field.Type), dialect)}");
            }

            if (IsFilled(rule.Value2))
            {
                parts.Add($"{column} <= {AddParameter(parameters, ConvertValue(rule.Value2, field.Type), dialect)}");
            }

            return parts.Count switch
            {
                0 => null,
                1 => parts[0],
                _ => $"({string.Join(" AND ", parts)})",
            };
        }

        var symbol = rule.Operator switch
        {
            QueryOperator.Eq => "=",
            QueryOperator.Ne => "<>",
            QueryOperator.Lt => "<",
            QueryOperator.Lte => "<=",
            QueryOperator.Gt => ">",
            QueryOperator.Gte => ">=",
            _ => null,
        };

        if (symbol is null)
        {
            return null;
        }

        var value = AddParameter(parameters, ConvertValue(rule.Value, field.Type), dialect);
        return $"{column} {symbol} {value}";
    }

    private static string? FormatDateRule(
        QueryRule rule,
        string column,
        QuerySqlDialect dialect,
        List<object?> parameters)
    {
        if (rule.Operator == QueryOperator.IsBetween)
        {
            var parts = new List<string>(2);
            if (IsFilled(rule.Value))
            {
                parts.Add($"{column} >= {AddParameter(parameters, rule.Value, dialect)}");
            }

            if (NextDay(rule.Value2) is { } nextDay)
            {
                parts.Add($"{column} < {AddParameter(parameters, nextDay, dialect)}");
            }

            return parts.Count switch
            {
                0 => null,
                1 => parts[0],
                _ => $"({string.Join(" AND ", parts)})",
            };
        }

        if (!IsFilled(rule.Value))
        {
            return null;
        }

        var day = rule.Value!;
        var next = NextDay(day) ?? day;
        return rule.Operator switch
        {
            QueryOperator.Eq => $"({column} >= {AddParameter(parameters, day, dialect)} AND {column} < {AddParameter(parameters, next, dialect)})",
            QueryOperator.Ne => $"({column} < {AddParameter(parameters, day, dialect)} OR {column} >= {AddParameter(parameters, next, dialect)})",
            QueryOperator.Lt => $"{column} < {AddParameter(parameters, day, dialect)}",
            QueryOperator.Lte => $"{column} < {AddParameter(parameters, next, dialect)}",
            QueryOperator.Gt => $"{column} >= {AddParameter(parameters, next, dialect)}",
            QueryOperator.Gte => $"{column} >= {AddParameter(parameters, day, dialect)}",
            _ => null,
        };
    }

    private static QueryField? FindField(IReadOnlyList<QueryField> fields, string id) =>
        fields.FirstOrDefault(field => string.Equals(field.Id, id, StringComparison.Ordinal));

    private static string QuoteIdentifier(string identifier, QuerySqlDialect dialect)
    {
        var quote = dialect == QuerySqlDialect.MySql ? '`' : '"';
        var replacement = new string(quote, 2);
        return string.Join(
            ".",
            identifier
                .Split('.')
                .Select(part => $"{quote}{part.Replace(quote.ToString(), replacement, StringComparison.Ordinal)}{quote}"));
    }

    private static string AddParameter(List<object?> parameters, object? value, QuerySqlDialect dialect)
    {
        parameters.Add(value);
        return dialect == QuerySqlDialect.Postgres ? $"${parameters.Count}" : "?";
    }

    private static object? ConvertValue(string? value, QueryFieldType type) => type switch
    {
        QueryFieldType.Number => double.TryParse(
            value,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var number)
            ? number
            : value,
        QueryFieldType.Boolean => string.Equals(value, "true", StringComparison.OrdinalIgnoreCase),
        _ => value,
    };

    private static string EscapeLike(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (character is '!' or '%' or '_')
            {
                builder.Append('!');
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    private static string? NextDay(string? value)
    {
        if (!DateTime.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out var date))
        {
            return null;
        }

        return date.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static bool IsFilled(string? value) => !string.IsNullOrWhiteSpace(value);
}
