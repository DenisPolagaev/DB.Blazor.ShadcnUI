using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui–style printable document (pdfcn <c>forme</c>): a titled, page-sized HTML sheet the
/// consumer prints to PDF through the browser instead of generating a binary file in .NET.
/// </summary>
/// <remarks>
/// <para>
/// The component owns the paper settings (<see cref="PageSize"/>, <see cref="Orientation"/>) and
/// cascades them to every <see cref="PdfPage"/>, plus an optional document footer with a static
/// page number. Layout is plain server-rendered markup; the only JS in the family is
/// <see cref="PrintAsync"/>, which calls <c>window.print()</c> and never participates in layout.
/// </para>
/// <para>
/// The <c>print:</c> Tailwind utilities on the root and on the primitives remove the on-screen
/// chrome (muted backdrop, shadow, border and outer padding) so the printed sheet is the page
/// itself. A host that wants a fully page-perfect result can still supply a custom
/// <c>@page</c> rule; the component deliberately does not write to <c>styles/**</c>.
/// </para>
/// </remarks>
public partial class PdfDocument : ShadcnComponent
{
    private PdfDocumentContext _context = PdfDocumentContext.Default;

    /// <summary>Injected JS runtime, used only by <see cref="PrintAsync"/>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The document title; rendered as a screen-reader-only heading and used as the accessible name.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>Paper size cascaded to every <see cref="PdfPage"/>; A4 by default.</summary>
    [Parameter]
    public PdfPageSize PageSize { get; set; } = PdfPageSize.A4;

    /// <summary>Paper orientation cascaded to every <see cref="PdfPage"/>; portrait by default.</summary>
    [Parameter]
    public PdfOrientation Orientation { get; set; } = PdfOrientation.Portrait;

    /// <summary>Renders the document footer's right-hand "Page 1 of 1" indicator.</summary>
    [Parameter]
    public bool ShowPageNumber { get; set; }

    /// <summary>Left-hand document footer text, e.g. a thank-you note or the payment terms.</summary>
    [Parameter]
    public string? Footer { get; set; }

    /// <summary>The document body, normally one or more <see cref="PdfPage"/> components.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Explicit accessible name; when omitted, <see cref="Title"/> labels the document.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <inheritdoc />
    protected override string SlotName => "pdf-document";

    private bool HasFooter => !string.IsNullOrWhiteSpace(Footer) || ShowPageNumber;

    private string TitleId => $"{ElementId}-title";

    private string? TitleIdOrNull =>
        !string.IsNullOrWhiteSpace(Title) && string.IsNullOrWhiteSpace(AriaLabel) ? TitleId : null;

    private string? Classes => MergeClass(Cx(
        "cn-pdf-document flex min-h-full w-full flex-col items-center gap-6 bg-muted/40 p-4 text-foreground print:block print:bg-white print:p-0",
        $"cn-pdf-document-{PageSize.ToDataValue()}",
        $"cn-pdf-document-{Orientation.ToDataValue()}"));

    private string? TitleClasses => Cx("sr-only", "cn-pdf-document-title");

    /// <inheritdoc />
    protected override void OnParametersSet() => _context = new PdfDocumentContext(PageSize, Orientation);

    /// <summary>
    /// Opens the browser's print dialog for the current page with <c>window.print()</c>; the host
    /// then saves the rendered document as PDF. Interop failures (prerender, a disconnected
    /// circuit) are ignored so a print button never throws into the renderer.
    /// </summary>
    public async Task PrintAsync()
    {
        try
        {
            await Js.InvokeVoidAsync("print");
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;
}
