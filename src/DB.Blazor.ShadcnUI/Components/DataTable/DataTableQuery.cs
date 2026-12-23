using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Translates a <see cref="DataTableLoadDataArgs"/> request into an EF Core-friendly
/// <see cref="IQueryable{T}"/> query over the expression accessors declared on
/// <see cref="DataTableColumn{TItem}"/>.
/// </summary>
/// <remarks>
/// <para>
/// The builder only touches the optional expression properties
/// (<see cref="DataTableColumn{TItem}.SortExpression"/>,
/// <see cref="DataTableColumn{TItem}.SearchExpression"/> and
/// <see cref="DataTableColumn{TItem}.FilterExpression"/>). It never calls
/// <c>Expression.Compile</c> and never reflects over item properties, so the result can be handed to
/// EF Core unchanged. Columns without the matching expression, and filter/sort ids that do not
/// match a column, are ignored.
/// </para>
/// <para>
/// Case-insensitive matching uses <c>value.ToLower().Contains(term.ToLowerInvariant())</c>. Providers
/// translate that to <c>LOWER(...) LIKE ...</c> or <c>CHARINDEX</c>; a provider whose <c>LOWER</c>
/// follows a different collation than the stored data may need an explicit column collation.
/// </para>
/// <para>
/// The comparison operators read <see cref="DataTableColumn{TItem}.SortExpression"/> when it is
/// present, so <c>GreaterThan</c> on an <c>int</c> column becomes a typed comparison instead of a
/// lexicographic string compare. The term is parsed into that type with the invariant culture. A
/// term that cannot be parsed skips the condition rather than producing a provider-specific cast.
/// </para>
/// </remarks>
public static class DataTableQuery
{
    private static readonly MethodInfo ToLowerMethod =
        typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;

    private static readonly MethodInfo ContainsMethod =
        typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;

    private static readonly MethodInfo StartsWithMethod =
        typeof(string).GetMethod(nameof(string.StartsWith), new[] { typeof(string) })!;

    private static readonly MethodInfo EndsWithMethod =
        typeof(string).GetMethod(nameof(string.EndsWith), new[] { typeof(string) })!;

    private static readonly MethodInfo CompareMethod =
        typeof(string).GetMethod(nameof(string.Compare), new[] { typeof(string), typeof(string) })!;

    private static readonly MethodInfo ToStringMethod =
        typeof(object).GetMethod(nameof(ToString), Type.EmptyTypes)!;

    /// <summary>
    /// Applies <paramref name="args"/> to <paramref name="source"/>: the global filter, every column
    /// filter, the sort descriptors, then the page window.
    /// </summary>
    /// <typeparam name="T">The row item type.</typeparam>
    /// <param name="source">The query to shape; it is not modified.</param>
    /// <param name="args">The request raised by the table.</param>
    /// <param name="columns">The table's column definitions, which supply the expressions.</param>
    /// <param name="tieBreaker">
    /// Optional row identity expression (for example a primary key) appended as a final
    /// <c>ThenBy</c> so <c>Skip</c>/<c>Take</c> paging stays deterministic when the sort keys tie.
    /// </param>
    /// <returns>A new query with the request applied.</returns>
    /// <remarks>
    /// A <see cref="DataTableLoadDataArgs.Skip"/> of zero or less is ignored; a
    /// <see cref="DataTableLoadDataArgs.Top"/> of zero or less means "no Take" (every remaining row).
    /// </remarks>
    /// <exception cref="ArgumentNullException">A required argument is <c>null</c>.</exception>
    public static IQueryable<T> Apply<T>(
        IQueryable<T> source,
        DataTableLoadDataArgs args,
        IReadOnlyList<DataTableColumn<T>> columns,
        System.Linq.Expressions.Expression<Func<T, object?>>? tieBreaker = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(columns);

        var query = Filter(source, args, columns);
        query = Sort(query, args, columns, tieBreaker);

        if (args.Skip > 0)
        {
            query = query.Skip(args.Skip);
        }

        if (args.Top > 0)
        {
            query = query.Take(args.Top);
        }

        return query;
    }

    /// <summary>
    /// Applies the global filter and the column filters. Text filters default to a case-insensitive
    /// substring match and faceted filters default to an <c>IN</c> list; an explicit
    /// <see cref="DataTableColumnFilter.Operator"/> replaces that default. A filter with
    /// <see cref="DataTableColumnFilter.Conditions"/> is an advanced group and is evaluated with its
    /// <see cref="DataTableColumnFilter.LogicalOperator"/>.
    /// </summary>
    /// <typeparam name="T">The row item type.</typeparam>
    /// <param name="source">The query to filter; it is not modified.</param>
    /// <param name="args">The request whose <see cref="DataTableLoadDataArgs.GlobalFilter"/> and
    /// <see cref="DataTableLoadDataArgs.Filters"/> are applied.</param>
    /// <param name="columns">The table's column definitions.</param>
    /// <returns>The filtered query.</returns>
    /// <exception cref="ArgumentNullException">A required argument is <c>null</c>.</exception>
    public static IQueryable<T> Filter<T>(
        IQueryable<T> source,
        DataTableLoadDataArgs args,
        IReadOnlyList<DataTableColumn<T>> columns)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(columns);

        var byId = IndexColumns(columns);
        var query = source;

        var globalTerm = args.GlobalFilter?.Trim();
        if (!string.IsNullOrEmpty(globalTerm))
        {
            var global = BuildGlobalPredicate(columns, globalTerm);
            if (global is not null)
            {
                query = query.Where(global);
            }
        }

        foreach (var filter in args.Filters)
        {
            if (!byId.TryGetValue(filter.ColumnId, out var column))
            {
                continue;
            }

            if (filter.Conditions.Count > 0)
            {
                var group = BuildGroupPredicate(filter, byId);
                if (group is not null)
                {
                    query = query.Where(group);
                }

                continue;
            }

            var op = filter.Operator ?? DefaultOperator(column);
            if (filter.Values.Count == 0 &&
                op is not (DataTableFilterOperator.IsNull or DataTableFilterOperator.IsNotNull))
            {
                continue;
            }

            var predicate = BuildOperatorPredicate(column, op, filter.Values);
            if (predicate is not null)
            {
                query = query.Where(predicate);
            }
        }

        return query;
    }

    /// <summary>
    /// Applies the active sort descriptors in order (the first is the primary key). A descriptor
    /// whose id is unknown, or whose column has no <see cref="DataTableColumn{TItem}.SortExpression"/>,
    /// is ignored.
    /// </summary>
    /// <typeparam name="T">The row item type.</typeparam>
    /// <param name="source">The query to sort; it is not modified.</param>
    /// <param name="args">The request whose <see cref="DataTableLoadDataArgs.Sorts"/> are applied.</param>
    /// <param name="columns">The table's column definitions.</param>
    /// <param name="tieBreaker">
    /// Optional row identity expression appended as a final <c>ThenBy</c> (or the primary
    /// <c>OrderBy</c> when no sort descriptor applies), keeping <c>Skip</c>/<c>Take</c> stable for
    /// tied rows.
    /// </param>
    /// <returns>The sorted query, or <paramref name="source"/> when no descriptor applies.</returns>
    /// <exception cref="ArgumentNullException">A required argument is <c>null</c>.</exception>
    public static IQueryable<T> Sort<T>(
        IQueryable<T> source,
        DataTableLoadDataArgs args,
        IReadOnlyList<DataTableColumn<T>> columns,
        System.Linq.Expressions.Expression<Func<T, object?>>? tieBreaker = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(columns);

        var byId = IndexColumns(columns);
        IQueryable<T> query = source;
        IOrderedQueryable<T>? ordered = null;

        foreach (var descriptor in args.Sorts)
        {
            if (descriptor.Direction == DataTableSortDirection.None ||
                !byId.TryGetValue(descriptor.ColumnId, out var column) ||
                column.SortExpression is null)
            {
                continue;
            }

            ordered = AppendOrder(ordered, query, column.SortExpression,
                descriptor.Direction == DataTableSortDirection.Descending);
        }

        if (tieBreaker is not null)
        {
            ordered = AppendOrder(ordered, query, tieBreaker, descending: false);
        }

        return ordered ?? query;
    }

    private static IOrderedQueryable<T> AppendOrder<T>(
        IOrderedQueryable<T>? ordered,
        IQueryable<T> source,
        System.Linq.Expressions.Expression<Func<T, object?>> expression,
        bool descending)
    {
        var body = StripBoxing(expression.Body);
        var lambda = System.Linq.Expressions.Expression.Lambda(body, expression.Parameters);
        var methodName = ordered is null
            ? descending ? "OrderByDescending" : "OrderBy"
            : descending ? "ThenByDescending" : "ThenBy";
        var call = System.Linq.Expressions.Expression.Call(
            typeof(Queryable),
            methodName,
            new[] { typeof(T), body.Type },
            ordered?.Expression ?? source.Expression,
            System.Linq.Expressions.Expression.Quote(lambda));
        return ordered is null
            ? (IOrderedQueryable<T>)source.Provider.CreateQuery<T>(call)
            : (IOrderedQueryable<T>)ordered.Provider.CreateQuery<T>(call);
    }

    private static Dictionary<string, DataTableColumn<T>> IndexColumns<T>(
        IReadOnlyList<DataTableColumn<T>> columns)
    {
        var byId = new Dictionary<string, DataTableColumn<T>>(StringComparer.Ordinal);
        foreach (var column in columns)
        {
            byId.TryAdd(column.Id, column);
        }

        return byId;
    }

    private static Expression<Func<T, bool>>? BuildGlobalPredicate<T>(
        IReadOnlyList<DataTableColumn<T>> columns,
        string term)
    {
        var parameter = Expression.Parameter(typeof(T), "row");
        Expression? body = null;
        foreach (var column in columns)
        {
            var accessor = column.SearchExpression ?? column.FilterExpression;
            if (accessor is null)
            {
                continue;
            }

            var value = new ParameterReplacer(accessor.Parameters[0], parameter).Visit(accessor.Body)!;
            var contains = BuildContains(value, term);
            body = body is null ? contains : Expression.OrElse(body, contains);
        }

        return body is null ? null : Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    private static DataTableFilterOperator DefaultOperator<T>(DataTableColumn<T> column) =>
        column.EffectiveFilterKind == DataTableColumnFilterKind.Faceted
            ? DataTableFilterOperator.In
            : DataTableFilterOperator.Contains;

    private static Expression<Func<T, bool>>? BuildOperatorPredicate<T>(
        DataTableColumn<T> column,
        DataTableFilterOperator op,
        IReadOnlyList<string> values)
    {
        var parameter = Expression.Parameter(typeof(T), "row");
        var body = BuildOperatorBody(column, op, values, parameter);
        return body is null ? null : Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    /// <summary>
    /// Builds the predicate of one advanced group. Every condition carries its own column, so a
    /// group may combine columns; the group's <see cref="DataTableColumnFilter.LogicalOperator"/>
    /// joins the active conditions.
    /// </summary>
    private static Expression<Func<T, bool>>? BuildGroupPredicate<T>(
        DataTableColumnFilter filter,
        IReadOnlyDictionary<string, DataTableColumn<T>> byId)
    {
        var parameter = Expression.Parameter(typeof(T), "row");
        Expression? body = null;
        foreach (var condition in filter.Conditions)
        {
            if (!condition.IsActive)
            {
                continue;
            }

            if (!byId.TryGetValue(condition.ColumnId ?? filter.ColumnId, out var column))
            {
                continue;
            }

            var op = condition.Operator ?? DefaultOperator(column);
            var conditionBody = BuildOperatorBody(column, op, ValuesOf(condition, op), parameter);
            if (conditionBody is null)
            {
                continue;
            }

            body = body is null
                ? conditionBody
                : filter.LogicalOperator == DataTableFilterLogicalOperator.Or
                    ? Expression.OrElse(body, conditionBody)
                    : Expression.AndAlso(body, conditionBody);
        }

        return body is null ? null : Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    private static IReadOnlyList<string> ValuesOf(
        DataTableFilterCondition condition,
        DataTableFilterOperator op)
    {
        if (op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn)
        {
            return condition.Values ??
                (condition.Value is null ? Array.Empty<string>() : new[] { condition.Value });
        }

        return condition.Value is null ? Array.Empty<string>() : new[] { condition.Value };
    }

    /// <summary>
    /// Builds one operator predicate over <paramref name="parameter"/>. The value comes from the
    /// column's <see cref="DataTableColumn{TItem}.SortExpression"/> for comparisons (so EF sees a
    /// real numeric/date key instead of text) and from
    /// <see cref="DataTableColumn{TItem}.FilterExpression"/>/<see cref="DataTableColumn{TItem}.SearchExpression"/>
    /// for text operators.
    /// </summary>
    private static Expression? BuildOperatorBody<T>(
        DataTableColumn<T> column,
        DataTableFilterOperator op,
        IReadOnlyList<string> values,
        ParameterExpression parameter)
    {
        Expression<Func<T, string?>>? textAccessor = column.FilterExpression ?? column.SearchExpression;
        Expression<Func<T, object?>>? typedAccessor = column.SortExpression;

        if (op is DataTableFilterOperator.IsNull or DataTableFilterOperator.IsNotNull)
        {
            Expression? target = typedAccessor is not null
                ? ReplaceBoxed(typedAccessor, parameter)
                : textAccessor is not null ? ReplaceText(textAccessor, parameter) : null;
            return target is null ? null : BuildNullCheck(target, op);
        }

        if (IsComparison(op) && typedAccessor is not null)
        {
            var target = ReplaceBoxed(typedAccessor, parameter);
            var term = values.Count > 0 ? values[0] : null;
            if (string.IsNullOrEmpty(term))
            {
                return null;
            }

            var constant = TryConstant(term, target.Type);
            return constant is null ? null : BuildComparison(target, constant, op);
        }

        if (textAccessor is not null)
        {
            var text = ReplaceText(textAccessor, parameter);
            return IsComparison(op)
                ? BuildStringComparison(text, values, op)
                : BuildTextPredicate(text, op, values);
        }

        if (typedAccessor is not null)
        {
            var target = ReplaceBoxed(typedAccessor, parameter);
            if (IsComparison(op))
            {
                var term = values.Count > 0 ? values[0] : null;
                if (string.IsNullOrEmpty(term))
                {
                    return null;
                }

                var constant = TryConstant(term, target.Type);
                return constant is null ? null : BuildComparison(target, constant, op);
            }

            return BuildTextPredicate(target, op, values);
        }

        return null;
    }

    private static bool IsComparison(DataTableFilterOperator op) =>
        op is DataTableFilterOperator.GreaterThan
            or DataTableFilterOperator.GreaterThanOrEquals
            or DataTableFilterOperator.LessThan
            or DataTableFilterOperator.LessThanOrEquals;

    private static Expression BuildNullCheck(Expression value, DataTableFilterOperator op)
    {
        var nullable = !value.Type.IsValueType || Nullable.GetUnderlyingType(value.Type) is not null;
        if (!nullable)
        {
            return Expression.Constant(op == DataTableFilterOperator.IsNotNull);
        }

        var isNull = Expression.Equal(value, Expression.Constant(null, value.Type));
        return op == DataTableFilterOperator.IsNull ? isNull : Expression.Not(isNull);
    }

    private static Expression? BuildStringComparison(
        Expression value,
        IReadOnlyList<string> values,
        DataTableFilterOperator op)
    {
        if (values.Count == 0 || string.IsNullOrEmpty(values[0]))
        {
            return null;
        }

        return BuildComparison(
            Lower(value),
            Expression.Constant(values[0].ToLowerInvariant(), typeof(string)),
            op);
    }

    /// <summary>
    /// Builds a text operator over the coalesced, lower-cased value. Coalescing keeps a nullable
    /// column from throwing in-memory and makes the SQL side (<c>COALESCE</c>/<c>ISNULL</c>) agree
    /// with the in-memory path for <see cref="DataTableFilterOperator.NotEquals"/>,
    /// <see cref="DataTableFilterOperator.NotContains"/> and <see cref="DataTableFilterOperator.NotIn"/>.
    /// </summary>
    private static Expression? BuildTextPredicate(
        Expression value,
        DataTableFilterOperator op,
        IReadOnlyList<string> values)
    {
        var lower = Lower(value);
        switch (op)
        {
            case DataTableFilterOperator.Equals:
                return values.Count == 0
                    ? null
                    : Expression.Equal(lower, LowerConstant(values[0]));

            case DataTableFilterOperator.NotEquals:
                return values.Count == 0
                    ? null
                    : Expression.NotEqual(lower, LowerConstant(values[0]));

            case DataTableFilterOperator.Contains:
                return values.Count == 0
                    ? null
                    : Expression.Call(lower, ContainsMethod, LowerConstant(values[0]));

            case DataTableFilterOperator.NotContains:
                return values.Count == 0
                    ? null
                    : Expression.Not(Expression.Call(lower, ContainsMethod, LowerConstant(values[0])));

            case DataTableFilterOperator.StartsWith:
                return values.Count == 0
                    ? null
                    : Expression.Call(lower, StartsWithMethod, LowerConstant(values[0]));

            case DataTableFilterOperator.EndsWith:
                return values.Count == 0
                    ? null
                    : Expression.Call(lower, EndsWithMethod, LowerConstant(values[0]));

            case DataTableFilterOperator.In:
                return BuildInList(lower, values);

            case DataTableFilterOperator.NotIn:
                return BuildInList(lower, values) is { } inList ? Expression.Not(inList) : null;

            default:
                return null;
        }
    }

    private static Expression? BuildInList(Expression lower, IReadOnlyList<string> values)
    {
        Expression? body = null;
        foreach (var value in values)
        {
            var equal = Expression.Equal(lower, LowerConstant(value));
            body = body is null ? equal : Expression.OrElse(body, equal);
        }

        return body;
    }

    private static Expression Lower(Expression value)
    {
        var text = AsText(value);
        var coalesced = Expression.Coalesce(text, Expression.Constant(string.Empty, typeof(string)));
        return Expression.Call(coalesced, ToLowerMethod);
    }

    private static Expression LowerConstant(string value) =>
        Expression.Constant(value.ToLowerInvariant(), typeof(string));

    private static Expression AsText(Expression value)
    {
        if (value.Type == typeof(string))
        {
            return value;
        }

        var method = value.Type.GetMethod(nameof(ToString), Type.EmptyTypes) ?? ToStringMethod;
        return Expression.Call(value, method);
    }

    private static Expression? BuildComparison(
        Expression left,
        Expression right,
        DataTableFilterOperator op)
    {
        try
        {
            if (left.Type == typeof(string))
            {
                var compare = Expression.Call(CompareMethod, left, right);
                var zero = Expression.Constant(0, typeof(int));
                return op switch
                {
                    DataTableFilterOperator.GreaterThan => Expression.GreaterThan(compare, zero),
                    DataTableFilterOperator.GreaterThanOrEquals => Expression.GreaterThanOrEqual(compare, zero),
                    DataTableFilterOperator.LessThan => Expression.LessThan(compare, zero),
                    DataTableFilterOperator.LessThanOrEquals => Expression.LessThanOrEqual(compare, zero),
                    _ => null,
                };
            }

            return op switch
            {
                DataTableFilterOperator.GreaterThan => Expression.GreaterThan(left, right),
                DataTableFilterOperator.GreaterThanOrEquals => Expression.GreaterThanOrEqual(left, right),
                DataTableFilterOperator.LessThan => Expression.LessThan(left, right),
                DataTableFilterOperator.LessThanOrEquals => Expression.LessThanOrEqual(left, right),
                _ => null,
            };
        }
        catch (InvalidOperationException)
        {
            // The accessor type has no matching comparison operator; skip the condition instead of
            // handing EF an expression its provider cannot translate.
            return null;
        }
    }

    private static Expression? TryConstant(string term, Type targetType)
    {
        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;
        object? value;
        try
        {
            if (type == typeof(string))
            {
                value = term;
            }
            else if (type == typeof(Guid))
            {
                if (!Guid.TryParse(term, out var guid))
                {
                    return null;
                }

                value = guid;
            }
            else if (type == typeof(DateTime))
            {
                if (!DateTime.TryParse(term, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateTime))
                {
                    return null;
                }

                value = dateTime;
            }
            else if (type == typeof(DateTimeOffset))
            {
                if (!DateTimeOffset.TryParse(term, CultureInfo.InvariantCulture, DateTimeStyles.None, out var offset))
                {
                    return null;
                }

                value = offset;
            }
            else if (type == typeof(DateOnly))
            {
                if (!DateOnly.TryParse(term, CultureInfo.InvariantCulture, out var date))
                {
                    return null;
                }

                value = date;
            }
            else if (type == typeof(TimeOnly))
            {
                if (!TimeOnly.TryParse(term, CultureInfo.InvariantCulture, out var time))
                {
                    return null;
                }

                value = time;
            }
            else if (type == typeof(TimeSpan))
            {
                if (!TimeSpan.TryParse(term, CultureInfo.InvariantCulture, out var span))
                {
                    return null;
                }

                value = span;
            }
            else if (type == typeof(bool))
            {
                if (!bool.TryParse(term, out var flag))
                {
                    return null;
                }

                value = flag;
            }
            else if (type.IsEnum)
            {
                if (!Enum.TryParse(type, term, ignoreCase: true, out var parsed))
                {
                    return null;
                }

                value = parsed;
            }
            else
            {
                value = Convert.ChangeType(term, type, CultureInfo.InvariantCulture);
            }
        }
        catch (Exception exception) when (
            exception is FormatException
                or InvalidCastException
                or OverflowException
                or ArgumentException)
        {
            return null;
        }

        var constant = Expression.Constant(value, type);
        return constant.Type == targetType ? constant : Expression.Convert(constant, targetType);
    }

    private static Expression ReplaceText<T>(
        Expression<Func<T, string?>> accessor,
        ParameterExpression parameter) =>
        new ParameterReplacer(accessor.Parameters[0], parameter).Visit(accessor.Body)!;

    private static Expression ReplaceBoxed<T>(
        Expression<Func<T, object?>> accessor,
        ParameterExpression parameter) =>
        StripBoxing(new ParameterReplacer(accessor.Parameters[0], parameter).Visit(accessor.Body)!);

    /// <summary>
    /// <c>(value ?? "").ToLower().Contains(term.ToLowerInvariant())</c> as an expression tree. The
    /// null coalesce keeps a nullable column from throwing in-memory; EF translates it to a
    /// <c>COALESCE</c>/<c>ISNULL</c> around the lower/contains call.
    /// </summary>
    private static Expression BuildContains(Expression value, string term)
    {
        var text = value.Type == typeof(string)
            ? value
            : Expression.Convert(value, typeof(string));
        var coalesced = Expression.Coalesce(text, Expression.Constant(string.Empty, typeof(string)));
        var lower = Expression.Call(coalesced, ToLowerMethod);
        return Expression.Call(lower, ContainsMethod, Expression.Constant(term.ToLowerInvariant()));
    }

    /// <summary>
    /// Drops the <c>Convert(value, object)</c> the <c>Func&lt;T, object?&gt;</c> accessor introduces,
    /// so EF sees an <c>OrderBy</c> over the real key type instead of an <c>object</c> cast.
    /// </summary>
    private static Expression StripBoxing(Expression body)
    {
        while (body.NodeType == ExpressionType.Convert && body.Type == typeof(object))
        {
            body = ((UnaryExpression)body).Operand;
        }

        return body;
    }

    private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            ReferenceEquals(node, from) ? to : base.VisitParameter(node);
    }
}
