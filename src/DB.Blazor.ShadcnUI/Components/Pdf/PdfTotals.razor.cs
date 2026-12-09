using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PdfTotals : ShadcnComponent
{
    /// <summary>The rows of the summary, in display order; the last row is usually the grand total.</summary>
    [Parameter]
    public IReadOnlyList<PdfTotalItem>? Items { get; set; }

    private string? Classes => MergeClass(
        "cn-pdf-totals ms-auto w-full max-w-xs print:break-inside-avoid");

    private static string? RowClasses(bool emphasized) => Cx(
        "cn-pdf-total flex items-baseline justify-between gap-6 border-b border-border/60 py-1.5",
        emphasized ? "mt-1 border-b-0 pt-2 text-base font-semibold" : "text-sm");

    private static string LabelClasses(bool emphasized) =>
        emphasized ? "text-foreground" : "text-muted-foreground";
}
