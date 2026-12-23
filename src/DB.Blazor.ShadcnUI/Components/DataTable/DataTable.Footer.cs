using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The footer half of <see cref="DataTable{TItem}"/>: per-column aggregates over the filtered rows
/// and, when grouping is active, a footer after every group scoped to that group's rows.
/// </summary>
/// <remarks>
/// <para>
/// Aggregates are computed from the same rows the table filters and sorts, so they always describe
/// the current filter even when the visible page is only a slice: a table with 10 matches and a
/// page size of 5 renders the sum of all 10, not of the 5 visible rows.
/// </para>
/// <para>
/// A column aggregate reads <see cref="DataTableColumn{TItem}.ExportValue"/> first, then
/// <see cref="DataTableColumn{TItem}.SortKey"/> and the text accessors. That keeps one accessor in
/// charge of both the footer and the export, and avoids parsing a <c>RenderFragment</c>'s HTML.
/// </para>
/// </remarks>
public partial class DataTable<TItem>
{
    /// <summary>Renders the table footer: aggregate cells, or <see cref="FooterTemplate"/>.</summary>
    [Parameter]
    public bool ShowFooter { get; set; }

    /// <summary>
    /// Optional custom footer content. When set it replaces the aggregate cells with one full-width
    /// cell, so a consumer can compose a richer footer (a total label plus links, for example).
    /// </summary>
    [Parameter]
    public RenderFragment? FooterTemplate { get; set; }

    /// <summary>
    /// Renders a footer row after every group's rows while <see cref="Grouping"/> is active, with
    /// the same column aggregates scoped to that group. The row is only rendered when the group is
    /// expanded.
    /// </summary>
    [Parameter]
    public bool ShowGroupFooter { get; set; }

    /// <summary>
    /// The numeric value of a column cell for aggregates. <c>null</c> values are skipped by every
    /// aggregate except the row count itself.
    /// </summary>
    private static object? AggregateSource(DataTableColumn<TItem> column, TItem item) =>
        column.ExportValue?.Invoke(item)
        ?? column.SortKey?.Invoke(item)
        ?? column.SearchText?.Invoke(item)
        ?? column.FilterText?.Invoke(item);

    /// <summary>The <c>data-aggregate</c> marker of a footer cell (<c>sum</c>, <c>count</c>, …).</summary>
    private static string? AggregateName(DataTableColumn<TItem> column) => column.Aggregate switch
    {
        DataTableAggregate.Sum => "sum",
        DataTableAggregate.Average => "average",
        DataTableAggregate.Count => "count",
        DataTableAggregate.Min => "min",
        DataTableAggregate.Max => "max",
        _ => null,
    };

    /// <summary>
    /// The footer cell content: the optional <see cref="DataTableColumn{TItem}.AggregateLabel"/>
    /// followed by the formatted aggregate. Empty for a column without an aggregate.
    /// </summary>
    private RenderFragment FooterContent(
        DataTableColumn<TItem> column,
        IReadOnlyList<TItem> rows,
        string scope)
    {
        var key = scope + "|" + column.Id;
        if (_footerFragments.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var fragment = (RenderFragment)(builder =>
        {
            if (column.Aggregate == DataTableAggregate.None)
            {
                return;
            }

            if (!string.IsNullOrEmpty(column.AggregateLabel))
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "mr-1 text-muted-foreground");
                builder.AddContent(2, column.AggregateLabel);
                builder.CloseElement();
                builder.AddContent(3, " ");
            }

            builder.AddContent(4, FooterValue(column, rows, key));
        });

        _footerFragments[key] = fragment;
        return fragment;
    }

    /// <summary>The formatted footer value of <paramref name="column"/> over <paramref name="rows"/>.</summary>
    private string FooterValue(DataTableColumn<TItem> column, IReadOnlyList<TItem> rows, string key)
    {
        if (column.Aggregate == DataTableAggregate.None)
        {
            return string.Empty;
        }

        if (_footerValues.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var value = ComputeAggregate(column, rows);
        var text = value is null ? string.Empty : FormatAggregate(column, value);
        _footerValues[key] = text;
        return text;
    }

    /// <summary>
    /// Computes one aggregate over <paramref name="rows"/>: non-null counting, numeric sums and
    /// averages, and <see cref="DataTableValueComparer"/> ordering for min/max.
    /// </summary>
    private static object? ComputeAggregate(DataTableColumn<TItem> column, IReadOnlyList<TItem> rows)
    {
        if (column.Aggregate == DataTableAggregate.None)
        {
            return null;
        }

        var comparer = DataTableValueComparer.Instance;
        var count = 0;
        decimal decimalSum = 0m;
        double doubleSum = 0d;
        var useDouble = false;
        var numericCount = 0;
        IComparable? min = null;
        IComparable? max = null;

        foreach (var row in rows)
        {
            var raw = AggregateSource(column, row);
            if (raw is null)
            {
                continue;
            }

            count++;
            if (TryAddNumeric(raw, ref decimalSum, ref doubleSum, ref useDouble))
            {
                numericCount++;
            }

            if (AsComparable(raw) is { } comparable)
            {
                if (min is null || comparer.Compare(comparable, min) < 0)
                {
                    min = comparable;
                }

                if (max is null || comparer.Compare(comparable, max) > 0)
                {
                    max = comparable;
                }
            }
        }

        switch (column.Aggregate)
        {
            case DataTableAggregate.Count:
                return count;
            case DataTableAggregate.Sum when numericCount > 0:
                return useDouble ? doubleSum : decimalSum;
            case DataTableAggregate.Average when numericCount > 0:
                return useDouble ? doubleSum / numericCount : decimalSum / numericCount;
            case DataTableAggregate.Min:
                return min;
            case DataTableAggregate.Max:
                return max;
            default:
                return null;
        }
    }

    private static bool TryAddNumeric(object value, ref decimal decimalSum, ref double doubleSum, ref bool useDouble)
    {
        if (!IsNumeric(value))
        {
            return false;
        }

        // Accumulate in both representations so a mixed decimal/double column still averages all
        // values: the double sum wins when any double/float value appears, and the decimal sum is
        // the exact choice otherwise.
        doubleSum += Convert.ToDouble(value, CultureInfo.InvariantCulture);
        if (value is double or float)
        {
            useDouble = true;
        }
        else
        {
            decimalSum += Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        }

        return true;
    }

    private static bool IsNumeric(object value) =>
        value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

    private static IComparable? AsComparable(object value) =>
        value as IComparable ?? value.ToString();

    /// <summary>Formats an aggregate with the column's format and the current UI culture.</summary>
    private static string FormatAggregate(DataTableColumn<TItem> column, object value)
    {
        if (value is IFormattable formattable)
        {
            return formattable.ToString(column.Format, ShadcnLocalizer.CurrentCulture);
        }

        return value.ToString() ?? string.Empty;
    }

    /// <summary>
    /// The accessible name of a footer cell. The visible value is a bare number, so the label names
    /// the aggregate and the column it belongs to.
    /// </summary>
    private static string? FooterAriaLabel(DataTableColumn<TItem> column) => column.Aggregate switch
    {
        DataTableAggregate.Sum => ShadcnLocalizer.Format("Sum of {0}", column.Header),
        DataTableAggregate.Average => ShadcnLocalizer.Format("Average of {0}", column.Header),
        DataTableAggregate.Count => ShadcnLocalizer.Format("Count of {0}", column.Header),
        DataTableAggregate.Min => ShadcnLocalizer.Format("Minimum of {0}", column.Header),
        DataTableAggregate.Max => ShadcnLocalizer.Format("Maximum of {0}", column.Header),
        _ => null,
    };

    /// <summary>Per-view aggregate text, keyed by <c>scope|columnId</c>.</summary>
    private readonly Dictionary<string, string> _footerValues = new(StringComparer.Ordinal);

    /// <summary>Per-view footer fragments, keyed by <c>scope|columnId</c>.</summary>
    private readonly Dictionary<string, RenderFragment> _footerFragments = new(StringComparer.Ordinal);

    /// <summary>The item rows of a root, used to scope a group footer to its own group.</summary>
    private static void CollectRootItems(DataTableRowRoot root, List<TItem> items)
    {
        if (!root.IsGroup)
        {
            if (root.Leaf is not null)
            {
                items.Add(root.Leaf.Item);
            }

            return;
        }

        foreach (var child in root.Children)
        {
            CollectRootItems(child, items);
        }
    }

    /// <summary>The items under a set of page roots (the page export scope).</summary>
    private static IReadOnlyList<TItem> CollectPageItems(IReadOnlyList<DataTableRowRoot> roots)
    {
        var items = new List<TItem>();
        foreach (var root in roots)
        {
            CollectRootItems(root, items);
        }

        return items;
    }
}
