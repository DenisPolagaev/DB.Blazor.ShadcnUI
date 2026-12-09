using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PdfPage : ShadcnComponent
{
    /// <summary>The document settings, when this page is inside a <see cref="PdfDocument"/>.</summary>
    [CascadingParameter]
    private PdfDocumentContext? Document { get; set; }

    /// <summary>The page content.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Inner padding in millimetres; <c>14</c> by default.</summary>
    [Parameter]
    public double Padding { get; set; } = 14;

    private PdfPageSize PageSize => Document?.PageSize ?? PdfPageSize.A4;

    private PdfOrientation Orientation => Document?.Orientation ?? PdfOrientation.Portrait;

    private string? Classes => MergeClass(Cx(
        "cn-pdf-page relative flex w-[var(--pdf-page-width)] max-w-full flex-col gap-6 overflow-hidden rounded-sm border border-border bg-background p-[var(--pdf-page-padding)] text-foreground shadow-sm print:w-auto print:min-h-0 print:break-after-page print:break-inside-avoid print:rounded-none print:border-0 print:p-0 print:shadow-none last:print:break-after-auto",
        "min-h-[var(--pdf-page-height)]",
        $"cn-pdf-page-{PageSize.ToDataValue()}",
        $"cn-pdf-page-{Orientation.ToDataValue()}"));

    private string? PageStyle
    {
        get
        {
            var (width, height) = PdfPageMetrics.Of(PageSize, Orientation);
            var padding = double.IsFinite(Padding) && Padding >= 0 ? Padding : 14;

            return StyleWith(
                $"--pdf-page-width: {PdfPageMetrics.ToMillimeters(width)}",
                $"--pdf-page-height: {PdfPageMetrics.ToMillimeters(height)}",
                $"--pdf-page-padding: {PdfPageMetrics.ToMillimeters(padding)}");
        }
    }
}
