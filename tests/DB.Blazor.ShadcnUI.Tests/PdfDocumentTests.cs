using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the printable-document family: the <c>pdf-*</c> data slots, the A4/Letter and
/// portrait/landscape paper box cascaded from <c>PdfDocument</c> to <c>PdfPage</c>, the header
/// meta column, the static table/totals/footer markup, the invoice composite's money arithmetic
/// and the single JS entry point (<c>PrintAsync</c> → <c>window.print()</c>). No test needs a
/// browser: the layout is server-rendered and the only interop call is asserted through bUnit.
/// </summary>
public class PdfDocumentTests : BunitContext
{
    private static readonly IReadOnlyList<IReadOnlyList<string?>> SampleRows =
    [
        new string?[] { "Design System License", "1", "$499.00" },
        new string?[] { "Priority Support", "12", "$99.00" },
    ];

    public PdfDocumentTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void PdfDocument_RendersTheDocumentSlotRoleAndExplicitLabel()
    {
        var cut = Render<PdfDocument>(parameters => parameters
            .Add(p => p.Title, "Q1 Financial Report")
            .Add(p => p.AriaLabel, "Quarterly financial report"));

        var root = cut.Find("[data-slot='pdf-document']");
        Assert.Equal("document", root.GetAttribute("role"));
        Assert.Equal("Quarterly financial report", root.GetAttribute("aria-label"));
        Assert.Contains("cn-pdf-document", root.ClassName);
        Assert.Equal("Q1 Financial Report", cut.Find("[data-slot='pdf-document-title']").TextContent.Trim());
    }

    [Fact]
    public void PdfDocument_UsesTheTitleAsTheAccessibleNameWhenNoAriaLabelIsSet()
    {
        var cut = Render<PdfDocument>(parameters => parameters.Add(p => p.Title, "Statement"));

        var root = cut.Find("[data-slot='pdf-document']");
        var title = cut.Find("[data-slot='pdf-document-title']");
        Assert.Null(root.GetAttribute("aria-label"));
        Assert.Equal(title.Id, root.GetAttribute("aria-labelledby"));
        Assert.Contains("sr-only", title.ClassName);
    }

    [Fact]
    public void PdfDocument_DefaultsToA4PortraitAndCascadesItToThePage()
    {
        var cut = Render<PdfDocument>(parameters => parameters.AddChildContent<PdfPage>());

        var root = cut.Find("[data-slot='pdf-document']");
        var page = cut.Find("[data-slot='pdf-page']");
        Assert.Equal("a4", root.GetAttribute("data-page-size"));
        Assert.Equal("portrait", root.GetAttribute("data-orientation"));
        Assert.Equal("a4", page.GetAttribute("data-page-size"));
        Assert.Equal("portrait", page.GetAttribute("data-orientation"));
        Assert.Contains("cn-pdf-document-a4", root.ClassName);
        Assert.Contains("cn-pdf-document-portrait", root.ClassName);
        Assert.Contains("cn-pdf-page-a4", page.ClassName);
        Assert.Contains("cn-pdf-page-portrait", page.ClassName);
        Assert.Contains("w-[var(--pdf-page-width)]", page.ClassName);
        Assert.Contains("min-h-[var(--pdf-page-height)]", page.ClassName);
        Assert.Contains("--pdf-page-width: 210mm", page.GetAttribute("style"));
        Assert.Contains("--pdf-page-height: 297mm", page.GetAttribute("style"));
    }

    [Fact]
    public void PdfDocument_CascadesLetterLandscapeAndSwapsThePaperBox()
    {
        var cut = Render<PdfDocument>(parameters => parameters
            .Add(p => p.PageSize, PdfPageSize.Letter)
            .Add(p => p.Orientation, PdfOrientation.Landscape)
            .AddChildContent<PdfPage>());

        var root = cut.Find("[data-slot='pdf-document']");
        var page = cut.Find("[data-slot='pdf-page']");
        Assert.Equal("letter", root.GetAttribute("data-page-size"));
        Assert.Equal("landscape", root.GetAttribute("data-orientation"));
        Assert.Equal("letter", page.GetAttribute("data-page-size"));
        Assert.Equal("landscape", page.GetAttribute("data-orientation"));
        Assert.Contains("cn-pdf-document-letter", root.ClassName);
        Assert.Contains("cn-pdf-document-landscape", root.ClassName);
        Assert.Contains("cn-pdf-page-letter", page.ClassName);
        Assert.Contains("cn-pdf-page-landscape", page.ClassName);
        Assert.Contains("--pdf-page-width: 279.4mm", page.GetAttribute("style"));
        Assert.Contains("--pdf-page-height: 215.9mm", page.GetAttribute("style"));
    }

    [Fact]
    public void PdfPage_FallsBackToA4PortraitAndKeepsACustomPaddingOutsideADocument()
    {
        var cut = Render<PdfPage>(parameters => parameters
            .Add(p => p.Padding, 20)
            .AddChildContent("<p>Loose page</p>"));

        var page = cut.Find("[data-slot='pdf-page']");
        Assert.Equal("a4", page.GetAttribute("data-page-size"));
        Assert.Equal("portrait", page.GetAttribute("data-orientation"));
        Assert.Contains("cn-pdf-page-a4", page.ClassName);
        Assert.Contains("--pdf-page-width: 210mm", page.GetAttribute("style"));
        Assert.Contains("--pdf-page-padding: 20mm", page.GetAttribute("style"));
        Assert.Contains("Loose page", page.TextContent);
    }

    [Fact]
    public void PdfHeader_RendersLogoTitleSubtitleAndMeta()
    {
        var cut = Render<PdfHeader>(parameters => parameters
            .Add(p => p.Title, "pdfcn")
            .Add(p => p.Subtitle, "Innovative PDF Solutions")
            .Add(p => p.LogoSrc, "/favicon.png")
            .Add(p => p.LogoAlt, "pdfcn logo")
            .Add(p => p.Meta, new[]
            {
                new PdfMetaItem("Invoice", "INV-2026-001"),
                new PdfMetaItem("Due", "March 17, 2026"),
            }));

        var header = cut.Find("[data-slot='pdf-header']");
        Assert.Contains("cn-pdf-header", header.ClassName);
        Assert.Equal("pdfcn", cut.Find("[data-slot='pdf-header-title']").TextContent.Trim());
        Assert.Equal("Innovative PDF Solutions", cut.Find("[data-slot='pdf-header-subtitle']").TextContent.Trim());

        var logo = cut.Find("[data-slot='pdf-header-logo']");
        Assert.Equal("img", logo.TagName.ToLowerInvariant());
        Assert.Equal("/favicon.png", logo.GetAttribute("src"));
        Assert.Equal("pdfcn logo", logo.GetAttribute("alt"));

        var labels = cut.FindAll("[data-slot='pdf-header-meta'] dt");
        var values = cut.FindAll("[data-slot='pdf-header-meta'] dd");
        Assert.Equal(["Invoice", "Due"], labels.Select(node => node.TextContent.Trim()));
        Assert.Equal(["INV-2026-001", "March 17, 2026"], values.Select(node => node.TextContent.Trim()));
    }

    [Fact]
    public void PdfSection_RendersItsHeadingDescriptionAndColumnGrid()
    {
        var cut = Render<PdfSection>(parameters => parameters
            .Add(p => p.Title, "Summary")
            .Add(p => p.Description, "Key figures for the period")
            .Add(p => p.Columns, 3)
            .AddChildContent("<p>Column body</p>"));

        var section = cut.Find("[data-slot='pdf-section']");
        Assert.Equal("3", section.GetAttribute("data-columns"));
        Assert.Equal("Summary", cut.Find("[data-slot='pdf-section-title']").TextContent.Trim());
        Assert.Equal("Key figures for the period", cut.Find("[data-slot='pdf-section-description']").TextContent.Trim());
        Assert.Contains("sm:grid-cols-3", cut.Find("[data-slot='pdf-section-content']").ClassName);
        Assert.Contains("Column body", section.TextContent);
    }

    [Fact]
    public void PdfSection_ClampsColumnsToTheSupportedRange()
    {
        var cut = Render<PdfSection>(parameters => parameters.Add(p => p.Columns, 9));

        Assert.Equal("4", cut.Find("[data-slot='pdf-section']").GetAttribute("data-columns"));
    }

    [Fact]
    public void PdfTable_RendersHeadersRowsAndCells()
    {
        var cut = Render<PdfTable>(parameters => parameters
            .Add(p => p.Headers, new[] { "Description", "Qty", "Amount" })
            .Add(p => p.Rows, SampleRows));

        var table = cut.Find("table[data-slot='pdf-table']");
        Assert.Contains("cn-pdf-table", table.ClassName);

        var headers = cut.FindAll("[data-slot='pdf-table'] th");
        Assert.Equal(["Description", "Qty", "Amount"], headers.Select(node => node.TextContent.Trim()));
        Assert.All(headers, header => Assert.Equal("col", header.GetAttribute("scope")));

        var rows = cut.FindAll("[data-slot='pdf-table-row']");
        Assert.Equal(2, rows.Count);
        Assert.Equal(["Design System License", "1", "$499.00"],
            rows[0].QuerySelectorAll("td").Select(node => node.TextContent.Trim()));
    }

    [Fact]
    public void PdfTable_AppliesPerColumnAlignmentAndPadsShortRows()
    {
        var cut = Render<PdfTable>(parameters => parameters
            .Add(p => p.Headers, new[] { "Description", "Amount" })
            .Add(p => p.ColumnAlign, new[] { PdfTableAlign.Start, PdfTableAlign.End })
            .Add(p => p.Rows, new List<IReadOnlyList<string?>>
            {
                new string?[] { "Only one cell" },
            }));

        var cells = cut.FindAll("[data-slot='pdf-table-row'] td");
        Assert.Equal(2, cells.Count);
        Assert.Contains("text-left", cells[0].ClassName);
        Assert.Contains("text-right", cells[1].ClassName);
        Assert.Equal(string.Empty, cells[1].TextContent.Trim());
    }

    [Fact]
    public void PdfTable_RendersTheCaptionAndZebraRows()
    {
        var cut = Render<PdfTable>(parameters => parameters
            .Add(p => p.Headers, new[] { "Item" })
            .Add(p => p.Rows, SampleRows)
            .Add(p => p.Caption, "Line items")
            .Add(p => p.Zebra, true));

        Assert.Equal("true", cut.Find("[data-slot='pdf-table']").GetAttribute("data-zebra"));
        Assert.Equal("Line items", cut.Find("[data-slot='pdf-table-caption']").TextContent.Trim());
        Assert.All(cut.FindAll("[data-slot='pdf-table-row']"),
            row => Assert.Contains("even:bg-muted/40", row.ClassName));
    }

    [Fact]
    public void PdfTable_RendersAnEmptyBodyWithoutHeadersOrRows()
    {
        var cut = Render<PdfTable>();

        var table = cut.Find("table[data-slot='pdf-table']");
        Assert.NotEmpty(table.QuerySelectorAll("tbody"));
        Assert.Empty(table.QuerySelectorAll("thead"));
        Assert.Empty(table.QuerySelectorAll("tbody tr"));
    }

    [Fact]
    public void PdfTotals_RendersLabelValueRowsAndEmphasizesTheGrandTotal()
    {
        var cut = Render<PdfTotals>(parameters => parameters
            .Add(p => p.Items, new[]
            {
                new PdfTotalItem("Subtotal", "$36,250.00"),
                new PdfTotalItem("Tax", "$2,537.50"),
                new PdfTotalItem("Total", "$38,787.50", Emphasized: true),
            }));

        var rows = cut.FindAll("[data-slot='pdf-total']");
        Assert.Equal(3, rows.Count);
        Assert.Equal(["Subtotal", "Tax", "Total"],
            rows.Select(row => row.QuerySelector("dt")!.TextContent.Trim()));
        Assert.Equal(["$36,250.00", "$2,537.50", "$38,787.50"],
            rows.Select(row => row.QuerySelector("dd")!.TextContent.Trim()));
        Assert.Null(rows[0].GetAttribute("data-emphasized"));
        Assert.Equal("true", rows[2].GetAttribute("data-emphasized"));
        Assert.Contains("font-semibold", rows[2].ClassName);
    }

    [Fact]
    public void PdfFooter_RendersTheTextAndTheLocalizedPageCounter()
    {
        var cut = Render<PdfFooter>(parameters => parameters
            .Add(p => p.Text, "Thank you for your business!")
            .Add(p => p.Page, 1)
            .Add(p => p.PageCount, 1));

        var footer = cut.Find("[data-slot='pdf-footer']");
        Assert.Contains("Thank you for your business!", footer.TextContent);
        Assert.Equal("Page 1 of 1", cut.Find("[data-slot='pdf-footer-page']").TextContent.Trim());
    }

    [Fact]
    public void PdfFooter_OmitsTheCounterUntilBothPageNumbersAreKnown()
    {
        var cut = Render<PdfFooter>(parameters => parameters.Add(p => p.Text, "Draft"));

        Assert.Empty(cut.FindAll("[data-slot='pdf-footer-page']"));
        Assert.Contains("Draft", cut.Find("[data-slot='pdf-footer']").TextContent);
    }

    [Fact]
    public void PdfAddressBlock_RendersTitleNameAndSkipsBlankLines()
    {
        var cut = Render<PdfAddressBlock>(parameters => parameters
            .Add(p => p.Title, "Bill to")
            .Add(p => p.Name, "Client Corp.")
            .Add(p => p.Lines, new[] { "456 Client Ave, Suite 2", " ", "contact@clientcorp.com" }));

        Assert.Equal("Bill to", cut.Find("[data-slot='pdf-address-title']").TextContent.Trim());
        Assert.Equal("Client Corp.", cut.Find("[data-slot='pdf-address-name']").TextContent.Trim());
        var lines = cut.FindAll("[data-slot='pdf-address-line']");
        Assert.Equal(["456 Client Ave, Suite 2", "contact@clientcorp.com"],
            lines.Select(node => node.TextContent.Trim()));
    }

    [Fact]
    public void PdfDocument_RendersItsFooterTextAndPageNumber()
    {
        var cut = Render<PdfDocument>(parameters => parameters
            .Add(p => p.Footer, "Payment due within 30 days")
            .Add(p => p.ShowPageNumber, true));

        var footer = cut.Find("[data-slot='pdf-footer']");
        Assert.Contains("Payment due within 30 days", footer.TextContent);
        Assert.Contains("Page 1 of 1", cut.Find("[data-slot='pdf-footer-page']").TextContent);
    }

    [Fact]
    public void PdfDocument_OmitsTheFooterWhenNothingIsConfigured()
    {
        var cut = Render<PdfDocument>(parameters => parameters.AddChildContent("<p>Sheet</p>"));

        Assert.Empty(cut.FindAll("[data-slot='pdf-footer']"));
        Assert.Empty(cut.FindAll("[data-slot='pdf-footer-page']"));
        Assert.Empty(cut.FindAll("[data-slot='pdf-document-title']"));
    }

    [Fact]
    public async Task PdfDocument_PrintAsyncInvokesTheBrowserPrintDialog()
    {
        JSInterop.SetupVoid("print").SetVoidResult();

        var cut = Render<PdfDocument>();
        await cut.Instance.PrintAsync();

        var invocation = Assert.Single(JSInterop.Invocations["print"]);
        Assert.Empty(invocation.Arguments);
    }

    [Fact]
    public void PdfDocument_RenderingNeverTouchesJavaScript()
    {
        Render<PdfDocument>(parameters => parameters.AddChildContent<PdfPage>());

        Assert.DoesNotContain("print", JSInterop.Invocations.Identifiers);
    }

    [Fact]
    public void PdfDocument_RendersCustomChildContentInsideTheBody()
    {
        var cut = Render<PdfDocument>(parameters => parameters
            .AddChildContent("<p data-testid='custom'>Custom report body</p>"));

        var custom = cut.Find("[data-slot='pdf-document-body'] [data-testid='custom']");
        Assert.Equal("Custom report body", custom.TextContent.Trim());
    }

    [Fact]
    public void PdfDocument_MergesClassAndForwardsUnmatchedAttributes()
    {
        var cut = Render<PdfDocument>(parameters => parameters
            .Add(p => p.Class, "rounded-none")
            .AddUnmatched("data-testid", "document"));

        var root = cut.Find("[data-slot='pdf-document']");
        Assert.Contains("cn-pdf-document", root.ClassName);
        Assert.Contains("rounded-none", root.ClassName);
        Assert.Equal("document", root.GetAttribute("data-testid"));
    }

    [Fact]
    public void PdfDocument_UsesPrintUtilitiesToStripTheOnScreenChrome()
    {
        var cut = Render<PdfDocument>(parameters => parameters
            .AddChildContent<PdfPage>());

        var root = cut.Find("[data-slot='pdf-document']");
        var page = cut.Find("[data-slot='pdf-page']");
        Assert.Contains("print:bg-white", root.ClassName);
        Assert.Contains("print:p-0", root.ClassName);
        Assert.Contains("print:break-inside-avoid", page.ClassName);
        Assert.Contains("print:shadow-none", page.ClassName);
        Assert.Contains("print:w-auto", page.ClassName);
        Assert.Contains("print:min-h-0", page.ClassName);
        Assert.Contains("print:break-after-page", page.ClassName);
        Assert.Contains("last:print:break-after-auto", page.ClassName);
    }

    [Fact]
    public void PdfInvoice_RendersMetaPartiesItemsAndNotes()
    {
        var cut = Render<PdfInvoice>(parameters => parameters
            .Add(p => p.InvoiceNumber, "INV-2026-001")
            .Add(p => p.InvoiceDate, "February 17, 2026")
            .Add(p => p.DueDate, "March 17, 2026")
            .Add(p => p.From, new PdfParty("pdfcn", new[] { "Nagpur, IN", "hello@pdfcn.app" }))
            .Add(p => p.To, new PdfParty("Client Corp.", new[] { "456 Client Ave, Suite 2" }))
            .Add(p => p.Items, new[]
            {
                new PdfInvoiceLine("Web Development", 1, 12_500m),
                new PdfInvoiceLine("Consulting", 10, 1_500m),
            })
            .Add(p => p.Culture, CultureInfo.InvariantCulture)
            .Add(p => p.Notes, "Thank you for your business!"));

        var invoice = cut.Find("[data-slot='pdf-invoice']");
        Assert.Contains("cn-pdf-invoice", invoice.ClassName);
        Assert.Equal("Invoice", cut.Find("[data-slot='pdf-header-title']").TextContent.Trim());
        Assert.Equal("INV-2026-001", cut.Find("[data-slot='pdf-header-subtitle']").TextContent.Trim());

        var metaValues = cut.FindAll("[data-slot='pdf-header-meta'] dd")
            .Select(node => node.TextContent.Trim()).ToArray();
        Assert.Equal(["February 17, 2026", "March 17, 2026"], metaValues);

        var addresses = cut.FindAll("[data-slot='pdf-address-block']");
        Assert.Equal(2, addresses.Count);
        Assert.Equal(["From", "Bill to"],
            addresses.Select(node => node.QuerySelector("[data-slot='pdf-address-title']")!.TextContent.Trim()));
        Assert.Contains("Client Corp.", addresses[1].TextContent);

        var rows = cut.FindAll("[data-slot='pdf-table-row']");
        Assert.Equal(2, rows.Count);
        Assert.Equal(["Web Development", "1", "$12,500.00", "$12,500.00"],
            rows[0].QuerySelectorAll("td").Select(node => node.TextContent.Trim()));
        Assert.Contains("Thank you for your business!", cut.Find("[data-slot='pdf-invoice-notes']").TextContent);
    }

    [Fact]
    public void PdfInvoice_ComputesSubtotalAndTotalWhenOnlyItemsAndTaxAreGiven()
    {
        var cut = Render<PdfInvoice>(parameters => parameters
            .Add(p => p.Items, new[]
            {
                new PdfInvoiceLine("Web Development", 1, 12_500m),
                new PdfInvoiceLine("Consulting", 10, 150m),
            })
            .Add(p => p.Tax, 1_325m)
            .Add(p => p.Culture, CultureInfo.InvariantCulture));

        var values = cut.FindAll("[data-slot='pdf-total'] dd")
            .Select(node => node.TextContent.Trim()).ToArray();
        Assert.Equal(["$14,000.00", "$1,325.00", "$15,325.00"], values);
    }

    [Fact]
    public void PdfInvoice_HonoursExplicitTotals()
    {
        var cut = Render<PdfInvoice>(parameters => parameters
            .Add(p => p.Items, new[] { new PdfInvoiceLine("Retainer", 1, 100m) })
            .Add(p => p.Subtotal, 90m)
            .Add(p => p.Tax, 5m)
            .Add(p => p.Total, 95m)
            .Add(p => p.Culture, CultureInfo.InvariantCulture));

        var values = cut.FindAll("[data-slot='pdf-total'] dd")
            .Select(node => node.TextContent.Trim()).ToArray();
        Assert.Equal(["$90.00", "$5.00", "$95.00"], values);
    }

    [Fact]
    public void PdfInvoice_FormatsMoneyWithTheRequestedCultureAndSymbol()
    {
        var cut = Render<PdfInvoice>(parameters => parameters
            .Add(p => p.Items, new[] { new PdfInvoiceLine("Licence", 1, 1_234.5m) })
            .Add(p => p.CurrencySymbol, "€")
            .Add(p => p.Culture, CultureInfo.GetCultureInfo("de-DE")));

        Assert.Equal("€1.234,50", cut.FindAll("[data-slot='pdf-total'] dd")[0].TextContent.Trim());
        Assert.Equal("1", cut.FindAll("[data-slot='pdf-table-row'] td")[1].TextContent.Trim());
    }
}
