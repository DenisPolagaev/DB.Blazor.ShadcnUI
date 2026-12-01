using System.Globalization;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Paper size of a printable <see cref="PdfPage"/>.</summary>
public enum PdfPageSize
{
    /// <summary>ISO A4, 210 × 297 mm (the default).</summary>
    A4,

    /// <summary>US Letter, 8.5 × 11 in.</summary>
    Letter,
}

/// <summary>Whether a printable page is taller than it is wide.</summary>
public enum PdfOrientation
{
    /// <summary>Taller than wide (the default).</summary>
    Portrait,

    /// <summary>Wider than tall.</summary>
    Landscape,
}

/// <summary>Horizontal alignment of a <see cref="PdfTable"/> column.</summary>
public enum PdfTableAlign
{
    /// <summary>Left aligned (the default).</summary>
    Start,

    /// <summary>Centred.</summary>
    Center,

    /// <summary>Right aligned, the usual choice for numbers and money.</summary>
    End,
}

/// <summary>Maps the PDF enums onto the <c>data-*</c> strings and Tailwind utilities they render.</summary>
public static class PdfNames
{
    /// <summary><see cref="PdfPageSize"/> → <c>a4</c>/<c>letter</c>.</summary>
    public static string ToDataValue(this PdfPageSize size) =>
        size == PdfPageSize.Letter ? "letter" : "a4";

    /// <summary><see cref="PdfOrientation"/> → <c>portrait</c>/<c>landscape</c>.</summary>
    public static string ToDataValue(this PdfOrientation orientation) =>
        orientation == PdfOrientation.Landscape ? "landscape" : "portrait";

    /// <summary><see cref="PdfTableAlign"/> → the matching <c>text-*</c> utility.</summary>
    public static string ToClass(this PdfTableAlign align) => align switch
    {
        PdfTableAlign.Center => "text-center",
        PdfTableAlign.End => "text-right",
        _ => "text-left",
    };
}

/// <summary>The millimetre box of a paper size in an orientation, shared by the page primitives.</summary>
internal static class PdfPageMetrics
{
    /// <summary>ISO A4 width in millimetres.</summary>
    public const double A4Width = 210;

    /// <summary>ISO A4 height in millimetres.</summary>
    public const double A4Height = 297;

    /// <summary>US Letter width in millimetres (8.5 in).</summary>
    public const double LetterWidth = 215.9;

    /// <summary>US Letter height in millimetres (11 in).</summary>
    public const double LetterHeight = 279.4;

    /// <summary>Returns the paper box with the orientation applied.</summary>
    public static (double Width, double Height) Of(PdfPageSize size, PdfOrientation orientation)
    {
        var (width, height) = size == PdfPageSize.Letter
            ? (LetterWidth, LetterHeight)
            : (A4Width, A4Height);

        return orientation == PdfOrientation.Landscape ? (height, width) : (width, height);
    }

    /// <summary>Formats a millimetre value for an inline CSS declaration (invariant, no trailing zeros).</summary>
    public static string ToMillimeters(double value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture) + "mm";
}

/// <summary>One label/value pair in a <see cref="PdfHeader"/>'s meta column.</summary>
/// <param name="Label">The small uppercase label, e.g. <c>Due</c>.</param>
/// <param name="Value">The value; <c>null</c> renders the label only.</param>
public sealed record PdfMetaItem(string Label, string? Value);

/// <summary>One row of a <see cref="PdfTotals"/> summary.</summary>
/// <param name="Label">The row label, e.g. <c>Subtotal</c>.</param>
/// <param name="Value">The already formatted value, e.g. <c>$38,787.50</c>.</param>
/// <param name="Emphasized">Renders the grand total in a heavier, larger style.</param>
public sealed record PdfTotalItem(string Label, string Value, bool Emphasized = false);

/// <summary>A party of an invoice: the seller or the buyer.</summary>
/// <param name="Name">The party name.</param>
/// <param name="Lines">Address, e-mail or phone lines, rendered one paragraph each.</param>
public sealed record PdfParty(string? Name, IReadOnlyList<string?>? Lines = null);

/// <summary>One line item of a <see cref="PdfInvoice"/>.</summary>
/// <param name="Description">What was sold.</param>
/// <param name="Quantity">Units sold; <c>1</c> by default.</param>
/// <param name="UnitPrice">Price per unit before tax.</param>
public sealed record PdfInvoiceLine(string? Description, decimal Quantity = 1, decimal UnitPrice = 0)
{
    /// <summary>The line amount, <see cref="Quantity"/> × <see cref="UnitPrice"/>.</summary>
    public decimal Amount => Quantity * UnitPrice;
}

/// <summary>The page settings a <see cref="PdfDocument"/> cascades to its <see cref="PdfPage"/>s.</summary>
/// <param name="PageSize">The paper size.</param>
/// <param name="Orientation">The paper orientation.</param>
internal sealed record PdfDocumentContext(PdfPageSize PageSize, PdfOrientation Orientation)
{
    /// <summary>A4 portrait, used when a page is rendered outside a document.</summary>
    public static PdfDocumentContext Default { get; } = new(PdfPageSize.A4, PdfOrientation.Portrait);
}
