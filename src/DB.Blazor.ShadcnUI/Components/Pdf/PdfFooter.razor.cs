using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class PdfFooter : ShadcnComponent
{
    /// <summary>Left-hand footer text, e.g. payment terms or a thank-you note.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>The current page number; the counter renders when both this and <see cref="PageCount"/> are set.</summary>
    [Parameter]
    public int? Page { get; set; }

    /// <summary>The total number of pages.</summary>
    [Parameter]
    public int? PageCount { get; set; }

    /// <summary>Extra footer content, rendered after <see cref="Text"/>.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private string? PageText => Page is > 0 && PageCount is > 0
        ? ShadcnLocalizer.Format("PageOf", Page.Value, PageCount.Value)
        : null;

    private string? Classes => MergeClass(
        "cn-pdf-footer flex items-center justify-between gap-4 border-t border-border pt-3 text-xs text-muted-foreground print:break-inside-avoid");
}
