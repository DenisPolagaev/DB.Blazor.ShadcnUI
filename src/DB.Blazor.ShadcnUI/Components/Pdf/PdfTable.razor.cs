using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PdfTable : ShadcnComponent
{
    /// <summary>Column labels; when <c>null</c>/empty the table renders no header row.</summary>
    [Parameter]
    public IReadOnlyList<string?>? Headers { get; set; }

    /// <summary>Body rows; each row is one cell per column (missing cells render blank).</summary>
    [Parameter]
    public IReadOnlyList<IReadOnlyList<string?>>? Rows { get; set; }

    /// <summary>Optional per-column alignment; columns beyond the list are left aligned.</summary>
    [Parameter]
    public IReadOnlyList<PdfTableAlign>? ColumnAlign { get; set; }

    /// <summary>An optional table caption.</summary>
    [Parameter]
    public string? Caption { get; set; }

    /// <summary>Alternating row background, useful for long item lists.</summary>
    [Parameter]
    public bool Zebra { get; set; }

    private int ColumnCount => Headers is { Count: > 0 } headers
        ? headers.Count
        : Rows is { Count: > 0 } rows
            ? rows.Max(row => row?.Count ?? 0)
            : 0;

    private string? Classes => MergeClass(
        "cn-pdf-table w-full caption-bottom border-collapse text-sm print:break-inside-auto");

    private string? RowClasses => Cx(
        "cn-pdf-table-row border-b border-border/60 transition-colors",
        Zebra ? "even:bg-muted/40" : null);

    private PdfTableAlign AlignAt(int index) =>
        ColumnAlign is not null && index < ColumnAlign.Count ? ColumnAlign[index] : PdfTableAlign.Start;

    private string? HeadClass(int index) => Cx(
        "cn-pdf-table-head h-9 px-2 align-middle text-xs font-medium uppercase tracking-wide text-muted-foreground",
        AlignAt(index).ToClass());

    private string? CellClass(int index) => Cx(
        "cn-pdf-table-cell px-2 py-2 align-middle",
        AlignAt(index).ToClass());

    private static string? CellAt(IReadOnlyList<string?> row, int index) =>
        index < row.Count ? row[index] : null;
}
