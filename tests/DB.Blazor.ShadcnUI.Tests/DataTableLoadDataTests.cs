using System.Linq.Expressions;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the F2 server-side contract: <see cref="DataTable{TItem}.LoadData"/> raises one typed
/// request after the first render and after each state change, never locally filters/sorts/pages
/// the supplied page, and <see cref="DataTableQuery"/> translates the request into an
/// EF-friendly query.
/// </summary>
public class DataTableLoadDataTests : BunitContext
{
    public DataTableLoadDataTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    private sealed record Person(string Id, string Name, string? City, int Age);

    private static readonly Person[] People =
    {
        new("1", "Alpha", "Berlin", 30),
        new("2", "Bravo", "Berlin", 25),
        new("3", "Charlie", "Austin", 40),
        new("4", "Delta", "Berlin", 35),
        new("5", "Echo", null, 28),
        new("6", "Foxtrot", "Austin", 22),
    };

    private static IReadOnlyList<DataTableColumn<Person>> CreateColumns() => new[]
    {
        new DataTableColumn<Person>
        {
            Id = "name",
            Header = "Name",
            Hideable = false,
            Cell = person => builder => builder.AddContent(0, person.Name),
            SortKey = person => person.Name,
            SearchText = person => person.Name,
            SortExpression = person => person.Name,
            SearchExpression = person => person.Name,
            FilterKind = DataTableColumnFilterKind.Text,
            FilterText = person => person.Name,
            FilterExpression = person => person.Name,
        },
        new DataTableColumn<Person>
        {
            Id = "city",
            Header = "City",
            Cell = person => builder => builder.AddContent(0, person.City ?? string.Empty),
            SortKey = person => person.City,
            SearchText = person => person.City,
            SortExpression = person => person.City,
            SearchExpression = person => person.City,
            FilterKind = DataTableColumnFilterKind.Faceted,
            FacetKey = person => person.City,
            FilterExpression = person => person.City,
            Facets = new[]
            {
                new DataTableFacetOption { Value = "Berlin", Label = "Berlin" },
                new DataTableFacetOption { Value = "Austin", Label = "Austin" },
            },
        },
        new DataTableColumn<Person>
        {
            Id = "age",
            Header = "Age",
            Cell = person => builder => builder.AddContent(0, person.Age),
            SortKey = person => person.Age,
            SortExpression = person => person.Age,
            SearchText = person => person.Age.ToString(),
        },
    };

    [Fact]
    public void LoadData_FiresOnceAfterTheFirstRenderWithTheFirstPage()
    {
        var calls = new List<DataTableLoadDataArgs>();

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.TotalCount, 6)
            .Add(table => table.LoadData, args => calls.Add(args)));

        var request = Assert.Single(calls);
        Assert.Equal(0, request.Skip);
        Assert.Equal(2, request.Top);
        Assert.Null(request.GlobalFilter);
        Assert.Equal(6, request.TotalCount);
        Assert.Empty(request.Sorts);
        Assert.Empty(request.Filters);
        Assert.Equal(2, cut.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Contains("Page 1 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
    }

    [Fact]
    public async Task LoadData_FiresOnSortWithTypedDescriptors()
    {
        var calls = new List<DataTableLoadDataArgs>();

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.TotalCount, 6)
            .Add(table => table.LoadData, args => calls.Add(args)));

        Assert.Single(calls);

        await DataTableTestHelpers.SortAscending(cut, "name");

        Assert.Equal(2, calls.Count);
        var ascending = Assert.Single(calls[^1].Sorts);
        Assert.Equal("name", ascending.ColumnId);
        Assert.Equal(DataTableSortDirection.Ascending, ascending.Direction);

        await DataTableTestHelpers.SortDescending(cut, "name");

        Assert.Equal(3, calls.Count);
        var descending = Assert.Single(calls[^1].Sorts);
        Assert.Equal(DataTableSortDirection.Descending, descending.Direction);

        // Server mode never reorders the supplied page locally.
        Assert.Equal("Alpha", cut.FindAll("tbody [data-slot='table-cell']")[0].TextContent.Trim());
    }

    [Fact]
    public void LoadData_FiresOnGlobalFilterAndResetsThePage()
    {
        var calls = new List<DataTableLoadDataArgs>();

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.TotalCount, 6)
            .Add(table => table.LoadData, args => calls.Add(args)));

        cut.Find("input[aria-label='Filter table']").Input("alp");

        Assert.Equal(2, calls.Count);
        Assert.Equal("alp", calls[^1].GlobalFilter);
        Assert.Equal(0, calls[^1].Skip);

        cut.Find("input[aria-label='Filter table']").Input(string.Empty);

        Assert.Equal(3, calls.Count);
        Assert.Null(calls[^1].GlobalFilter);
    }

    [Fact]
    public void LoadData_FiresOnTextColumnFilter()
    {
        var calls = new List<DataTableLoadDataArgs>();

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.TotalCount, 6)
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.LoadData, args => calls.Add(args)));

        cut.Find("input[aria-label='Filter Name']").Input("alp");

        Assert.Equal(2, calls.Count);
        var filter = Assert.Single(calls[^1].Filters);
        Assert.Equal("name", filter.ColumnId);
        Assert.Equal(new[] { "alp" }, filter.Values);
    }

    [Fact]
    public void LoadData_FiresOnFacetedColumnFilter()
    {
        var calls = new List<DataTableLoadDataArgs>();

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.TotalCount, 6)
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.LoadData, args => calls.Add(args)));

        cut.Find("[data-slot='popover-trigger']").Click();
        cut.Find("[data-facet-value='Berlin']").Click();

        Assert.Equal(2, calls.Count);
        var filter = Assert.Single(calls[^1].Filters);
        Assert.Equal("city", filter.ColumnId);
        Assert.Equal(new[] { "Berlin" }, filter.Values);
    }

    [Fact]
    public void LoadData_FiresOnPageChangeWithSkipAndTop()
    {
        var calls = new List<DataTableLoadDataArgs>();

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(5).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 5)
            .Add(table => table.TotalCount, 10)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.LoadData, args => calls.Add(args)));

        Assert.Single(calls);

        cut.Find("button[aria-label='Go to next page']").Click();

        Assert.Equal(2, calls.Count);
        Assert.Equal(5, calls[^1].Skip);
        Assert.Equal(5, calls[^1].Top);
        Assert.Contains("Page 2 of 2", cut.Find("[data-slot='data-table-pagination']").TextContent);
    }

    [Fact]
    public void LoadData_FiresOnPageSizeChange()
    {
        var calls = new List<DataTableLoadDataArgs>();

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(5).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 5)
            .Add(table => table.PageSizeOptions, new[] { 5, 10 })
            .Add(table => table.TotalCount, 20)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.LoadData, args => calls.Add(args)));

        cut.Find("select[data-slot='native-select']").Change("10");

        Assert.Equal(2, calls.Count);
        Assert.Equal(0, calls[^1].Skip);
        Assert.Equal(10, calls[^1].Top);
        Assert.Contains("Page 1 of 2", cut.Find("[data-slot='data-table-pagination']").TextContent);
    }

    [Fact]
    public void LoadData_DoesNotFireOnAnUnrelatedReRender()
    {
        var calls = new List<DataTableLoadDataArgs>();

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.TotalCount, 6)
            .Add(table => table.LoadData, args => calls.Add(args)));

        Assert.Single(calls);

        cut.Render(parameters => parameters
            .Add(table => table.Items, People.Take(2).ToArray()));

        Assert.Single(calls);
    }

    [Fact]
    public async Task LoadData_ArgsCarryTheCompleteTypedState()
    {
        var calls = new List<DataTableLoadDataArgs>();

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.TotalCount, 6)
            .Add(table => table.LoadData, args => calls.Add(args)));

        cut.Find("input[aria-label='Filter table']").Input("a");
        cut.Find("input[aria-label='Filter Name']").Input("al");
        await DataTableTestHelpers.SortAscending(cut, "name");

        var request = calls[^1];
        Assert.Equal("a", request.GlobalFilter);
        Assert.Equal("name", Assert.Single(request.Filters).ColumnId);
        Assert.Equal("name", Assert.Single(request.Sorts).ColumnId);
        Assert.Equal(0, request.Skip);
        Assert.Equal(2, request.Top);
    }

    [Fact]
    public void LoadData_TotalCountParameterControlsThePageCount()
    {
        var calls = new List<DataTableLoadDataArgs>();

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.TotalCount, 7)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.LoadData, args => calls.Add(args)));

        Assert.Equal(7, Assert.Single(calls).TotalCount);
        Assert.Contains("Page 1 of 4", cut.Find("[data-slot='data-table-pagination']").TextContent);
    }

    [Fact]
    public void LoadData_HandlerCanReportTotalCountOnTheArgs()
    {
        var calls = new List<DataTableLoadDataArgs>();
        int? reportedBeforeHandler = null;

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.LoadData, args =>
            {
                calls.Add(args);
                reportedBeforeHandler ??= args.TotalCount;
                args.TotalCount = 6;
            }));

        Assert.Null(reportedBeforeHandler);
        Assert.Single(calls);
        Assert.Contains("Page 1 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
    }

    [Fact]
    public async Task LoadData_RendersTheSuppliedPageWithoutLocalFilteringSortingOrPaging()
    {
        var page = new[] { People[2], People[0], People[1] };
        var calls = new List<DataTableLoadDataArgs>();

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, page)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.TotalCount, 3)
            .Add(table => table.LoadData, args => calls.Add(args)));

        cut.Find("input[aria-label='Filter table']").Input("zzz");
        await DataTableTestHelpers.SortAscending(cut, "age");

        var rows = cut.FindAll("tbody [data-slot='table-row']");
        Assert.Equal(3, rows.Count);
        Assert.Equal(
            new[] { "Charlie", "Alpha", "Bravo" },
            rows.Select(row => row.QuerySelectorAll("[data-slot='table-cell']")[0].TextContent.Trim()).ToArray());
        Assert.Equal("zzz", calls[^1].GlobalFilter);
        Assert.Equal("age", Assert.Single(calls[^1].Sorts).ColumnId);
    }

    [Fact]
    public void LoadData_AbsentKeepsLocalPaginationAndManualModesWorking()
    {
        var local = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.ShowToolbar, false));

        Assert.Equal(2, local.FindAll("tbody [data-slot='table-row']").Count);
        Assert.Contains("Page 1 of 3", local.Find("[data-slot='data-table-pagination']").TextContent);
        local.Find("button[aria-label='Go to next page']").Click();
        Assert.Contains("Page 2 of 3", local.Find("[data-slot='data-table-pagination']").TextContent);

        var pages = new List<DataTablePaginationState>();
        var manual = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.ManualPagination, true)
            .Add(table => table.PageCount, 3)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.PaginationChanged, state => pages.Add(state)));

        manual.Find("button[aria-label='Go to next page']").Click();
        Assert.Equal(1, Assert.Single(pages).PageIndex);
        Assert.Contains("Page 2 of 3", manual.Find("[data-slot='data-table-pagination']").TextContent);
    }

    [Fact]
    public void DataTableQuery_ApplyFiltersSortsSkipsAndTakes()
    {
        var request = new DataTableLoadDataArgs
        {
            Skip = 1,
            Top = 1,
            GlobalFilter = "berlin",
            Sorts = new[] { new DataTableSortDescriptor("name", DataTableSortDirection.Descending) },
        };

        var result = DataTableQuery.Apply(People.AsQueryable(), request, CreateColumns()).ToList();

        Assert.Equal("Bravo", Assert.Single(result).Name);
    }

    [Fact]
    public void DataTableQuery_GlobalFilterIsCaseInsensitiveAndNullSafe()
    {
        var request = new DataTableLoadDataArgs { GlobalFilter = "aLpHa" };

        var result = DataTableQuery.Filter(People.AsQueryable(), request, CreateColumns()).ToList();

        Assert.Equal("Alpha", Assert.Single(result).Name);

        var cityRequest = new DataTableLoadDataArgs { GlobalFilter = "berlin" };
        var berlin = DataTableQuery.Filter(People.AsQueryable(), cityRequest, CreateColumns()).ToList();
        Assert.Equal(3, berlin.Count);
    }

    [Fact]
    public void DataTableQuery_TextColumnFilterUsesCaseInsensitiveContains()
    {
        var request = new DataTableLoadDataArgs
        {
            Filters = new[]
            {
                new DataTableColumnFilter("name", new[] { "AL" }),
            },
        };

        var result = DataTableQuery.Filter(People.AsQueryable(), request, CreateColumns()).ToList();

        Assert.Equal("Alpha", Assert.Single(result).Name);
    }

    [Fact]
    public void DataTableQuery_FacetedFilterUsesAnInList()
    {
        var request = new DataTableLoadDataArgs
        {
            Filters = new[]
            {
                new DataTableColumnFilter("city", new[] { "Berlin", "Austin" }),
            },
        };

        var result = DataTableQuery.Filter(People.AsQueryable(), request, CreateColumns()).ToList();

        Assert.Equal(5, result.Count);
        Assert.DoesNotContain(result, person => person.Name == "Echo");
    }

    [Fact]
    public void DataTableQuery_UnknownIdsAndNullExpressionsAreIgnored()
    {
        var columns = CreateColumns().Append(new DataTableColumn<Person>
        {
            Id = "ghost",
            Header = "Ghost",
        }).ToArray();

        var request = new DataTableLoadDataArgs
        {
            Sorts = new[]
            {
                new DataTableSortDescriptor("missing", DataTableSortDirection.Descending),
                new DataTableSortDescriptor("ghost", DataTableSortDirection.Ascending),
            },
            Filters = new[]
            {
                new DataTableColumnFilter("missing", new[] { "x" }),
                new DataTableColumnFilter("ghost", new[] { "x" }),
            },
        };

        var result = DataTableQuery.Apply(People.AsQueryable(), request, columns).ToList();

        Assert.Equal(People.Length, result.Count);
    }

    [Fact]
    public void DataTableQuery_SortsBoxedAndMultipleExpressions()
    {
        var request = new DataTableLoadDataArgs
        {
            Sorts = new[]
            {
                new DataTableSortDescriptor("city", DataTableSortDirection.Ascending),
                new DataTableSortDescriptor("age", DataTableSortDirection.Descending),
            },
        };

        var result = DataTableQuery.Sort(People.AsQueryable(), request, CreateColumns()).ToList();

        Assert.Equal(
            new[] { "Echo", "Charlie", "Foxtrot", "Delta", "Alpha", "Bravo" },
            result.Select(person => person.Name).ToArray());
    }

    [Fact]
    public void DataTableQuery_NonPositiveTopMeansNoTakeAndNegativeSkipIsIgnored()
    {
        var all = DataTableQuery.Apply(
            People.AsQueryable(),
            new DataTableLoadDataArgs { Top = 0 },
            CreateColumns()).ToList();
        Assert.Equal(People.Length, all.Count);

        var firstTwo = DataTableQuery.Apply(
            People.AsQueryable(),
            new DataTableLoadDataArgs { Skip = -5, Top = 2 },
            CreateColumns()).ToList();
        Assert.Equal(new[] { "Alpha", "Bravo" }, firstTwo.Select(person => person.Name).ToArray());
    }

    [Fact]
    public void DataTableQuery_BuildsATranslatableExpressionWithoutCompile()
    {
        var request = new DataTableLoadDataArgs
        {
            GlobalFilter = "berlin",
            Top = 2,
            Sorts = new[] { new DataTableSortDescriptor("name", DataTableSortDirection.Ascending) },
            Filters = new[] { new DataTableColumnFilter("city", new[] { "Berlin" }) },
        };

        var query = DataTableQuery.Apply(People.AsQueryable(), request, CreateColumns());

        Assert.DoesNotContain("Compile", query.Expression.ToString(), StringComparison.Ordinal);
        var visitor = new InvokeVisitor();
        visitor.Visit(query.Expression);
        Assert.False(visitor.FoundInvoke);
    }

    private sealed class InvokeVisitor : ExpressionVisitor
    {
        public bool FoundInvoke { get; private set; }

        protected override Expression VisitInvocation(InvocationExpression node)
        {
            FoundInvoke = true;
            return base.VisitInvocation(node);
        }
    }
}
