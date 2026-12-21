using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A printable invoice composite (pdfcn <c>invoice-classic</c>): parties, line items and a
/// subtotal/tax/total summary, assembled from the <see cref="PdfDocument"/> primitives.
/// </summary>
/// <remarks>
/// <para>
/// The component is body-only: put it inside a <see cref="PdfDocument"/> and a
/// <see cref="PdfPage"/>. It computes the subtotal when <see cref="Subtotal"/> is omitted and the
/// total when <see cref="Total"/> is omitted, so a host can pass either the raw line items or the
/// figures already calculated by its billing system.
/// </para>
/// <para>
/// Money uses <see cref="CurrencySymbol"/> plus <c>N2</c> in <see cref="Culture"/>. The default
/// culture is the library's <see cref="ShadcnLocalizer.CurrentCulture"/> (English unless the host
/// opts in), which keeps the rendered markup predictable in tests.
/// </para>
/// </remarks>
public partial class PdfInvoice : ShadcnPart
{
    /// <summary>The document heading; defaults to the localized word <c>Invoice</c>.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>The invoice number, rendered as the header subtitle.</summary>
    [Parameter]
    public string? InvoiceNumber { get; set; }

    /// <summary>The issue date, rendered as the first meta value.</summary>
    [Parameter]
    public string? InvoiceDate { get; set; }

    /// <summary>The payment due date, rendered as the second meta value.</summary>
    [Parameter]
    public string? DueDate { get; set; }

    /// <summary>The seller.</summary>
    [Parameter]
    public PdfParty? From { get; set; }

    /// <summary>The buyer ("Bill to").</summary>
    [Parameter]
    public PdfParty? To { get; set; }

    /// <summary>The line items; the subtotal is summed from them when <see cref="Subtotal"/> is omitted.</summary>
    [Parameter]
    public IReadOnlyList<PdfInvoiceLine>? Items { get; set; }

    /// <summary>The pre-tax amount; computed from <see cref="Items"/> when omitted.</summary>
    [Parameter]
    public decimal? Subtotal { get; set; }

    /// <summary>The tax amount; <c>0</c> when omitted.</summary>
    [Parameter]
    public decimal? Tax { get; set; }

    /// <summary>The grand total; <see cref="Subtotal"/> + <see cref="Tax"/> when omitted.</summary>
    [Parameter]
    public decimal? Total { get; set; }

    /// <summary>The currency prefix, <c>$</c> by default; an empty string renders a bare number.</summary>
    [Parameter]
    public string? CurrencySymbol { get; set; } = "$";

    /// <summary>Formatting culture for quantities and money; the library's UI culture by default.</summary>
    [Parameter]
    public CultureInfo? Culture { get; set; }

    /// <summary>A footer note under the totals, e.g. payment terms.</summary>
    [Parameter]
    public string? Notes { get; set; }

    /// <summary>An image URL for the header logo.</summary>
    [Parameter]
    public string? LogoSrc { get; set; }

    /// <summary>A custom header logo fragment.</summary>
    [Parameter]
    public RenderFragment? Logo { get; set; }

    private CultureInfo EffectiveCulture => Culture ?? ShadcnLocalizer.CurrentCulture;

    private string EffectiveTitle => Title ?? ShadcnLocalizer.Get("Invoice");

    private IReadOnlyList<PdfInvoiceLine>? _subtotalSource;
    private decimal? _subtotalSourceValue;

    private decimal SubtotalValue
    {
        get
        {
            if (Subtotal is { } subtotal)
            {
                return subtotal;
            }

            var items = Items;
            if (ReferenceEquals(_subtotalSource, items) && _subtotalSourceValue is { } cached)
            {
                return cached;
            }

            var sum = items?.Sum(item => item.Amount) ?? 0;
            _subtotalSource = items;
            _subtotalSourceValue = sum;
            return sum;
        }
    }

    private decimal TaxValue => Tax ?? 0;

    private decimal TotalValue => Total ?? SubtotalValue + TaxValue;

    private string? _metaDate;
    private string? _metaDueDate;
    private CultureInfo? _metaCulture;
    private IReadOnlyList<PdfMetaItem>? _metaCache;

    private IReadOnlyList<PdfMetaItem> MetaItems
    {
        get
        {
            var culture = ShadcnLocalizer.CurrentCulture;
            if (_metaCache is not null
                && string.Equals(_metaDate, InvoiceDate, StringComparison.Ordinal)
                && string.Equals(_metaDueDate, DueDate, StringComparison.Ordinal)
                && ReferenceEquals(_metaCulture, culture))
            {
                return _metaCache;
            }

            var items = new List<PdfMetaItem>(2);
            if (!string.IsNullOrWhiteSpace(InvoiceDate))
            {
                items.Add(new PdfMetaItem(ShadcnLocalizer.Get("Date"), InvoiceDate));
            }

            if (!string.IsNullOrWhiteSpace(DueDate))
            {
                items.Add(new PdfMetaItem(ShadcnLocalizer.Get("Due date"), DueDate));
            }

            _metaDate = InvoiceDate;
            _metaDueDate = DueDate;
            _metaCulture = culture;
            _metaCache = items;
            return items;
        }
    }

    private IReadOnlyList<string?> TableHeaders =>
    [
        ShadcnLocalizer.Get("Description"),
        ShadcnLocalizer.Get("Qty"),
        ShadcnLocalizer.Get("Rate"),
        ShadcnLocalizer.Get("Amount"),
    ];

    private IReadOnlyList<PdfTableAlign> TableAlign =>
    [
        PdfTableAlign.Start,
        PdfTableAlign.Center,
        PdfTableAlign.End,
        PdfTableAlign.End,
    ];

    private IReadOnlyList<PdfInvoiceLine>? _rowsSource;
    private CultureInfo? _rowsCulture;
    private string? _rowsCurrency;
    private IReadOnlyList<IReadOnlyList<string?>>? _rowsCache;

    private IReadOnlyList<IReadOnlyList<string?>> TableRows
    {
        get
        {
            var items = Items;
            var culture = EffectiveCulture;
            var currency = CurrencySymbol;
            if (_rowsCache is not null
                && ReferenceEquals(_rowsSource, items)
                && ReferenceEquals(_rowsCulture, culture)
                && string.Equals(_rowsCurrency, currency, StringComparison.Ordinal))
            {
                return _rowsCache;
            }

            if (items is null || items.Count == 0)
            {
                _rowsSource = items;
                _rowsCulture = culture;
                _rowsCurrency = currency;
                _rowsCache = [];
                return _rowsCache;
            }

            var rows = new List<IReadOnlyList<string?>>(items.Count);
            for (var index = 0; index < items.Count; index++)
            {
                var item = items[index];
                rows.Add(new string?[]
                {
                    item.Description,
                    item.Quantity.ToString("0.##", culture),
                    Money(item.UnitPrice),
                    Money(item.Amount),
                });
            }

            _rowsSource = items;
            _rowsCulture = culture;
            _rowsCurrency = currency;
            _rowsCache = rows;
            return rows;
        }
    }

    private IReadOnlyList<PdfTotalItem> TotalsItems =>
    [
        new(ShadcnLocalizer.Get("Subtotal"), Money(SubtotalValue)),
        new(ShadcnLocalizer.Get("Tax"), Money(TaxValue)),
        new(ShadcnLocalizer.Get("Total"), Money(TotalValue), true),
    ];

    private string Money(decimal value) =>
        string.Concat(CurrencySymbol ?? string.Empty, value.ToString("N2", EffectiveCulture));


    private string? Classes => MergeClass("cn-pdf-invoice flex flex-col gap-6");

}
