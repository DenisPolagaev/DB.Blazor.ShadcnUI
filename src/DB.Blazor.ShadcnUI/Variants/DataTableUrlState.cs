using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Options for <see cref="DataTableUrlState"/>.</summary>
public sealed class DataTableUrlOptions
{
    /// <summary>
    /// Prefix of every query key, used to keep several tables on one page apart
    /// (<c>?tasks.page=2&amp;tasks.status=todo</c>). When omitted keys are unprefixed.
    /// </summary>
    public string? TableId { get; init; }

    /// <summary>
    /// The column ids the URL may sort, filter, hide, reorder, pin, group or size. Unknown ids
    /// are ignored on parse, so a crafted URL cannot introduce arbitrary column ids. When omitted
    /// every id is accepted.
    /// </summary>
    public IReadOnlySet<string>? AllowedColumns { get; init; }

    /// <summary>
    /// Default filter operator per column for a compact value without an operator prefix (for
    /// example <see cref="DataTableFilterOperator.In"/> for a faceted column). When omitted a
    /// comma-separated value decodes as <see cref="DataTableFilterOperator.In"/> and a single
    /// value as <see cref="DataTableFilterOperator.Contains"/>.
    /// </summary>
    public IReadOnlyDictionary<string, DataTableFilterOperator>? DefaultFilterOperators { get; init; }

    /// <summary>
    /// Builds options from the table's columns: the allowlist is every column id and the default
    /// filter operators follow <see cref="DataTableColumn{TItem}.EffectiveFilterKind"/>.
    /// </summary>
    public static DataTableUrlOptions FromColumns<TItem>(
        IReadOnlyList<DataTableColumn<TItem>> columns,
        string? tableId = null)
    {
        ArgumentNullException.ThrowIfNull(columns);

        var allowed = new HashSet<string>(StringComparer.Ordinal);
        var defaults = new Dictionary<string, DataTableFilterOperator>(StringComparer.Ordinal);
        foreach (var column in columns)
        {
            allowed.Add(column.Id);
            defaults[column.Id] = column.EffectiveFilterKind switch
            {
                DataTableColumnFilterKind.Faceted => DataTableFilterOperator.In,
                DataTableColumnFilterKind.NumberRange or DataTableColumnFilterKind.DateRange =>
                    DataTableFilterOperator.GreaterThanOrEquals,
                _ => DataTableFilterOperator.Contains,
            };
        }

        return new DataTableUrlOptions
        {
            TableId = tableId,
            AllowedColumns = allowed,
            DefaultFilterOperators = defaults,
        };
    }
}

/// <summary>
/// Compact query-string codec for a <see cref="DataTableState"/>: page, per-page size, global
/// search, sorting, column filters (including operators and advanced AND/OR groups), visibility,
/// order, pinning, grouping and widths.
/// </summary>
/// <remarks>
/// <para>
/// The format follows the Dice UI Data Table URL contract: <c>?status=todo,done&amp;hours=gt.4</c>,
/// <c>?sort=createdAt.desc,title.asc</c>, <c>?search=report</c>. Operators are omitted for the
/// default value shape (<c>title=report</c> is <c>Contains</c>, <c>status=todo,done</c> is
/// <c>In</c>) and prefixed otherwise (<c>eq.</c>, <c>ne.</c>, <c>ncontains.</c>, <c>starts.</c>,
/// <c>ends.</c>, <c>notin.</c>, <c>gt.</c>, <c>gte.</c>, <c>lt.</c>, <c>lte.</c>,
/// <c>isnull</c>, <c>isnotnull</c>). Advanced groups use <c>and(condition;condition)</c> or
/// <c>or(condition;condition)</c>, with <c>columnId:</c> before a condition on another column.
/// </para>
/// <para>
/// Values are URL-encoded; inside a value, <c>\</c>, <c>,</c>, <c>;</c>, <c>:</c> and parentheses
/// are backslash-escaped. Unknown keys, malformed values and ids not in
/// <see cref="DataTableUrlOptions.AllowedColumns"/> are ignored, so a link survives a changed
/// column set.
/// </para>
/// </remarks>
public static class DataTableUrlState
{
    private const int DefaultPageSize = 25;
    private const string PageKey = "page";
    private const string PerPageKey = "perPage";
    private const string SearchKey = "search";
    private const string SortKey = "sort";
    private const string HiddenKey = "hidden";
    private const string OrderKey = "order";
    private const string PinStartKey = "pinStart";
    private const string PinEndKey = "pinEnd";
    private const string GroupKey = "group";
    private const string WidthsKey = "widths";

    private static readonly IReadOnlyDictionary<DataTableFilterOperator, string> OperatorTokens =
        new Dictionary<DataTableFilterOperator, string>
        {
            [DataTableFilterOperator.Equals] = "eq",
            [DataTableFilterOperator.NotEquals] = "ne",
            [DataTableFilterOperator.Contains] = "contains",
            [DataTableFilterOperator.NotContains] = "ncontains",
            [DataTableFilterOperator.StartsWith] = "starts",
            [DataTableFilterOperator.EndsWith] = "ends",
            [DataTableFilterOperator.In] = "in",
            [DataTableFilterOperator.NotIn] = "notin",
            [DataTableFilterOperator.IsNull] = "isnull",
            [DataTableFilterOperator.IsNotNull] = "isnotnull",
            [DataTableFilterOperator.GreaterThan] = "gt",
            [DataTableFilterOperator.GreaterThanOrEquals] = "gte",
            [DataTableFilterOperator.LessThan] = "lt",
            [DataTableFilterOperator.LessThanOrEquals] = "lte",
        };

    private static readonly IReadOnlyDictionary<string, DataTableFilterOperator> TokenOperators =
        OperatorTokens.ToDictionary(entry => entry.Value, entry => entry.Key, StringComparer.Ordinal);

    /// <summary>
    /// Serializes a state into a query string without the leading <c>?</c>. Page 1, page size 25
    /// and empty fields are omitted, so a default state produces an empty string.
    /// </summary>
    public static string ToQueryString(DataTableState state, DataTableUrlOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(state);

        var pairs = new List<KeyValuePair<string, string>>();
        void Add(string key, string value) => pairs.Add(new(Key(options, key), value));

        if (state.PageIndex > 0)
        {
            Add(PageKey, (state.PageIndex + 1).ToString(CultureInfo.InvariantCulture));
        }

        if (state.PageSize > 0 && state.PageSize != DefaultPageSize)
        {
            Add(PerPageKey, state.PageSize.ToString(CultureInfo.InvariantCulture));
        }

        if (!string.IsNullOrEmpty(state.GlobalFilter))
        {
            Add(SearchKey, state.GlobalFilter);
        }

        var sorting = EncodeList(AllowedIds(state.Sorting.Select(descriptor => descriptor.ColumnId), options), value =>
        {
            var descriptor = state.Sorting.First(item =>
                string.Equals(item.ColumnId, value, StringComparison.Ordinal));
            var direction = descriptor.Direction == DataTableSortDirection.Descending ? "desc" : "asc";
            return Escape(descriptor.ColumnId) + "." + direction;
        });
        if (sorting.Length > 0)
        {
            Add(SortKey, sorting);
        }

        AddIdList(HiddenKey, state.HiddenColumns, options, Add);
        AddIdList(OrderKey, state.ColumnOrder, options, Add);
        AddIdList(GroupKey, state.Grouping, options, Add);

        if (state.ColumnPinning is { } pinning)
        {
            var start = EncodeIdList(pinning.Start, options);
            var end = EncodeIdList(pinning.End, options);
            if (start.Length > 0)
            {
                Add(PinStartKey, start);
            }

            if (end.Length > 0)
            {
                Add(PinEndKey, end);
            }
        }

        if (state.ColumnWidths.Count > 0)
        {
            var widths = new List<string>(state.ColumnWidths.Count);
            foreach (var entry in state.ColumnWidths.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                if (!IsAllowed(options, entry.Key) || !double.IsFinite(entry.Value) || entry.Value <= 0d)
                {
                    continue;
                }

                widths.Add(Escape(entry.Key) + ":" + entry.Value.ToString(CultureInfo.InvariantCulture));
            }

            if (widths.Count > 0)
            {
                Add(WidthsKey, string.Join(',', widths));
            }
        }

        foreach (var filter in state.ColumnFilters.OrderBy(filter => filter.ColumnId, StringComparer.Ordinal))
        {
            if (!IsAllowed(options, filter.ColumnId) || !DataTableFilterRules.IsActive(filter))
            {
                continue;
            }

            var encoded = EncodeFilter(filter, options);
            if (encoded.Length > 0)
            {
                pairs.Add(new(Key(options, filter.ColumnId), encoded));
            }
        }

        if (pairs.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        for (var index = 0; index < pairs.Count; index++)
        {
            if (index > 0)
            {
                builder.Append('&');
            }

            builder.Append(Uri.EscapeDataString(pairs[index].Key))
                .Append('=')
                .Append(EscapeQueryValue(pairs[index].Value));
        }

        return builder.ToString();
    }

    private static string EscapeQueryValue(string value) =>
        Uri.EscapeDataString(value)
            .Replace("%2C", ",", StringComparison.Ordinal)
            .Replace("%3B", ";", StringComparison.Ordinal)
            .Replace("%28", "(", StringComparison.Ordinal)
            .Replace("%29", ")", StringComparison.Ordinal)
            .Replace("%3A", ":", StringComparison.Ordinal)
            .Replace("%7C", "|", StringComparison.Ordinal);

    /// <summary>Reads a state from the query of <paramref name="uri"/>.</summary>
    public static DataTableState Parse(Uri uri, DataTableUrlOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return Parse(uri.Query, options);
    }

    /// <summary>Tries to read a state from a query string; a malformed URI escape returns <see langword="false"/>.</summary>
    public static bool TryParse(
        string? queryString,
        out DataTableState state,
        DataTableUrlOptions? options = null)
    {
        try
        {
            state = Parse(queryString, options);
            return true;
        }
        catch (UriFormatException)
        {
            state = new DataTableState();
            return false;
        }
    }

    /// <summary>Tries to read a state from the current URI of <paramref name="navigation"/>.</summary>
    public static bool TryParse(
        NavigationManager navigation,
        out DataTableState state,
        DataTableUrlOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        return TryParse(new Uri(navigation.Uri).Query, out state, options);
    }

    /// <summary>Reads a state from the current URI of <paramref name="navigation"/>.</summary>
    public static DataTableState Parse(NavigationManager navigation, DataTableUrlOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        return Parse(new Uri(navigation.Uri), options);
    }

    /// <summary>Builds the absolute URI of the current path with the state's query string.</summary>
    public static string ToUri(NavigationManager navigation, DataTableState state, DataTableUrlOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        var current = new Uri(navigation.Uri);
        var query = ToQueryString(state, options);
        var path = current.GetLeftPart(UriPartial.Path);
        return query.Length == 0 ? path : path + "?" + query;
    }

    /// <summary>
    /// Parses a query string (with or without a leading <c>?</c>). Invalid pairs and unknown ids are
    /// ignored; the result always has a valid page, page size and empty defaults.
    /// </summary>
    public static DataTableState Parse(string? queryString, DataTableUrlOptions? options = null)
    {
        var sorting = new List<DataTableSortDescriptor>();
        var filters = new List<DataTableColumnFilter>();
        var hidden = new List<string>();
        var order = new List<string>();
        var pinStart = new List<string>();
        var pinEnd = new List<string>();
        var grouping = new List<string>();
        var widths = new Dictionary<string, double>(StringComparer.Ordinal);
        var seenFilters = new HashSet<string>(StringComparer.Ordinal);
        var pageIndex = 0;
        var pageSize = DefaultPageSize;
        string? search = null;
        var sawPinStart = false;
        var sawPinEnd = false;
        var sawGrouping = false;

        if (string.IsNullOrWhiteSpace(queryString))
        {
            return new DataTableState();
        }

        var query = queryString.Trim();
        if (query.StartsWith('?'))
        {
            query = query[1..];
        }

        var prefix = string.IsNullOrEmpty(options?.TableId) ? string.Empty : options!.TableId + ".";
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            if (pair.Length == 0)
            {
                continue;
            }

            var equals = pair.IndexOf('=');
            var rawKey = equals < 0 ? pair : pair[..equals];
            var rawValue = equals < 0 ? string.Empty : pair[(equals + 1)..];
            string key;
            string value;
            try
            {
                key = Uri.UnescapeDataString(rawKey.Replace('+', ' '));
                value = Uri.UnescapeDataString(rawValue.Replace('+', ' '));
            }
            catch (UriFormatException)
            {
                continue;
            }

            if (prefix.Length > 0)
            {
                if (!key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                key = key[prefix.Length..];
            }

            switch (key)
            {
                case PageKey:
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var page) && page >= 1)
                    {
                        pageIndex = page - 1;
                    }

                    continue;
                case PerPageKey:
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var perPage) && perPage >= 1)
                    {
                        pageSize = perPage;
                    }

                    continue;
                case SearchKey:
                    search = value;
                    continue;
                case SortKey:
                    ParseSorting(value, options, sorting);
                    continue;
                case HiddenKey:
                    ParseIdList(value, options, hidden);
                    continue;
                case OrderKey:
                    ParseIdList(value, options, order);
                    continue;
                case PinStartKey:
                    sawPinStart = true;
                    ParseIdList(value, options, pinStart);
                    continue;
                case PinEndKey:
                    sawPinEnd = true;
                    ParseIdList(value, options, pinEnd);
                    continue;
                case GroupKey:
                    sawGrouping = true;
                    ParseIdList(value, options, grouping);
                    continue;
                case WidthsKey:
                    ParseWidths(value, options, widths);
                    continue;
            }

            if (!IsAllowed(options, key) || !seenFilters.Add(key))
            {
                continue;
            }

            var filter = ParseFilter(key, value, options);
            if (filter is not null)
            {
                filters.Add(filter);
            }
        }

        return new DataTableState
        {
            Sorting = sorting,
            ColumnFilters = filters,
            PageIndex = pageIndex,
            PageSize = pageSize,
            HiddenColumns = hidden,
            ColumnOrder = order,
            ColumnWidths = widths,
            GlobalFilter = search,
            Grouping = sawGrouping ? grouping : null,
            ColumnPinning = sawPinStart || sawPinEnd
                ? new DataTableColumnPinningState { Start = pinStart, End = pinEnd }
                : null,
        };
    }

    private static string Key(DataTableUrlOptions? options, string key) =>
        string.IsNullOrEmpty(options?.TableId) ? key : options!.TableId + "." + key;

    private static bool IsAllowed(DataTableUrlOptions? options, string id) =>
        options?.AllowedColumns is null || options.AllowedColumns.Contains(id);

    private static IEnumerable<string> AllowedIds(IEnumerable<string> ids, DataTableUrlOptions? options)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (IsAllowed(options, id) && seen.Add(id))
            {
                yield return id;
            }
        }
    }

    private static string EncodeIdList(IEnumerable<string> ids, DataTableUrlOptions? options) =>
        EncodeList(AllowedIds(ids, options), Escape);

    private static string EncodeList(IEnumerable<string> values, Func<string, string> encode) =>
        string.Join(',', values.Select(encode));

    private static void AddIdList(
        string key,
        IEnumerable<string>? ids,
        DataTableUrlOptions? options,
        Action<string, string> add)
    {
        if (ids is null)
        {
            return;
        }

        var encoded = EncodeIdList(ids, options);
        if (encoded.Length > 0)
        {
            add(key, encoded);
        }
    }

    private static string EncodeFilter(DataTableColumnFilter filter, DataTableUrlOptions? options)
    {
        if (filter.Conditions.Count > 0)
        {
            var logical = filter.LogicalOperator == DataTableFilterLogicalOperator.Or ? "or" : "and";
            var terms = new List<string>(filter.Conditions.Count);
            foreach (var condition in filter.Conditions)
            {
                if (!condition.IsActive)
                {
                    continue;
                }

                var columnId = string.IsNullOrEmpty(condition.ColumnId) ? filter.ColumnId : condition.ColumnId!;
                if (!IsAllowed(options, columnId))
                {
                    continue;
                }

                var op = condition.Operator ?? DefaultOperator(options, columnId);
                var term = EncodeTerm(op, ValuesOf(condition), forceToken: true);
                if (!string.Equals(columnId, filter.ColumnId, StringComparison.Ordinal))
                {
                    term = Escape(columnId) + ":" + term;
                }

                terms.Add(term);
            }

            return terms.Count == 0 ? string.Empty : logical + "(" + string.Join(';', terms) + ")";
        }

        var effective = filter.Operator ?? DefaultOperator(options, filter.ColumnId);
        if (effective == DataTableFilterOperator.In &&
            filter.Values.Count > 1)
        {
            return string.Join(',', filter.Values.Select(Escape));
        }

        if (effective == DataTableFilterOperator.Contains &&
            filter.Values.Count == 1)
        {
            return CanOmitContainsToken(filter.Values[0])
                ? Escape(filter.Values[0])
                : EncodeTerm(effective, filter.Values, forceToken: true);
        }

        if (effective == DataTableFilterOperator.In && filter.Values.Count > 0)
        {
            // A single In value needs the explicit token: without it the plain scalar would decode
            // as Contains unless the caller supplied the column defaults.
            if (options?.DefaultFilterOperators?.GetValueOrDefault(filter.ColumnId) == DataTableFilterOperator.In)
            {
                return Escape(filter.Values[0]);
            }

            return EncodeTerm(effective, filter.Values, forceToken: true);
        }

        return EncodeTerm(effective, filter.Values, forceToken: effective == DataTableFilterOperator.Contains);
    }

    private static bool CanOmitContainsToken(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        if (value.StartsWith('\\') || !value.Contains('.'))
        {
            return true;
        }

        var dot = value.IndexOf('.');
        return !TokenOperators.ContainsKey(value[..dot]);
    }

    private static IReadOnlyList<string> ValuesOf(DataTableFilterCondition condition) =>
        condition.Operator is DataTableFilterOperator.In or DataTableFilterOperator.NotIn
            ? condition.Values ?? Array.Empty<string>()
            : condition.Value is null ? Array.Empty<string>() : new[] { condition.Value };

    private static string EncodeTerm(
        DataTableFilterOperator op,
        IReadOnlyList<string> values,
        bool forceToken)
    {
        var token = OperatorTokens[op];
        if (op is DataTableFilterOperator.IsNull or DataTableFilterOperator.IsNotNull)
        {
            return token;
        }

        var encoded = op is DataTableFilterOperator.In or DataTableFilterOperator.NotIn
            ? string.Join(',', values.Select(Escape))
            : values.Count == 0 ? string.Empty : Escape(values[0]);
        if (forceToken || token != "contains")
        {
            return token + "." + encoded;
        }

        return encoded;
    }

    private static DataTableFilterOperator DefaultOperator(DataTableUrlOptions? options, string columnId) =>
        options?.DefaultFilterOperators?.GetValueOrDefault(columnId) ?? DataTableFilterOperator.Contains;

    private static DataTableColumnFilter? ParseFilter(string columnId, string raw, DataTableUrlOptions? options)
    {
        if (raw.Length == 0)
        {
            return null;
        }

        if (raw.StartsWith("and(", StringComparison.Ordinal) && raw.EndsWith(')') ||
            raw.StartsWith("or(", StringComparison.Ordinal) && raw.EndsWith(')'))
        {
            var logical = raw.StartsWith("or(", StringComparison.Ordinal)
                ? DataTableFilterLogicalOperator.Or
                : DataTableFilterLogicalOperator.And;
            var body = raw[(raw.IndexOf('(') + 1)..^1];
            var conditions = new List<DataTableFilterCondition>();
            foreach (var term in SplitEscaped(body, ';'))
            {
                if (term.Length == 0)
                {
                    continue;
                }

                var colon = FindUnescaped(term, ':');
                var conditionColumn = columnId;
                var conditionTerm = term;
                if (colon >= 0)
                {
                    conditionColumn = Unescape(term[..colon]);
                    conditionTerm = term[(colon + 1)..];
                }

                if (!IsAllowed(options, conditionColumn))
                {
                    continue;
                }

                var condition = ParseTerm(conditionColumn, conditionTerm, options, requireOperator: true);
                if (condition is not null)
                {
                    conditions.Add(condition);
                }
            }

            if (conditions.Count == 0)
            {
                return null;
            }

            var values = new List<string>();
            foreach (var condition in conditions)
            {
                if (condition.Operator is DataTableFilterOperator.In or DataTableFilterOperator.NotIn)
                {
                    values.AddRange(condition.Values ?? Array.Empty<string>());
                }
                else if (condition.Value is not null)
                {
                    values.Add(condition.Value);
                }
            }

            return new DataTableColumnFilter(columnId, values)
            {
                Operator = conditions[0].Operator,
                Conditions = conditions,
                LogicalOperator = logical,
            };
        }

        if (raw == "isnull" || raw == "isnotnull")
        {
            var op = raw == "isnull" ? DataTableFilterOperator.IsNull : DataTableFilterOperator.IsNotNull;
            return new DataTableColumnFilter(columnId, Array.Empty<string>()) { Operator = op };
        }

        var dot = FindUnescaped(raw, '.');
        if (dot > 0 && TokenOperators.TryGetValue(raw[..dot], out var explicitOperator))
        {
            var condition = ParseTerm(columnId, raw, options, requireOperator: true);
            if (condition is null)
            {
                return null;
            }

            var values = condition.Operator is DataTableFilterOperator.In or DataTableFilterOperator.NotIn
                ? condition.Values ?? Array.Empty<string>()
                : condition.Value is null ? Array.Empty<string>() : new[] { condition.Value };
            return new DataTableColumnFilter(columnId, values)
            {
                Operator = explicitOperator,
                Conditions = Array.Empty<DataTableFilterCondition>(),
            };
        }

        var parts = SplitEscaped(raw, ',');
        if (parts.Count > 1)
        {
            return new DataTableColumnFilter(columnId, parts) { Operator = DataTableFilterOperator.In };
        }

        var fallback = DefaultOperator(options, columnId);
        return new DataTableColumnFilter(columnId, new[] { Unescape(raw) }) { Operator = fallback };
    }

    private static DataTableFilterCondition? ParseTerm(
        string columnId,
        string term,
        DataTableUrlOptions? options,
        bool requireOperator)
    {
        var dot = FindUnescaped(term, '.');
        if (dot < 0)
        {
            if (term is "isnull" or "isnotnull")
            {
                var op = term == "isnull" ? DataTableFilterOperator.IsNull : DataTableFilterOperator.IsNotNull;
                return new DataTableFilterCondition(columnId, op);
            }

            if (requireOperator)
            {
                return null;
            }

            return new DataTableFilterCondition(columnId, DefaultOperator(options, columnId), Unescape(term));
        }

        var token = term[..dot];
        if (!TokenOperators.TryGetValue(token, out var parsedOperator))
        {
            return null;
        }

        var rest = term[(dot + 1)..];
        if (parsedOperator is DataTableFilterOperator.In or DataTableFilterOperator.NotIn)
        {
            var values = SplitEscaped(rest, ',');
            return new DataTableFilterCondition
            {
                ColumnId = columnId,
                Operator = parsedOperator,
                Values = values,
            };
        }

        return new DataTableFilterCondition
        {
            ColumnId = columnId,
            Operator = parsedOperator,
            Value = Unescape(rest),
        };
    }

    private static void ParseSorting(string value, DataTableUrlOptions? options, List<DataTableSortDescriptor> sorting)
    {
        foreach (var raw in SplitEscaped(value, ','))
        {
            if (raw.Length == 0)
            {
                continue;
            }

            var dot = raw.LastIndexOf('.');
            if (dot <= 0)
            {
                continue;
            }

            var columnId = Unescape(raw[..dot]);
            var direction = raw[(dot + 1)..];
            if (!IsAllowed(options, columnId))
            {
                continue;
            }

            var parsed = direction switch
            {
                "asc" => DataTableSortDirection.Ascending,
                "desc" => DataTableSortDirection.Descending,
                _ => DataTableSortDirection.None,
            };
            if (parsed == DataTableSortDirection.None ||
                sorting.Any(descriptor => string.Equals(descriptor.ColumnId, columnId, StringComparison.Ordinal)))
            {
                continue;
            }

            sorting.Add(new DataTableSortDescriptor(columnId, parsed));
        }
    }

    private static void ParseIdList(string value, DataTableUrlOptions? options, List<string> ids)
    {
        foreach (var raw in SplitEscaped(value, ','))
        {
            var id = Unescape(raw);
            if (id.Length > 0 && IsAllowed(options, id) && !ids.Contains(id, StringComparer.Ordinal))
            {
                ids.Add(id);
            }
        }
    }

    private static void ParseWidths(string value, DataTableUrlOptions? options, Dictionary<string, double> widths)
    {
        foreach (var entry in SplitEscaped(value, ','))
        {
            var colon = FindUnescaped(entry, ':');
            if (colon <= 0)
            {
                continue;
            }

            var id = Unescape(entry[..colon]);
            if (!IsAllowed(options, id) ||
                !double.TryParse(entry[(colon + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var width) ||
                !double.IsFinite(width) || width <= 0d)
            {
                continue;
            }

            widths[id] = width;
        }
    }

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (character is '\\' or ',' or ';' or ':' or '(' or ')' or '|')
            {
                builder.Append('\\');
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    private static string Unescape(string value)
    {
        if (!value.Contains('\\'))
        {
            return value;
        }

        var builder = new StringBuilder(value.Length);
        var escaping = false;
        foreach (var character in value)
        {
            if (escaping)
            {
                builder.Append(character);
                escaping = false;
            }
            else if (character == '\\')
            {
                escaping = true;
            }
            else
            {
                builder.Append(character);
            }
        }

        if (escaping)
        {
            builder.Append('\\');
        }

        return builder.ToString();
    }

    private static IReadOnlyList<string> SplitEscaped(string value, char separator)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        var escaping = false;
        foreach (var character in value)
        {
            if (escaping)
            {
                current.Append('\\').Append(character);
                escaping = false;
            }
            else if (character == '\\')
            {
                escaping = true;
            }
            else if (character == separator)
            {
                parts.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(character);
            }
        }

        if (escaping)
        {
            current.Append('\\');
        }

        parts.Add(current.ToString());
        return parts;
    }

    private static int FindUnescaped(string value, char character)
    {
        var escaping = false;
        for (var index = 0; index < value.Length; index++)
        {
            if (escaping)
            {
                escaping = false;
                continue;
            }

            if (value[index] == '\\')
            {
                escaping = true;
            }
            else if (value[index] == character)
            {
                return index;
            }
        }

        return -1;
    }
}
