using System.Globalization;
using AngleSharp.Dom;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using DB.Blazor.ShadcnUI.Demo.Client.Docs;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins F6 (filter operators, advanced AND/OR conditions, lookup filters) and F7 (the single
/// <see cref="DataTableState"/> object). The operator cases run twice: through the in-memory table
/// and through <see cref="DataTableQuery"/>, so the two paths cannot drift.
/// </summary>
public class DataTableFilterStateTests : BunitContext
{
    public DataTableFilterStateTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    private sealed record Person(string Id, string Name, string? City, int Age, string Status);

    private static readonly Person[] People =
    {
        new("1", "Alpha", "Berlin", 30, "success"),
        new("2", "Bravo", "Berlin", 25, "success"),
        new("3", "Charlie", "Austin", 40, "processing"),
        new("4", "Delta", "Berlin", 35, "success"),
        new("5", "Echo", null, 28, "failed"),
        new("6", "Foxtrot", "Austin", 22, "failed"),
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
            SortExpression = person => person.Name,
            SearchText = person => person.Name,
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
            SortExpression = person => person.City,
            SearchText = person => person.City,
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
            SearchText = person => person.Age.ToString(CultureInfo.InvariantCulture),
            SearchExpression = person => person.Age.ToString(CultureInfo.InvariantCulture),
            FilterKind = DataTableColumnFilterKind.Text,
            FilterText = person => person.Age.ToString(CultureInfo.InvariantCulture),
            FilterExpression = person => person.Age.ToString(CultureInfo.InvariantCulture),
        },
        new DataTableColumn<Person>
        {
            Id = "status",
            Header = "Status",
            Cell = person => builder => builder.AddContent(0, person.Status),
            SearchText = person => person.Status,
            FilterKind = DataTableColumnFilterKind.Text,
            FilterText = person => person.Status,
            FilterExpression = person => person.Status,
            FilterLookup = new[]
            {
                new DataTableFilterLookupData { Value = "success", Label = "Success" },
                new DataTableFilterLookupData { Value = "processing", Label = "Processing" },
                new DataTableFilterLookupData { Value = "failed", Label = "Failed" },
            },
        },
    };

    private static DataTableColumnFilter Filter(
        string columnId,
        DataTableFilterOperator op,
        string? value = null,
        string? values = null)
    {
        IReadOnlyList<string> list = values is not null
            ? values.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : value is null ? Array.Empty<string>() : new[] { value };
        return new DataTableColumnFilter(columnId, list) { Operator = op };
    }

    private static DataTableColumnFilter Group(
        string columnId,
        DataTableFilterLogicalOperator logical,
        params DataTableFilterCondition[] conditions) =>
        new(columnId, conditions.Where(condition => condition.Value is not null).Select(condition => condition.Value!).ToList())
        {
            Operator = conditions[0].Operator,
            Conditions = conditions,
            LogicalOperator = logical,
        };

    private IRenderedComponent<DataTable<Person>> RenderTable(DataTableState? state) =>
        Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.State, state)
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

    private static string[] Column(IRenderedComponent<DataTable<Person>> cut, string columnId)
    {
        var headers = cut.FindAll("th[data-column-id]")
            .Select(head => head.GetAttribute("data-column-id"))
            .ToList();
        var index = headers.IndexOf(columnId);
        if (index < 0)
        {
            return Array.Empty<string>();
        }

        return cut.FindAll("tbody [data-slot='table-row']")
            .Select(row => row.QuerySelectorAll("[data-slot='table-cell']")[index].TextContent.Trim())
            .ToArray();
    }

    private static string[] Split(string expected) =>
        expected.Length == 0 ? Array.Empty<string>() : expected.Split(',');

    private static DataTableLoadDataArgs Request(DataTableColumnFilter filter) => new()
    {
        Filters = new[] { filter },
    };

    [Theory]
    [InlineData("name", DataTableFilterOperator.Equals, "Alpha", null, "Alpha")]
    [InlineData("name", DataTableFilterOperator.NotEquals, "Alpha", null, "Bravo,Charlie,Delta,Echo,Foxtrot")]
    [InlineData("name", DataTableFilterOperator.Contains, "lph", null, "Alpha")]
    [InlineData("name", DataTableFilterOperator.NotContains, "a", null, "Echo,Foxtrot")]
    [InlineData("name", DataTableFilterOperator.StartsWith, "Al", null, "Alpha")]
    [InlineData("name", DataTableFilterOperator.EndsWith, "ta", null, "Delta")]
    [InlineData("city", DataTableFilterOperator.In, null, "Berlin,Austin", "Alpha,Bravo,Charlie,Delta,Foxtrot")]
    [InlineData("city", DataTableFilterOperator.NotIn, null, "Berlin", "Charlie,Echo,Foxtrot")]
    [InlineData("city", DataTableFilterOperator.IsNull, null, null, "Echo")]
    [InlineData("city", DataTableFilterOperator.IsNotNull, null, null, "Alpha,Bravo,Charlie,Delta,Foxtrot")]
    [InlineData("age", DataTableFilterOperator.GreaterThan, "30", null, "Charlie,Delta")]
    [InlineData("age", DataTableFilterOperator.GreaterThanOrEquals, "30", null, "Alpha,Charlie,Delta")]
    [InlineData("age", DataTableFilterOperator.LessThan, "25", null, "Foxtrot")]
    [InlineData("age", DataTableFilterOperator.LessThanOrEquals, "25", null, "Bravo,Foxtrot")]
    public void InMemoryOperators_FilterTheRows(
        string columnId,
        DataTableFilterOperator op,
        string? value,
        string? values,
        string expected)
    {
        var state = new DataTableState
        {
            PageSize = 50,
            ColumnFilters = new[] { Filter(columnId, op, value, values) },
        };

        var cut = RenderTable(state);

        Assert.Equal(Split(expected), Column(cut, "name"));
    }

    [Theory]
    [InlineData("name", DataTableFilterOperator.Equals, "Alpha", null, "Alpha")]
    [InlineData("name", DataTableFilterOperator.NotEquals, "Alpha", null, "Bravo,Charlie,Delta,Echo,Foxtrot")]
    [InlineData("name", DataTableFilterOperator.Contains, "lph", null, "Alpha")]
    [InlineData("name", DataTableFilterOperator.NotContains, "a", null, "Echo,Foxtrot")]
    [InlineData("name", DataTableFilterOperator.StartsWith, "Al", null, "Alpha")]
    [InlineData("name", DataTableFilterOperator.EndsWith, "ta", null, "Delta")]
    [InlineData("city", DataTableFilterOperator.In, null, "Berlin,Austin", "Alpha,Bravo,Charlie,Delta,Foxtrot")]
    [InlineData("city", DataTableFilterOperator.NotIn, null, "Berlin", "Charlie,Echo,Foxtrot")]
    [InlineData("city", DataTableFilterOperator.IsNull, null, null, "Echo")]
    [InlineData("city", DataTableFilterOperator.IsNotNull, null, null, "Alpha,Bravo,Charlie,Delta,Foxtrot")]
    [InlineData("age", DataTableFilterOperator.GreaterThan, "30", null, "Charlie,Delta")]
    [InlineData("age", DataTableFilterOperator.GreaterThanOrEquals, "30", null, "Alpha,Charlie,Delta")]
    [InlineData("age", DataTableFilterOperator.LessThan, "25", null, "Foxtrot")]
    [InlineData("age", DataTableFilterOperator.LessThanOrEquals, "25", null, "Bravo,Foxtrot")]
    public void QueryOperators_ProduceTheSameRows(
        string columnId,
        DataTableFilterOperator op,
        string? value,
        string? values,
        string expected)
    {
        var result = DataTableQuery
            .Filter(People.AsQueryable(), Request(Filter(columnId, op, value, values)), CreateColumns())
            .Select(person => person.Name)
            .ToArray();

        Assert.Equal(Split(expected), result);
    }

    [Fact]
    public void InMemoryAdvancedGroup_AndConditionsCombine()
    {
        var state = new DataTableState
        {
            PageSize = 50,
            ColumnFilters = new[]
            {
                Group(
                    "name",
                    DataTableFilterLogicalOperator.And,
                    new DataTableFilterCondition { ColumnId = "name", Operator = DataTableFilterOperator.Contains, Value = "a" },
                    new DataTableFilterCondition { ColumnId = "age", Operator = DataTableFilterOperator.GreaterThan, Value = "30" }),
            },
        };

        var cut = RenderTable(state);

        Assert.Equal(new[] { "Charlie", "Delta" }, Column(cut, "name"));
    }

    [Fact]
    public void InMemoryAdvancedGroup_OrConditionsCombine()
    {
        var state = new DataTableState
        {
            PageSize = 50,
            ColumnFilters = new[]
            {
                Group(
                    "name",
                    DataTableFilterLogicalOperator.Or,
                    new DataTableFilterCondition { ColumnId = "name", Operator = DataTableFilterOperator.Contains, Value = "lph" },
                    new DataTableFilterCondition { ColumnId = "age", Operator = DataTableFilterOperator.GreaterThan, Value = "35" }),
            },
        };

        var cut = RenderTable(state);

        Assert.Equal(new[] { "Alpha", "Charlie" }, Column(cut, "name"));
    }

    [Fact]
    public void QueryAdvancedGroup_AndConditionsCombine()
    {
        var filter = Group(
            "name",
            DataTableFilterLogicalOperator.And,
            new DataTableFilterCondition { ColumnId = "name", Operator = DataTableFilterOperator.Contains, Value = "a" },
            new DataTableFilterCondition { ColumnId = "age", Operator = DataTableFilterOperator.GreaterThan, Value = "30" });

        var result = DataTableQuery
            .Filter(People.AsQueryable(), Request(filter), CreateColumns())
            .Select(person => person.Name)
            .ToArray();

        Assert.Equal(new[] { "Charlie", "Delta" }, result);
    }

    [Fact]
    public void QueryAdvancedGroup_OrConditionsCombine()
    {
        var filter = Group(
            "name",
            DataTableFilterLogicalOperator.Or,
            new DataTableFilterCondition { ColumnId = "name", Operator = DataTableFilterOperator.Contains, Value = "lph" },
            new DataTableFilterCondition { ColumnId = "age", Operator = DataTableFilterOperator.GreaterThan, Value = "35" });

        var result = DataTableQuery
            .Filter(People.AsQueryable(), Request(filter), CreateColumns())
            .Select(person => person.Name)
            .ToArray();

        Assert.Equal(new[] { "Alpha", "Charlie" }, result);
    }

    [Fact]
    public void DocsPage_RendersTheOperatorAndStateExamples()
    {
        var cut = Render<DataTableDocs>(parameters => parameters.Add(docs => docs.Slug, "data-table"));

        Assert.Equal("Data Table", cut.Find("h1").TextContent.Trim());
        Assert.NotNull(cut.Find("button[data-advanced-filter='email']"));
        Assert.NotNull(cut.Find("[data-testid='state-save']"));
        Assert.NotNull(cut.Find("[data-testid='state-restore']"));
    }

    [Fact]
    public void DocsPage_StateExampleSavesAndRestoresThePage()
    {
        var cut = Render<DataTableDocs>(parameters => parameters.Add(docs => docs.Slug, "data-table"));

        IElement Section() => cut.FindAll("h3.docs-example-title")
            .First(title => title.TextContent.Trim() == "State Persistence")
            .NextElementSibling!;

        Assert.Contains("Page 1 of 4", Section().TextContent);

        Section().QuerySelector("button[aria-label='Go to next page']")!.Click();
        Assert.Contains("Page 2 of 4", Section().TextContent);
        cut.WaitForAssertion(() => Assert.Contains("Page 2, 3 rows per page.", Section().TextContent));

        cut.Find("[data-testid='state-save']").Click();
        cut.WaitForAssertion(() => Assert.Contains("Saved page 2", Section().TextContent));

        Section().QuerySelector("button[aria-label='Go to next page']")!.Click();
        Assert.Contains("Page 3 of 4", Section().TextContent);

        Section().QuerySelector("[data-testid='state-restore']")!.Click();
        Assert.Contains("Page 2 of 4", Section().TextContent);
        Assert.Contains("Restored page 2", Section().TextContent);
    }

    [Fact]
    public void AdvancedMode_RendersOperatorPopoverAndFilters()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var states = new List<DataTableState>();
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.FilterMode, DataTableFilterMode.Advanced)
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value))
            .Add(table => table.StateChanged, state => states.Add(state)));

        Assert.NotNull(cut.Find("button[data-advanced-filter='name']"));
        Assert.Empty(cut.FindAll("input[aria-label='Filter Name']"));

        cut.Find("button[data-advanced-filter='name']").Click();
        var op = cut.Find("select[data-filter-operator='name'][data-filter-condition='0']");
        op.Change(nameof(DataTableFilterOperator.StartsWith));

        cut.Find("input[data-filter-value='name'][data-filter-condition='0']").Input("Al");

        Assert.Equal(new[] { "Alpha" }, Column(cut, "name"));
        var filter = Assert.Single(filters[^1]);
        Assert.Equal("name", filter.ColumnId);
        Assert.Equal(DataTableFilterOperator.StartsWith, filter.Conditions[0].Operator);
        Assert.Equal(DataTableFilterOperator.StartsWith, Assert.Single(states[^1].ColumnFilters).Conditions[0].Operator);
    }

    [Fact]
    public void AdvancedMode_CombinesTwoConditionsWithAnd()
    {
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.FilterMode, DataTableFilterMode.Advanced)
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false));

        cut.Find("button[data-advanced-filter='name']").Click();
        cut.Find("select[data-filter-operator='name'][data-filter-condition='0']")
            .Change(nameof(DataTableFilterOperator.Contains));
        cut.Find("input[data-filter-value='name'][data-filter-condition='0']").Input("a");

        cut.Find("button[data-advanced-filter='age']").Click();
        cut.Find("select[data-filter-operator='age'][data-filter-condition='0']")
            .Change(nameof(DataTableFilterOperator.GreaterThan));
        cut.Find("input[data-filter-value='age'][data-filter-condition='0']").Input("30");

        Assert.Equal(new[] { "Charlie", "Delta" }, Column(cut, "name"));
    }

    [Fact]
    public void AdvancedMode_CombinesTwoConditionsWithOr()
    {
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.FilterMode, DataTableFilterMode.Advanced)
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false));

        cut.Find("button[data-advanced-filter='name']").Click();
        cut.Find("select[data-filter-operator='name'][data-filter-condition='0']")
            .Change(nameof(DataTableFilterOperator.EndsWith));
        cut.Find("input[data-filter-value='name'][data-filter-condition='0']").Input("ta");
        cut.Find("select[data-filter-logical='name']").Change("Or");
        cut.Find("select[data-filter-operator='name'][data-filter-condition='1']")
            .Change(nameof(DataTableFilterOperator.StartsWith));
        cut.Find("input[data-filter-value='name'][data-filter-condition='1']").Input("Fo");

        Assert.Equal(new[] { "Delta", "Foxtrot" }, Column(cut, "name"));
    }

    [Fact]
    public void AdvancedMode_HonoursFilterOperatorsAndLookup()
    {
        var columns = CreateColumns().Select(column => column.Id == "status"
            ? new DataTableColumn<Person>
            {
                Id = column.Id,
                Header = column.Header,
                Cell = column.Cell,
                SearchText = column.SearchText,
                FilterKind = column.FilterKind,
                FilterText = column.FilterText,
                FilterExpression = column.FilterExpression,
                FilterOperators = new[] { DataTableFilterOperator.Equals, DataTableFilterOperator.NotEquals },
                FilterLookup = column.FilterLookup,
            }
            : column).ToArray();

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, columns)
            .Add(table => table.FilterMode, DataTableFilterMode.Advanced)
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false));

        cut.Find("button[data-advanced-filter='status']").Click();

        var operators = cut.FindAll("select[data-filter-operator='status'][data-filter-condition='0'] option");
        Assert.Equal(
            new[] { nameof(DataTableFilterOperator.Equals), nameof(DataTableFilterOperator.NotEquals) },
            operators.Select(option => option.GetAttribute("value")).ToArray());

        var value = cut.Find("select[data-filter-value='status'][data-filter-condition='0']");
        Assert.Contains("Success", value.TextContent);
        value.Change("failed");

        Assert.Equal(new[] { "Echo", "Foxtrot" }, Column(cut, "name"));
    }

    [Fact]
    public void AdvancedMode_DefaultsFacetedColumnsToIn()
    {
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.FilterMode, DataTableFilterMode.Advanced)
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowGlobalFilter, false));

        cut.Find("button[data-advanced-filter='city']").Click();

        var op = cut.Find("select[data-filter-operator='city'][data-filter-condition='0']");
        var selected = op.QuerySelector("option[selected]");
        Assert.NotNull(selected);
        Assert.Equal(nameof(DataTableFilterOperator.In), selected!.GetAttribute("value"));
    }

    [Fact]
    public void State_RestoresSortingPageVisibilityOrderAndWidths()
    {
        var state = new DataTableState
        {
            Sorting = new[] { new DataTableSortDescriptor("name", DataTableSortDirection.Ascending) },
            PageIndex = 1,
            PageSize = 2,
            HiddenColumns = new[] { "city" },
            ColumnOrder = new[] { "age", "name", "city", "status" },
            ColumnWidths = new Dictionary<string, double>(StringComparer.Ordinal) { ["name"] = 180 },
        };

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.State, state)
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false));

        Assert.Contains("Page 2 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.Equal(new[] { "Charlie", "Delta" }, Column(cut, "name"));
        Assert.Empty(cut.FindAll("th[data-column-id='city']"));
        Assert.Equal(
            new[] { "age", "name", "status" },
            cut.FindAll("th[data-column-id]").Select(head => head.GetAttribute("data-column-id")).ToArray());
        Assert.Contains("width: 180px", cut.Find("th[data-column-id='name']").GetAttribute("style"));
        Assert.Equal("ascending", cut.Find("th[data-column-id='name']").GetAttribute("aria-sort"));
    }

    [Fact]
    public void State_ExplicitStateWinsOverIndividualParameters()
    {
        var state = new DataTableState
        {
            PageIndex = 1,
            PageSize = 2,
        };

        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.State, state)
            .Add(table => table.PageSize, 5)
            .Add(table => table.GlobalFilter, "zzz")
            .Add(table => table.ColumnOrder, new[] { "age", "name", "city", "status" })
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false));

        Assert.Contains("Page 2 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.Equal(new[] { "Charlie", "Delta" }, Column(cut, "name"));
        Assert.Equal(
            new[] { "name", "city", "age", "status" },
            cut.FindAll("th[data-column-id]").Select(head => head.GetAttribute("data-column-id")).ToArray());
    }

    [Fact]
    public async Task StateChanged_RaisesOnSort()
    {
        var states = new List<DataTableState>();
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.StateChanged, state => states.Add(state)));

        await DataTableTestHelpers.SortAscending(cut, "name");

        var descriptor = Assert.Single(states[^1].Sorting);
        Assert.Equal("name", descriptor.ColumnId);
        Assert.Equal(DataTableSortDirection.Ascending, descriptor.Direction);
    }

    [Fact]
    public void StateChanged_RaisesOnFilterPageAndPageSize()
    {
        var states = new List<DataTableState>();
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.PageSize, 2)
            .Add(table => table.PageSizeOptions, new[] { 2, 5 })
            .Add(table => table.Selectable, false)
            .Add(table => table.StateChanged, state => states.Add(state)));

        cut.Find("input[aria-label='Filter table']").Input("alp");
        Assert.Equal("alp", states[^1].GlobalFilter);
        Assert.Equal(0, states[^1].PageIndex);

        cut.Find("input[aria-label='Filter table']").Input(string.Empty);
        cut.Find("button[aria-label='Go to next page']").Click();
        Assert.Equal(1, states[^1].PageIndex);

        cut.Find("select[data-slot='native-select']").Change("5");
        Assert.Equal(5, states[^1].PageSize);
        Assert.Equal(0, states[^1].PageIndex);
    }

    [Fact]
    public void StateChanged_RaisesOnVisibilityAndOrder()
    {
        var states = new List<DataTableState>();
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.EnableColumnReorder, true)
            .Add(table => table.StateChanged, state => states.Add(state)));

        cut.Find("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").Click();
        cut.Find("[data-column-picker-item='city']").Click();

        Assert.Contains("city", states[^1].HiddenColumns);

        cut.Find("[data-drag-column='age']").TriggerEvent("ondragstart", new Microsoft.AspNetCore.Components.Web.DragEventArgs());
        cut.Find("[data-drag-column='name']").TriggerEvent("ondrop", new Microsoft.AspNetCore.Components.Web.DragEventArgs());

        Assert.Equal(new[] { "age", "name", "city", "status" }, states[^1].ColumnOrder);
    }

    [Fact]
    public async Task StateChanged_RaisesOnColumnWidth()
    {
        var states = new List<DataTableState>();
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.StateChanged, state => states.Add(state)));

        await cut.InvokeAsync(() => cut.Instance.SetColumnWidthAsync("name", 210));

        Assert.Equal(210, states[^1].ColumnWidths["name"]);
        Assert.Contains("width: 210px", cut.Find("th[data-column-id='name']").GetAttribute("style"));
    }

    [Fact]
    public async Task LoadState_AppliesAStateProgrammatically()
    {
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false));

        await cut.InvokeAsync(() => cut.Instance.LoadState(new DataTableState
        {
            Sorting = new[] { new DataTableSortDescriptor("age", DataTableSortDirection.Descending) },
            PageIndex = 1,
            PageSize = 2,
            HiddenColumns = new[] { "city" },
        }));

        Assert.Contains("Page 2 of 3", cut.Find("[data-slot='data-table-pagination']").TextContent);
        Assert.Equal(new[] { "Alpha", "Echo" }, Column(cut, "name"));
        Assert.Empty(cut.FindAll("th[data-column-id='city']"));
        Assert.Equal("descending", cut.Find("th[data-column-id='age']").GetAttribute("aria-sort"));
    }

    [Fact]
    public async Task State_RoundTripsThroughGetState()
    {
        var cut = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false));

        await DataTableTestHelpers.SortAscending(cut, "name");

        var state = cut.Instance.GetState();

        Assert.Equal("name", Assert.Single(state.Sorting).ColumnId);
        Assert.Equal(25, state.PageSize);
        Assert.Equal(0, state.PageIndex);

        var restored = Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.State, state)
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        Assert.Equal("ascending", restored.Find("th[data-column-id='name']").GetAttribute("aria-sort"));
        Assert.Equal(new[] { "Alpha", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot" }, Column(restored, "name"));
    }

    [Fact]
    public void State_RoundTripsAnAdvancedFilter()
    {
        var filter = Group(
            "name",
            DataTableFilterLogicalOperator.Or,
            new DataTableFilterCondition { ColumnId = "name", Operator = DataTableFilterOperator.Contains, Value = "lph" },
            new DataTableFilterCondition { ColumnId = "age", Operator = DataTableFilterOperator.GreaterThan, Value = "35" });

        var cut = RenderTable(new DataTableState
        {
            PageSize = 50,
            ColumnFilters = new[] { filter },
        });

        var state = cut.Instance.GetState();
        var restored = Assert.Single(state.ColumnFilters);

        Assert.Equal(DataTableFilterLogicalOperator.Or, restored.LogicalOperator);
        Assert.Equal(2, restored.Conditions.Count);
        Assert.Equal(DataTableFilterOperator.GreaterThan, restored.Conditions[1].Operator);
        Assert.Equal(new[] { "Alpha", "Charlie" }, Column(cut, "name"));
    }

    [Fact]
    public void LoadData_ReceivesTheStateAsATypedRequest()
    {
        var calls = new List<DataTableLoadDataArgs>();
        var state = new DataTableState
        {
            Sorting = new[] { new DataTableSortDescriptor("name", DataTableSortDirection.Descending) },
            PageIndex = 1,
            PageSize = 2,
            GlobalFilter = "a",
            ColumnFilters = new[] { Filter("age", DataTableFilterOperator.GreaterThan, "20") },
        };

        Render<DataTable<Person>>(parameters => parameters
            .Add(table => table.Items, People.Take(2).ToArray())
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.State, state)
            .Add(table => table.TotalCount, 6)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.LoadData, args => calls.Add(args)));

        var request = Assert.Single(calls);
        Assert.Equal(2, request.Skip);
        Assert.Equal(2, request.Top);
        Assert.Equal("a", request.GlobalFilter);
        Assert.Equal("name", Assert.Single(request.Sorts).ColumnId);

        var filter = Assert.Single(request.Filters);
        Assert.Equal("age", filter.ColumnId);
        Assert.Equal(DataTableFilterOperator.GreaterThan, filter.Operator);
        Assert.Equal("20", Assert.Single(filter.Conditions).Value);
    }
}
