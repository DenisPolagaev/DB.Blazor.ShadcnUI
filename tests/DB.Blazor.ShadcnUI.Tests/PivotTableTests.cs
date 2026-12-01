using System.Globalization;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the Pivot Table contract: the nested row/column header tree, the five aggregates, the row,
/// column and grand totals, expand/collapse, header and value sorting, empty and null buckets,
/// culture-aware formatting, the custom cell template and the ARIA/table markup.
/// </summary>
[Collection("Localization")]
public class PivotTableTests : BunitContext
{
    public PivotTableTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ShadcnLocalizer.UseEnglish();
    }

    protected override void Dispose(bool disposing)
    {
        ShadcnLocalizer.UseEnglish();
        base.Dispose(disposing);
    }

    private sealed record Sale(string? Region, string? Category, int Year, decimal Amount, decimal? Discount);

    private static readonly Sale[] Sales =
    [
        new("South", "Software", 2024, 400m, null),
        new("North", "Software", 2024, 1000m, 5m),
        new("North", "Software", 2025, 500m, null),
        new("North", "Hardware", 2024, 250m, null),
        new("South", "Hardware", 2025, 600m, 10m),
    ];

    private static readonly PivotField<Sale> RegionField = new()
    {
        Id = "region",
        Header = "Region",
        Key = sale => sale.Region,
    };

    private static readonly PivotField<Sale> CategoryField = new()
    {
        Id = "category",
        Header = "Category",
        Key = sale => sale.Category,
    };

    private static readonly PivotField<Sale> YearField = new()
    {
        Id = "year",
        Header = "Year",
        Key = sale => sale.Year.ToString(CultureInfo.InvariantCulture),
    };

    private static readonly PivotMeasure<Sale> AmountMeasure = new()
    {
        Id = "amount",
        Header = "Amount",
        Value = sale => sale.Amount,
        Format = "N0",
    };

    private static IReadOnlyList<PivotField<Sale>> OneRowField => [RegionField];

    private static IReadOnlyList<PivotField<Sale>> TwoRowFields => [RegionField, CategoryField];

    private static IReadOnlyList<PivotField<Sale>> OneColumnField => [YearField];

    private IRenderedComponent<PivotTable<Sale>> RenderPivot(
        Action<ComponentParameterCollectionBuilder<PivotTable<Sale>>>? configure = null,
        IReadOnlyList<PivotField<Sale>>? rows = null,
        IReadOnlyList<PivotField<Sale>>? columns = null,
        IReadOnlyList<PivotMeasure<Sale>>? measures = null,
        IReadOnlyList<Sale>? items = null)
    {
        return Render<PivotTable<Sale>>(parameters =>
        {
            parameters
                .Add(pivot => pivot.Items, items ?? Sales)
                .Add(pivot => pivot.Rows, rows ?? OneRowField)
                .Add(pivot => pivot.Columns, columns ?? OneColumnField)
                .Add(pivot => pivot.Measures, measures ?? [AmountMeasure]);
            configure?.Invoke(parameters);
        });
    }

    private static string RowCell(IRenderedComponent<PivotTable<Sale>> cut, string rowPath, string columnPath) =>
        cut.Find($"tr[data-row-path='{rowPath}'] td[data-slot='pivot-cell'][data-column-path='{columnPath}']")
            .TextContent.Trim();

    private static string RowTotal(IRenderedComponent<PivotTable<Sale>> cut, string rowPath, string measure = "amount") =>
        cut.Find($"tr[data-row-path='{rowPath}'] td[data-slot='pivot-total'][data-total='row'][data-measure='{measure}']")
            .TextContent.Trim();

    private static string TotalCell(IRenderedComponent<PivotTable<Sale>> cut, string columnPath, string measure = "amount") =>
        cut.Find($"td[data-slot='pivot-total'][data-total='column'][data-column-path='{columnPath}'][data-measure='{measure}']")
            .TextContent.Trim();

    private static string GrandTotal(IRenderedComponent<PivotTable<Sale>> cut, string measure = "amount") =>
        cut.Find($"td[data-slot='pivot-total'][data-total='grand'][data-measure='{measure}']").TextContent.Trim();

    private static IReadOnlyList<string> RowLabels(IRenderedComponent<PivotTable<Sale>> cut) =>
        cut.FindAll("tr[data-slot='pivot-row']").Select(row => row.GetAttribute("data-row-path") ?? string.Empty).ToList();

    private static IReadOnlyList<string> HeaderLabels(IRenderedComponent<PivotTable<Sale>> cut, int level) =>
        cut.FindAll($"th[data-slot='pivot-column-header'][data-level='{level}']")
            .Select(cell => cell.TextContent.Replace("\u2191", string.Empty).Replace("\u2193", string.Empty).Trim())
            .ToList();

    private static string N0(decimal value) => value.ToString("N0", CultureInfo.GetCultureInfo("en"));

    [Fact]
    public void PivotTable_RendersTheTableSlotsAndTheAccessibleTable()
    {
        var cut = RenderPivot();

        var root = cut.Find("[data-slot='pivot-table']");
        Assert.Equal("default", root.GetAttribute("data-density"));
        Assert.Equal("true", root.GetAttribute("data-expandable"));
        Assert.Equal("true", root.GetAttribute("data-sortable"));

        var table = cut.Find("table[data-slot='table']");
        Assert.Equal("Pivot table", table.GetAttribute("aria-label"));
        Assert.NotNull(cut.Find("thead[data-slot='table-header']"));
        Assert.NotNull(cut.Find("tbody[data-slot='table-body']"));
        Assert.NotNull(cut.Find("tfoot[data-slot='table-footer']"));
        Assert.Equal(2, cut.FindAll("tr[data-slot='pivot-row']").Count);
        Assert.Equal(2, cut.FindAll("tbody th[data-slot='pivot-row-header']").Count);
    }

    [Fact]
    public void PivotTable_GroupsRowsByTheFieldAndAggregatesTheMeasure()
    {
        var cut = RenderPivot();

        Assert.Equal(N0(400m), RowCell(cut, "South", "2024"));
        Assert.Equal(N0(1250m), RowCell(cut, "North", "2024"));
        Assert.Equal(N0(500m), RowCell(cut, "North", "2025"));
        Assert.Equal(N0(600m), RowCell(cut, "South", "2025"));
    }

    [Fact]
    public void PivotTable_NestsMultipleRowFieldsAndAggregatesEveryLevel()
    {
        var cut = RenderPivot(
            configure: parameters => parameters.Add(pivot => pivot.DefaultExpandedDepth, 2),
            rows: TwoRowFields);

        Assert.Equal(
            ["South", "South|Software", "South|Hardware", "North", "North|Software", "North|Hardware"],
            RowLabels(cut));

        Assert.Equal(N0(400m), RowCell(cut, "South|Software", "2024"));
        Assert.Equal(N0(600m), RowCell(cut, "South|Hardware", "2025"));
        Assert.Equal(N0(1000m), RowCell(cut, "North|Software", "2024"));
        Assert.Equal(N0(250m), RowCell(cut, "North|Hardware", "2024"));

        // A parent group reports the aggregate of its whole subtree.
        Assert.Equal(N0(1250m), RowCell(cut, "North", "2024"));
    }

    [Fact]
    public void PivotTable_BuildsNestedColumnHeadersFromTheDistinctKeys()
    {
        var cut = RenderPivot(columns: [YearField, CategoryField]);

        var top = cut.FindAll("th[data-slot='pivot-column-header'][data-level='0']");
        Assert.Equal(["2024", "2025"], HeaderLabels(cut, 0));
        Assert.Equal("2", top[0].GetAttribute("colspan"));
        Assert.Equal("2", top[1].GetAttribute("colspan"));

        Assert.Equal(["Software", "Hardware", "Software", "Hardware"], HeaderLabels(cut, 1));
    }

    [Fact]
    public void PivotTable_AppliesTheAverageAggregate()
    {
        var cut = RenderPivot(
            configure: parameters => parameters.Add(pivot => pivot.Aggregate, PivotAggregate.Average));

        Assert.Equal("625", RowCell(cut, "North", "2024"));
        Assert.Equal("400", RowCell(cut, "South", "2024"));
    }

    [Fact]
    public void PivotTable_CountsOnlyNonNullValues()
    {
        var discounts = new PivotMeasure<Sale>
        {
            Id = "discounts",
            Header = "Discounts",
            Value = sale => sale.Discount,
            Aggregate = PivotAggregate.Count,
        };

        var cut = RenderPivot(measures: [discounts]);

        // North 2024 has one discounted row (1000), South 2024 has none.
        Assert.Equal("1", RowCell(cut, "North", "2024"));
        Assert.Equal("0", RowCell(cut, "South", "2024"));
        Assert.Equal("1", RowTotal(cut, "North", "discounts"));
    }

    [Fact]
    public void PivotTable_ComputesMinAndMaxPerMeasure()
    {
        var min = new PivotMeasure<Sale>
        {
            Id = "min",
            Header = "Min",
            Value = sale => sale.Amount,
            Aggregate = PivotAggregate.Min,
            Format = "N0",
        };
        var max = new PivotMeasure<Sale>
        {
            Id = "max",
            Header = "Max",
            Value = sale => sale.Amount,
            Aggregate = PivotAggregate.Max,
            Format = "N0",
        };

        var cut = RenderPivot(measures: [min, max]);

        Assert.Equal(N0(250m), cut.Find("tr[data-row-path='North'] td[data-measure='min'][data-column-path='2024']").TextContent.Trim());
        var maxCell = cut.Find("tr[data-row-path='North'] td[data-measure='max'][data-column-path='2024']");
        Assert.Equal(N0(1000m), maxCell.TextContent.Trim());
    }

    [Fact]
    public void PivotTable_FallsBackToTheTableAggregateAndLetsAMeasureOverrideIt()
    {
        var sum = new PivotMeasure<Sale>
        {
            Id = "sum",
            Header = "Sum",
            Value = sale => sale.Amount,
            Aggregate = PivotAggregate.Sum,
            Format = "N0",
        };
        var inherited = new PivotMeasure<Sale>
        {
            Id = "max",
            Header = "Max",
            Value = sale => sale.Amount,
            Format = "N0",
        };

        var cut = RenderPivot(
            configure: parameters => parameters.Add(pivot => pivot.Aggregate, PivotAggregate.Max),
            measures: [sum, inherited]);

        Assert.Equal(N0(1250m), cut.Find("tr[data-row-path='North'] td[data-measure='sum'][data-column-path='2024']").TextContent.Trim());
        var inheritedCell = cut.Find("tr[data-row-path='North'] td[data-measure='max'][data-column-path='2024']");
        Assert.Equal(N0(1000m), inheritedCell.TextContent.Trim());
    }

    [Fact]
    public void PivotTable_RendersRowTotals()
    {
        var cut = RenderPivot();

        Assert.Equal(N0(1750m), RowTotal(cut, "North"));
        Assert.Equal(N0(1000m), RowTotal(cut, "South"));

        var header = cut.Find("th[data-total-header='true'][data-measure='amount']");
        Assert.Equal("Total", header.TextContent.Trim());
    }

    [Fact]
    public void PivotTable_RendersColumnTotals()
    {
        var cut = RenderPivot();

        Assert.Equal(N0(1650m), TotalCell(cut, "2024"));
        Assert.Equal(N0(1100m), TotalCell(cut, "2025"));
        Assert.Equal("Total", cut.Find("tfoot th[data-slot='pivot-row-header']").TextContent.Trim());
    }

    [Fact]
    public void PivotTable_VirtualizesTheVisibleRows()
    {
        var cut = RenderPivot(configure: parameters => parameters.Add(pivot => pivot.Virtualize, true));

        Assert.NotEmpty(cut.FindAll("tbody tr[data-slot='pivot-row']"));
        Assert.Equal(N0(1250m), RowCell(cut, "North", "2024"));
    }

    [Fact]
    public void PivotTable_KeepsTheTotalColumnValuesWhenRowTotalsAreOffButTheGrandTotalIsOn()
    {
        var cut = RenderPivot(configure: parameters => parameters.Add(pivot => pivot.ShowRowTotals, false));

        // The grand total lives in the footer intersection, so the total column still exists; it
        // must show the row aggregate instead of a column of em dashes (the old behaviour).
        Assert.Equal(N0(1750m), RowTotal(cut, "North"));
        Assert.Equal(N0(2750m), GrandTotal(cut));
    }

    [Fact]
    public void PivotTable_RendersTheGrandTotalAndCanHideIt()
    {
        var cut = RenderPivot();
        Assert.Equal(N0(2750m), GrandTotal(cut));

        var hidden = RenderPivot(configure: parameters => parameters
            .Add(pivot => pivot.ShowGrandTotal, false)
            .Add(pivot => pivot.ShowRowTotals, false));
        Assert.Empty(hidden.FindAll("td[data-slot='pivot-total'][data-total='grand']"));
        Assert.Empty(hidden.FindAll("td[data-slot='pivot-total'][data-total='row']"));
        Assert.NotNull(hidden.Find("tbody td[data-slot='pivot-cell']"));
    }

    [Fact]
    public void PivotTable_ExpandsAndCollapsesARowGroup()
    {
        var cut = RenderPivot(rows: TwoRowFields);

        Assert.Equal(["South", "North"], RowLabels(cut));

        var expander = cut.Find("tr[data-row-path='North'] button[data-slot='pivot-expander']");
        Assert.Equal("false", expander.GetAttribute("aria-expanded"));
        Assert.Equal("Expand North", expander.GetAttribute("aria-label"));

        expander.Click();

        Assert.Equal(["South", "North", "North|Software", "North|Hardware"], RowLabels(cut));
        var reopened = cut.Find("tr[data-row-path='North'] button[data-slot='pivot-expander']");
        Assert.Equal("true", reopened.GetAttribute("aria-expanded"));
        Assert.Equal("Collapse North", reopened.GetAttribute("aria-label"));

        reopened.Click();
        Assert.Equal(["South", "North"], RowLabels(cut));
    }

    [Fact]
    public void PivotTable_DefaultExpandedDepthOpensTheConfiguredLevels()
    {
        var cut = RenderPivot(
            configure: parameters => parameters.Add(pivot => pivot.DefaultExpandedDepth, 1),
            rows: TwoRowFields);

        Assert.Equal(["South", "South|Software", "South|Hardware", "North", "North|Software", "North|Hardware"],
            RowLabels(cut));
        Assert.Equal("true", cut.Find("tr[data-row-path='South'] button[data-slot='pivot-expander']")
            .GetAttribute("aria-expanded"));
    }

    [Fact]
    public void PivotTable_WhenNotExpandable_RendersEveryLevelWithoutExpanders()
    {
        var cut = RenderPivot(
            configure: parameters => parameters.Add(pivot => pivot.Expandable, false),
            rows: TwoRowFields);

        Assert.Equal(6, cut.FindAll("tr[data-slot='pivot-row']").Count);
        Assert.Empty(cut.FindAll("button[data-slot='pivot-expander']"));
        Assert.Equal("false", cut.Find("[data-slot='pivot-table']").GetAttribute("data-expandable"));
    }

    [Fact]
    public void PivotTable_SortsRowsByLabelAscendingDescendingThenNone()
    {
        var cut = RenderPivot();
        Assert.Equal(["South", "North"], RowLabels(cut));

        var sort = cut.Find("button[data-slot='pivot-sort'][data-field='region']");
        sort.Click();
        Assert.Equal(["North", "South"], RowLabels(cut));
        Assert.Equal("ascending", cut.Find("th[data-field='region']").GetAttribute("aria-sort"));

        sort.Click();
        Assert.Equal(["South", "North"], RowLabels(cut));
        Assert.Equal("descending", cut.Find("th[data-field='region']").GetAttribute("aria-sort"));

        sort.Click();
        Assert.Equal(["South", "North"], RowLabels(cut));
        Assert.Equal("none", cut.Find("th[data-field='region']").GetAttribute("aria-sort"));
    }

    [Fact]
    public void PivotTable_SortsColumnsByKey()
    {
        // Reverse the item order so the first-seen order is 2025, 2024.
        var cut = RenderPivot(items: Sales.Reverse().ToArray());
        Assert.Equal(["2025", "2024"], HeaderLabels(cut, 0));

        cut.Find("button[data-slot='pivot-sort'][data-field='year']").Click();
        Assert.Equal(["2024", "2025"], HeaderLabels(cut, 0));
        Assert.Equal("ascending", cut.Find("th[data-field='year'][data-level='0']").GetAttribute("aria-sort"));
    }

    [Fact]
    public void PivotTable_SortsRowsByTheAggregatedValue()
    {
        var cut = RenderPivot(items:
        [
            .. Sales.Where(sale => sale.Region == "North"),
            .. Sales.Where(sale => sale.Region == "South"),
        ]);
        Assert.Equal(["North", "South"], RowLabels(cut));

        var sort = cut.FindAll("button[data-slot='pivot-sort'][data-measure='amount']")[0];
        sort.Click();

        Assert.Equal(["South", "North"], RowLabels(cut));
        cut.FindAll("button[data-slot='pivot-sort'][data-measure='amount']")[0].Click();
        Assert.Equal(["North", "South"], RowLabels(cut));
        Assert.Equal("descending", cut.FindAll("th[data-measure='amount']")[0].GetAttribute("aria-sort"));
    }

    [Fact]
    public void PivotTable_RendersTheEmptyTextWithoutData()
    {
        var cut = RenderPivot(items: []);

        Assert.Equal("No data.", cut.Find("[data-slot='pivot-empty']").TextContent.Trim());
        Assert.Empty(cut.FindAll("tr[data-slot='pivot-row']:not([data-empty='true'])"));
    }

    [Fact]
    public void PivotTable_GroupsNullKeysAsBlankAndRendersEmptyCellsWithADash()
    {
        Sale[] sales =
        [
            new(null, "Software", 2024, 100m, null),
            new("North", "Software", 2024, 200m, null),
            new("North", "Software", 2025, 300m, null),
        ];

        var cut = RenderPivot(items: sales);

        Assert.Equal(["(blank)", "North"], RowLabels(cut));
        Assert.Equal("(blank)", cut.Find("tr[data-depth='0'] th[data-slot='pivot-row-header']").TextContent.Trim());
        Assert.Equal("100", RowCell(cut, "(blank)", "2024"));

        // The blank group has no 2025 bucket at all.
        Assert.Equal("\u2014", RowCell(cut, "(blank)", "2025"));
    }

    [Fact]
    public void PivotTable_FormatsWithTheMeasureFormatAndTheCustomFormatter()
    {
        var formatted = new PivotMeasure<Sale>
        {
            Id = "amount",
            Header = "Amount",
            Value = sale => sale.Amount,
            Format = "C0",
            Formatter = value => string.Create(CultureInfo.InvariantCulture, $"EUR {value:0}"),
        };

        var cut = RenderPivot(measures: [formatted]);
        Assert.Equal("EUR 1250", RowCell(cut, "North", "2024"));
    }

    [Fact]
    public void PivotTable_UsesTheCurrentCultureForNumberFormatting()
    {
        ShadcnLocalizer.Culture = CultureInfo.GetCultureInfo("ru-RU");
        var measure = new PivotMeasure<Sale>
        {
            Id = "amount",
            Header = "Amount",
            Value = sale => sale.Amount,
            Format = "N2",
        };

        var cut = RenderPivot(measures: [measure]);

        Assert.Equal(1250m.ToString("N2", CultureInfo.GetCultureInfo("ru-RU")), RowCell(cut, "North", "2024"));
    }

    [Fact]
    public void PivotTable_RendersTheCustomCellTemplate()
    {
        var cut = RenderPivot(configure: parameters => parameters.Add(
            pivot => pivot.CellTemplate,
            context => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "data-testid", "custom-cell");
                builder.AddAttribute(2, "data-total", context.IsTotal.ToString());
                builder.AddContent(3, context.FormattedValue);
                builder.CloseElement();
            }));

        Assert.NotEmpty(cut.FindAll("[data-testid='custom-cell']"));
        var cell = cut.Find("tr[data-row-path='North'] td[data-column-path='2024'] [data-testid='custom-cell']");
        Assert.Equal("False", cell.GetAttribute("data-total"));
        Assert.Equal(N0(1250m), cell.TextContent.Trim());
        Assert.Contains(
            cut.FindAll("[data-testid='custom-cell']"),
            element => element.GetAttribute("data-total") == "True");
    }

    [Fact]
    public void PivotTable_WhenNotSortable_RendersPlainHeaders()
    {
        var cut = RenderPivot(configure: parameters => parameters.Add(pivot => pivot.Sortable, false));

        Assert.Empty(cut.FindAll("button[data-slot='pivot-sort']"));
        Assert.Null(cut.Find("th[data-field='region']").GetAttribute("aria-sort"));
        Assert.Equal("false", cut.Find("[data-slot='pivot-table']").GetAttribute("data-sortable"));
    }

    [Fact]
    public void PivotTable_UsesTheCompactDensityAndRightAlignsNumbers()
    {
        var cut = RenderPivot(configure: parameters => parameters.Add(pivot => pivot.Density, DataTableDensity.Compact));

        Assert.Equal("compact", cut.Find("[data-slot='pivot-table']").GetAttribute("data-density"));
        var cell = cut.Find("td[data-slot='pivot-cell']");
        Assert.Contains("text-right", cell.ClassName);
        Assert.Contains("tabular-nums", cell.GetAttribute("style"));
    }

    [Fact]
    public void PivotTable_ExposesScopeAndHeaderRoles()
    {
        var cut = RenderPivot(configure: parameters => parameters.Add(pivot => pivot.DefaultExpandedDepth, 2),
            rows: TwoRowFields);

        Assert.All(cut.FindAll("th[data-slot='pivot-column-header']"),
            header => Assert.Equal("col", header.GetAttribute("scope")));
        Assert.All(cut.FindAll("tbody th[data-slot='pivot-row-header']:not([data-empty='true'])"),
            header => Assert.Equal("row", header.GetAttribute("scope")));
        Assert.Equal("Pivot table", cut.Find("table").GetAttribute("aria-label"));
        Assert.All(cut.FindAll("button[data-slot='pivot-expander']"),
            expander => Assert.NotNull(expander.GetAttribute("aria-expanded")));
    }
}
