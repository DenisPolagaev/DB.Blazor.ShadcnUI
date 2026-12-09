using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphInvoice : ShadcnComponent
{
    /// <summary>The title drawn as <c>[ TITLE ]</c> on the top edge.</summary>
    [Parameter] public string? Title { get; set; }

    private bool _showQty;
    private bool _showRate;
    private int _columns = 2;

    /// <summary>The issuing party.</summary>
    [Parameter] public GraphInvoiceParty? From { get; set; }

    /// <summary>The billed party.</summary>
    [Parameter] public GraphInvoiceParty? To { get; set; }

    /// <summary>Metadata pairs such as invoice number and dates.</summary>
    [Parameter] public IReadOnlyList<GraphInvoiceMeta>? Meta { get; set; }

    /// <summary>The line items.</summary>
    [Parameter] public IReadOnlyList<GraphInvoiceItem> Items { get; set; } = [];

    /// <summary>The totals, drawn under the items.</summary>
    [Parameter] public IReadOnlyList<GraphInvoiceTotal>? Totals { get; set; }

    /// <summary>A note under the totals.</summary>
    [Parameter] public string? Note { get; set; }

    [Parameter] public GraphFrameStyle Frame { get; set; } = GraphFrameStyle.Box;

    [Parameter] public GraphPalette Palette { get; set; } = GraphPalette.Mono;

    [Parameter] public string Corner { get; set; } = "+";

    [Parameter] public string? BodyClass { get; set; }

    protected override void OnParametersSet()
    {
        _showQty = Items.Any(item => item.Qty is not null);
        _showRate = Items.Any(item => item.Rate is not null);
        _columns = 1 + (_showQty ? 1 : 0) + (_showRate ? 1 : 0) + 1;
    }
}
