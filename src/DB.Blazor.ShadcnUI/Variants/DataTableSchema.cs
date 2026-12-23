using System.Linq.Expressions;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One declarative table definition shared by the UI, the URL-state codec and the server query
/// builder: it wraps the typed column list and derives the URL options / EF-friendly query
/// pipeline from the same column metadata.
/// </summary>
/// <typeparam name="TItem">The row item type.</typeparam>
public sealed class DataTableSchema<TItem>
{
    /// <summary>Creates a schema over <paramref name="columns"/>; the list is copied so later edits cannot mutate it.</summary>
    public DataTableSchema(IReadOnlyList<DataTableColumn<TItem>> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var copy = new List<DataTableColumn<TItem>>(columns.Count);
        foreach (var column in columns)
        {
            ArgumentNullException.ThrowIfNull(column);
            copy.Add(column);
        }

        Columns = copy;
    }

    /// <summary>The column definitions in display order.</summary>
    public IReadOnlyList<DataTableColumn<TItem>> Columns { get; }

    /// <summary>Creates a schema from a column list.</summary>
    public static DataTableSchema<TItem> Create(IReadOnlyList<DataTableColumn<TItem>> columns) => new(columns);

    /// <summary>Creates a schema from individual columns.</summary>
    public static DataTableSchema<TItem> Create(params DataTableColumn<TItem>[] columns) => new(columns);

    /// <summary>
    /// Builds <see cref="DataTableUrlOptions"/> from the schema: every column id is allowed and
    /// each column's filter kind supplies the default operator.
    /// </summary>
    /// <param name="tableId">Optional query-key prefix for multiple tables on one page.</param>
    public DataTableUrlOptions CreateUrlOptions(string? tableId = null) =>
        DataTableUrlOptions.FromColumns(Columns, tableId);

    /// <summary>
    /// Applies the request filters, sorting, deterministic tie-breaker and page window to
    /// <paramref name="source"/> using the schema's sort/filter expressions.
    /// </summary>
    public IQueryable<TItem> Apply(
        IQueryable<TItem> source,
        DataTableLoadDataArgs args,
        Expression<Func<TItem, object?>>? tieBreaker = null) =>
        DataTableQuery.Apply(source, args, Columns, tieBreaker);

    /// <summary>
    /// Returns human-readable validation problems: duplicate or blank ids/headers, inverted bounds,
    /// non-positive sizes/steps and invalid widths. An empty list means the schema is valid.
    /// </summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var column in Columns)
        {
            if (string.IsNullOrWhiteSpace(column.Id))
            {
                errors.Add("Column id is required.");
            }
            else if (!seen.Add(column.Id))
            {
                errors.Add($"Duplicate column id '{column.Id}'.");
            }

            if (string.IsNullOrWhiteSpace(column.Header))
            {
                errors.Add($"Column '{column.Id}' has no header.");
            }

            if (column.Min is { } min && column.Max is { } max && min > max)
            {
                errors.Add($"Column '{column.Id}' has Min greater than Max.");
            }

            if (column.Step is <= 0d)
            {
                errors.Add($"Column '{column.Id}' has a non-positive Step.");
            }

            if (column.MinDate is { } minDate && column.MaxDate is { } maxDate && minDate > maxDate)
            {
                errors.Add($"Column '{column.Id}' has MinDate greater than MaxDate.");
            }

            if (column.Width is <= 0d || column.MinWidth is <= 0d)
            {
                errors.Add($"Column '{column.Id}' has a non-positive width.");
            }

            if (column.MinWidth is { } columnMin && column.MaxWidth is { } columnMax && columnMin > columnMax)
            {
                errors.Add($"Column '{column.Id}' has MinWidth greater than MaxWidth.");
            }

            if (column.FilterKind == DataTableColumnFilterKind.Faceted && column.FacetKey is null &&
                column.Facets is null)
            {
                errors.Add($"Faceted column '{column.Id}' needs a FacetKey or explicit Facets.");
            }
        }

        return errors;
    }

    /// <summary>Throws <see cref="InvalidOperationException"/> when <see cref="Validate"/> reports problems.</summary>
    public void EnsureValid()
    {
        var errors = Validate();
        if (errors.Count > 0)
        {
            throw new InvalidOperationException("Invalid DataTable schema: " + string.Join(" ", errors));
        }
    }
}
