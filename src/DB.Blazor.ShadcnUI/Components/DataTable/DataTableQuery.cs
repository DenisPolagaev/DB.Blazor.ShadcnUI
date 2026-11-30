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
/// </remarks>
public static class DataTableQuery
{
    private static readonly MethodInfo ToLowerMethod =
        typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;

    private static readonly MethodInfo ContainsMethod =
        typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;

    /// <summary>
    /// Applies <paramref name="args"/> to <paramref name="source"/>: the global filter, every column
    /// filter, the sort descriptors, then the page window.
    /// </summary>
    /// <typeparam name="T">The row item type.</typeparam>
    /// <param name="source">The query to shape; it is not modified.</param>
    /// <param name="args">The request raised by the table.</param>
    /// <param name="columns">The table's column definitions, which supply the expressions.</param>
    /// <returns>A new query with the request applied.</returns>
    /// <remarks>
    /// A <see cref="DataTableLoadDataArgs.Skip"/> of zero or less is ignored; a
    /// <see cref="DataTableLoadDataArgs.Top"/> of zero or less means "no Take" (every remaining row).
    /// </remarks>
    /// <exception cref="ArgumentNullException">A required argument is <c>null</c>.</exception>
    public static IQueryable<T> Apply<T>(
        IQueryable<T> source,
        DataTableLoadDataArgs args,
        IReadOnlyList<DataTableColumn<T>> columns)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(columns);

        var query = Filter(source, args, columns);
        query = Sort(query, args, columns);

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
    /// Applies the global filter and the column filters. Text filters use a case-insensitive
    /// substring match; faceted filters compare the column's filter expression to each selected
    /// value (an <c>IN</c> list).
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
            if (filter.Values.Count == 0 ||
                !byId.TryGetValue(filter.ColumnId, out var column))
            {
                continue;
            }

            var accessor = column.FilterExpression ?? column.SearchExpression;
            if (accessor is null)
            {
                continue;
            }

            var predicate = column.FilterKind == DataTableColumnFilterKind.Faceted
                ? BuildInPredicate(accessor, filter.Values)
                : BuildContainsPredicate(accessor, filter.Values[0]);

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
    /// <returns>The sorted query, or <paramref name="source"/> when no descriptor applies.</returns>
    /// <exception cref="ArgumentNullException">A required argument is <c>null</c>.</exception>
    public static IQueryable<T> Sort<T>(
        IQueryable<T> source,
        DataTableLoadDataArgs args,
        IReadOnlyList<DataTableColumn<T>> columns)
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

            var body = StripBoxing(column.SortExpression.Body);
            var lambda = Expression.Lambda(body, column.SortExpression.Parameters);
            var methodName = ordered is null
                ? descriptor.Direction == DataTableSortDirection.Ascending ? "OrderBy" : "OrderByDescending"
                : descriptor.Direction == DataTableSortDirection.Ascending ? "ThenBy" : "ThenByDescending";
            var call = Expression.Call(
                typeof(Queryable),
                methodName,
                new[] { typeof(T), body.Type },
                ordered?.Expression ?? query.Expression,
                Expression.Quote(lambda));

            if (ordered is null)
            {
                ordered = (IOrderedQueryable<T>)query.Provider.CreateQuery<T>(call);
            }
            else
            {
                ordered = (IOrderedQueryable<T>)ordered.Provider.CreateQuery<T>(call);
            }
        }

        return ordered ?? query;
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

    private static Expression<Func<T, bool>>? BuildContainsPredicate<T>(
        Expression<Func<T, string?>> accessor,
        string term)
    {
        var body = BuildContains(accessor.Body, term);
        return Expression.Lambda<Func<T, bool>>(body, accessor.Parameters);
    }

    private static Expression<Func<T, bool>>? BuildInPredicate<T>(
        Expression<Func<T, string?>> accessor,
        IReadOnlyList<string> values)
    {
        Expression? body = null;
        foreach (var value in values)
        {
            var equal = Expression.Equal(accessor.Body, Expression.Constant(value, typeof(string)));
            body = body is null ? equal : Expression.OrElse(body, equal);
        }

        return body is null ? null : Expression.Lambda<Func<T, bool>>(body, accessor.Parameters);
    }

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
