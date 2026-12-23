using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Covers the P0/P1 DataTable improvements: stateful pinning, sticky header/scroll, URL state,
/// sort defaults/menu/tie-breaker/comparer, command filter, announcements/templates, row/bulk/filter
/// actions, range filters, infinite scroll, detail sheet, cell renderers, rich View/density and the
/// shared schema metadata.
/// </summary>
public class DataTableP0P1Tests : BunitContext
{
    public DataTableP0P1Tests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    private sealed record Payment(string Id, string Status, string Email, int Amount, DateTime Created);

    private sealed record Metric(string Id, string Name, double Score, DateTime When);

    private static readonly Payment[] Payments =
    {
        new("1", "success", "ken99@example.com", 316, new DateTime(2024, 1, 1)),
        new("2", "success", "Abe45@example.com", 242, new DateTime(2024, 2, 10)),
        new("3", "processing", "Monserrat44@example.com", 837, new DateTime(2024, 3, 5)),
        new("4", "success", "Silas22@example.com", 874, new DateTime(2024, 4, 20)),
        new("5", "failed", "carmella@example.com", 721, new DateTime(2024, 5, 15)),
    };

    private static IReadOnlyList<DataTableColumn<Payment>> Columns(bool includeStatus = true)
    {
        var columns = new List<DataTableColumn<Payment>>
        {
            new()
            {
                Id = "email",
                Header = "Email",
                Cell = payment => builder => builder.AddContent(0, payment.Email),
                SortKey = payment => payment.Email,
                SortExpression = payment => payment.Email,
                SearchText = payment => payment.Email,
                SearchExpression = payment => payment.Email,
                FilterKind = DataTableColumnFilterKind.Text,
                FilterText = payment => payment.Email,
                FilterExpression = payment => payment.Email,
            },
            new()
            {
                Id = "amount",
                Header = "Amount",
                Cell = payment => builder => builder.AddContent(0, payment.Amount.ToString()),
                SortKey = payment => payment.Amount,
                SortExpression = payment => payment.Amount,
                SearchText = payment => payment.Amount.ToString(),
                FilterKind = DataTableColumnFilterKind.NumberRange,
                FilterText = payment => payment.Amount.ToString(),
                FilterExpression = payment => payment.Amount.ToString(),
                Min = 0,
                Max = 1000,
                Unit = "$",
            },
            new()
            {
                Id = "created",
                Header = "Created",
                Cell = payment => builder => builder.AddContent(0, payment.Created.ToString("yyyy-MM-dd")),
                SortKey = payment => payment.Created,
                SortExpression = payment => payment.Created,
                FilterText = payment => payment.Created.ToString("yyyy-MM-dd"),
                FilterExpression = payment => payment.Created.ToString("yyyy-MM-dd"),
                FilterKind = DataTableColumnFilterKind.DateRange,
                MinDate = new DateTime(2024, 1, 1),
                MaxDate = new DateTime(2024, 12, 31),
            },
        };
        if (includeStatus)
        {
            columns.Add(new DataTableColumn<Payment>
            {
                Id = "status",
                Header = "Status",
                Hideable = false,
                Cell = payment => builder => builder.AddContent(0, payment.Status),
                SortKey = payment => payment.Status,
                SortExpression = payment => payment.Status,
                SearchText = payment => payment.Status,
                FilterKind = DataTableColumnFilterKind.Faceted,
                FacetKey = payment => payment.Status,
                FilterExpression = payment => payment.Status,
                FilterText = payment => payment.Status,
                Facets = new[]
                {
                    new DataTableFacetOption { Value = "success", Label = "Success" },
                    new DataTableFacetOption { Value = "failed", Label = "Failed" },
                },
            });
        }

        return columns;
    }

    private IRenderedComponent<DataTable<TItem>> RenderTable<TItem>(
        IReadOnlyList<TItem> items,
        IReadOnlyList<DataTableColumn<TItem>> columns,
        Action<ComponentParameterCollectionBuilder<DataTable<TItem>>>? configure = null)
    {
        return Render<DataTable<TItem>>(parameters =>
        {
            parameters
                .Add(table => table.Items, items)
                .Add(table => table.Columns, columns);
            configure?.Invoke(parameters);
        });
    }

    // ---------------------------------------------------------------- Pinning

    [Fact]
    public async Task Pinning_StateAndHeaderMenuMoveColumns()
    {
        var changed = new List<DataTableColumnPinningState>();
        var cut = RenderTable(Payments, Columns(), parameters => parameters
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ColumnPinningChanged, value => changed.Add(value)));

        Assert.Equal(new[] { "email", "amount", "created", "status" },
            cut.FindAll("th[data-column-id]").Select(head => head.GetAttribute("data-column-id")).ToArray());

        cut.Find("th[data-column-id='amount'] [data-slot='dropdown-menu-trigger']").Click();
        cut.FindAll("[data-slot='dropdown-menu-content'] [data-slot='dropdown-menu-item']")
            .First(item => item.TextContent.Trim() == "Pin to start")
            .Click();

        cut.WaitForAssertion(() =>
            Assert.Equal("amount", cut.FindAll("th[data-column-id]")[0].GetAttribute("data-column-id")));
        Assert.Equal("start", cut.FindAll("th[data-column-id]")[0].GetAttribute("data-pinned"));
        Assert.Contains("sticky", cut.FindAll("th[data-column-id]")[0].ClassName);
        Assert.Equal(new[] { "amount" }, Assert.Single(changed).Start);
        Assert.Equal(new[] { "amount" }, cut.Instance.GetState().ColumnPinning!.Start);

        await cut.InvokeAsync(() => cut.Instance.SetColumnPinningAsync("amount", DataTableColumnPinning.None));
        Assert.Equal(new[] { "email", "amount", "created", "status" },
            cut.FindAll("th[data-column-id]").Select(head => head.GetAttribute("data-column-id")).ToArray());
        Assert.Empty(cut.Instance.GetState().ColumnPinning!.Start);
    }

    [Fact]
    public async Task Pinning_ViewMenuSubmenuStaysOpenAndPinsColumns()
    {
        var cut = RenderTable(Payments, Columns(), parameters => parameters
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ShowColumnPicker, true));

        cut.Find("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").Click();
        var pinStart = cut.FindAll("[data-slot='dropdown-menu-sub-trigger']")
            .First(trigger => trigger.TextContent.Contains("Pin to start", StringComparison.Ordinal));
        await pinStart.TriggerEventAsync("onpointerenter", new PointerEventArgs());
        await pinStart.ClickAsync();

        var content = cut.Find("[data-slot='dropdown-menu-sub-content'][data-state='open']");
        Assert.Equal("open", content.GetAttribute("data-state"));
        content.QuerySelectorAll("[data-slot='dropdown-menu-item']")
            .First(item => item.TextContent.Trim() == "Email")
            .Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("email", cut.FindAll("th[data-column-id]")[0].GetAttribute("data-column-id"));
            Assert.Equal("start", cut.FindAll("th[data-column-id]")[0].GetAttribute("data-pinned"));
            Assert.Contains("z-30", cut.FindAll("th[data-column-id]")[0].ClassName);
        });

        var endCut = RenderTable(Payments, Columns(), parameters => parameters
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ShowColumnPicker, true));
        endCut.Find("[data-slot='data-table-toolbar'] [data-slot='dropdown-menu-trigger']").Click();
        var pinEnd = endCut.FindAll("[data-slot='dropdown-menu-sub-trigger']")
            .First(trigger => trigger.TextContent.Contains("Pin to end", StringComparison.Ordinal));
        await pinEnd.TriggerEventAsync("onpointerenter", new PointerEventArgs());
        await pinEnd.ClickAsync();
        endCut.FindAll("[data-slot='dropdown-menu-sub-content'][data-state='open'] [data-slot='dropdown-menu-item']")
            .First(item => item.TextContent.Trim() == "Amount")
            .Click();

        endCut.WaitForAssertion(() =>
        {
            var heads = endCut.FindAll("th[data-column-id]");
            Assert.Equal("amount", heads[^1].GetAttribute("data-column-id"));
            Assert.Equal("end", heads[^1].GetAttribute("data-pinned"));
            Assert.Equal(new[] { "amount" }, endCut.Instance.GetState().ColumnPinning!.End.ToArray());
            Assert.Empty(endCut.Instance.GetState().ColumnPinning!.Start);
        });
    }

    [Fact]
    public void Pinning_StateRestoresStartAndEnd()
    {
        var state = new DataTableState
        {
            ColumnPinning = new DataTableColumnPinningState
            {
                Start = new[] { "email" },
                End = new[] { "amount" },
            },
        };
        var cut = RenderTable(Payments, Columns(), parameters => parameters
            .Add(table => table.State, state)
            .Add(table => table.ShowToolbar, false));

        var heads = cut.FindAll("th[data-column-id]");
        Assert.Equal(new[] { "email", "created", "status", "amount" },
            heads.Select(head => head.GetAttribute("data-column-id")).ToArray());
        Assert.Equal("start", heads[0].GetAttribute("data-pinned"));
        Assert.Equal("end", heads[^1].GetAttribute("data-pinned"));
    }

    // ---------------------------------------------------------------- Sticky header

    [Fact]
    public void StickyHeader_UsesScrollContainerAndStickyHeadClasses()
    {
        var cut = RenderTable(Payments, Columns(), parameters => parameters
            .Add(table => table.StickyHeader, true)
            .Add(table => table.MaxHeight, 320d)
            .Add(table => table.ShowToolbar, false));

        Assert.Equal("true", cut.Find("[data-slot='data-table']").GetAttribute("data-sticky-header"));
        var wrapper = cut.Find("[data-table-scroll='true']");
        Assert.Contains("overflow-auto", wrapper.ClassName);
        Assert.Contains("max-height: 320px", wrapper.GetAttribute("style"));
        Assert.Contains("overflow-visible", cut.Find("[data-slot='table-container']").ClassName);
        Assert.All(cut.FindAll("th[data-column-id]"), head =>
        {
            Assert.Contains("sticky", head.ClassName);
            Assert.Contains("top-0", head.ClassName);
        });

        var plain = RenderTable(Payments, Columns(), parameters => parameters
            .Add(table => table.ShowToolbar, false));
        Assert.Empty(plain.FindAll("[data-table-scroll]"));
        Assert.DoesNotContain("top-0", plain.FindAll("th[data-column-id]")[0].ClassName);
    }

    // ---------------------------------------------------------------- URL state

    private static IReadOnlyList<DataTableColumn<Payment>> UrlColumns() => Columns();

    [Fact]
    public void UrlState_RoundTripsSortingFiltersPagingLayoutAndPinning()
    {
        var options = DataTableUrlOptions.FromColumns(UrlColumns(), "tasks");
        var state = new DataTableState
        {
            Sorting = new[]
            {
                new DataTableSortDescriptor("created", DataTableSortDirection.Descending),
                new DataTableSortDescriptor("email", DataTableSortDirection.Ascending),
            },
            ColumnFilters = new[]
            {
                new DataTableColumnFilter("status", new[] { "failed", "success" }),
                new DataTableColumnFilter("amount", new[] { "100" }) { Operator = DataTableFilterOperator.GreaterThan },
                new DataTableColumnFilter("email", new[] { "example.com" }),
            },
            PageIndex = 1,
            PageSize = 50,
            GlobalFilter = "weekly report",
            HiddenColumns = new[] { "amount" },
            ColumnOrder = new[] { "status", "email" },
            ColumnPinning = new DataTableColumnPinningState { Start = new[] { "email" }, End = new[] { "amount" } },
            ColumnWidths = new Dictionary<string, double>(StringComparer.Ordinal) { ["email"] = 220.5 },
            Grouping = new[] { "status" },
        };

        var query = DataTableUrlState.ToQueryString(state, options);

        Assert.Contains("tasks.page=2", query);
        Assert.Contains("tasks.perPage=50", query);
        Assert.Contains("tasks.search=weekly%20report", query);
        Assert.Contains("tasks.sort=created.desc,email.asc", query);
        Assert.Contains("tasks.hidden=amount", query);
        Assert.Contains("tasks.order=status,email", query);
        Assert.Contains("tasks.pinStart=email", query);
        Assert.Contains("tasks.pinEnd=amount", query);
        Assert.Contains("tasks.group=status", query);
        Assert.Contains("tasks.widths=email:220.5", query);
        Assert.Contains("tasks.status=failed,success", query);
        Assert.Contains("tasks.amount=gt.100", query);
        Assert.Contains("tasks.email=example.com", query);

        var parsed = DataTableUrlState.Parse(query, options);
        Assert.Equal(1, parsed.PageIndex);
        Assert.Equal(50, parsed.PageSize);
        Assert.Equal("weekly report", parsed.GlobalFilter);
        Assert.Equal(new[] { "created", "email" }, parsed.Sorting.Select(item => item.ColumnId).ToArray());
        Assert.Equal(DataTableSortDirection.Descending, parsed.Sorting[0].Direction);
        Assert.Equal(new[] { "amount" }, parsed.HiddenColumns.ToArray());
        Assert.Equal(new[] { "status", "email" }, parsed.ColumnOrder.ToArray());
        Assert.Equal(new[] { "email" }, parsed.ColumnPinning!.Start.ToArray());
        Assert.Equal(new[] { "amount" }, parsed.ColumnPinning.End.ToArray());
        Assert.Equal(220.5d, parsed.ColumnWidths["email"]);
        Assert.Equal(new[] { "status" }, parsed.Grouping!.ToArray());
        Assert.Equal(3, parsed.ColumnFilters.Count);
        var status = parsed.ColumnFilters.Single(filter => filter.ColumnId == "status");
        Assert.Equal(DataTableFilterOperator.In, status.Operator);
        Assert.Equal(new[] { "failed", "success" }, status.Values.ToArray());
        var amount = parsed.ColumnFilters.Single(filter => filter.ColumnId == "amount");
        Assert.Equal(DataTableFilterOperator.GreaterThan, amount.Operator);
        Assert.Equal(new[] { "100" }, amount.Values.ToArray());
        Assert.Equal(DataTableFilterOperator.Contains,
            parsed.ColumnFilters.Single(filter => filter.ColumnId == "email").Operator);
    }

    [Fact]
    public void UrlState_EscapesValuesAndRoundTripsAdvancedGroups()
    {
        var options = DataTableUrlOptions.FromColumns(UrlColumns());
        var tricky = "a,b;c:d(e)|f\\g";
        var group = new DataTableColumnFilter("amount", new[] { "a", "30" })
        {
            Conditions = new[]
            {
                new DataTableFilterCondition("email", DataTableFilterOperator.Contains, "a"),
                new DataTableFilterCondition("amount", DataTableFilterOperator.GreaterThan, "30"),
            },
            LogicalOperator = DataTableFilterLogicalOperator.Or,
        };
        var state = new DataTableState
        {
            ColumnFilters = new[]
            {
                new DataTableColumnFilter("email", new[] { tricky }),
                group,
            },
        };

        var query = DataTableUrlState.ToQueryString(state, options);

        var parsed = DataTableUrlState.Parse(query, options);
        var parsedTricky = parsed.ColumnFilters.Single(filter => filter.ColumnId == "email" &&
            filter.Conditions.Count == 0);
        Assert.Equal(new[] { tricky }, parsedTricky.Values.ToArray());

        var parsedGroup = parsed.ColumnFilters.Single(filter => filter.Conditions.Count > 0);
        Assert.Equal(DataTableFilterLogicalOperator.Or, parsedGroup.LogicalOperator);
        Assert.Equal(2, parsedGroup.Conditions.Count);
        Assert.Equal(DataTableFilterOperator.Contains, parsedGroup.Conditions[0].Operator);
        Assert.Equal("a", parsedGroup.Conditions[0].Value);
        Assert.Equal("amount", parsedGroup.Conditions[1].ColumnId);
        Assert.Equal(DataTableFilterOperator.GreaterThan, parsedGroup.Conditions[1].Operator);
        Assert.Equal("30", parsedGroup.Conditions[1].Value);
    }

    [Fact]
    public void UrlState_RespectsAllowlistAndTablePrefix()
    {
        var options = new DataTableUrlOptions
        {
            TableId = "left",
            AllowedColumns = new HashSet<string>(StringComparer.Ordinal) { "email" },
        };
        var parsed = DataTableUrlState.Parse(
            "?left.email=ken&left.status=success&right.email=other&page=3&left.page=2&left.sort=email.desc,status.asc",
            options);

        Assert.Equal(1, parsed.PageIndex);
        Assert.Equal("email", Assert.Single(parsed.ColumnFilters).ColumnId);
        Assert.Equal("email", Assert.Single(parsed.Sorting).ColumnId);
        var serialized = DataTableUrlState.ToQueryString(
            new DataTableState
            {
                ColumnFilters = new[]
                {
                    new DataTableColumnFilter("email", new[] { "ken" }),
                    new DataTableColumnFilter("status", new[] { "success" }),
                },
            },
            options);
        Assert.Equal("left.email=ken", serialized);
    }

    [Fact]
    public void UrlState_IntegratesWithNavigationManager()
    {
        var navigation = new TestNavigationManager("https://example.test/orders?left.email=ken");
        var options = new DataTableUrlOptions { TableId = "left" };

        var parsed = DataTableUrlState.Parse(navigation, options);
        Assert.Equal("ken", Assert.Single(parsed.ColumnFilters).Values[0]);

        var uri = DataTableUrlState.ToUri(navigation, new DataTableState
        {
            Sorting = new[] { new DataTableSortDescriptor("email", DataTableSortDirection.Descending) },
        }, options);
        Assert.Equal("https://example.test/orders?left.sort=email.desc", uri);
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager(string uri)
        {
            Initialize("https://example.test/", uri);
        }

        protected override void NavigateToCore(string uri, bool forceLoad)
        {
        }
    }

    // ---------------------------------------------------------------- Sorting

    [Fact]
    public void Sorting_DefaultSortingSeedsTheTableAndState()
    {
        var cut = RenderTable(Payments, Columns(), parameters => parameters
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.DefaultSorting, new[]
            {
                new DataTableSortDescriptor("amount", DataTableSortDirection.Descending),
            }));

        Assert.Equal("874", cut.FindAll("tbody [data-slot='table-cell']")[1].TextContent.Trim());
        Assert.Equal("descending", cut.Find("th[data-column-id='amount']").GetAttribute("aria-sort"));
        Assert.Equal("amount", Assert.Single(cut.Instance.GetState().Sorting).ColumnId);
    }

    [Fact]
    public void Sorting_StateNormalizesUnknownDuplicatesAndNonSortable()
    {
        var state = new DataTableState
        {
            Sorting = new[]
            {
                new DataTableSortDescriptor("email", DataTableSortDirection.None),
                new DataTableSortDescriptor("missing", DataTableSortDirection.Ascending),
                new DataTableSortDescriptor("email", DataTableSortDirection.Descending),
                new DataTableSortDescriptor("email", DataTableSortDirection.Ascending),
                new DataTableSortDescriptor("status", DataTableSortDirection.Ascending),
            },
        };
        var columns = Columns()
            .Where(column => column.Id != "status")
            .Append(new DataTableColumn<Payment>
            {
                Id = "status",
                Header = "Status",
                Hideable = false,
                Cell = payment => builder => builder.AddContent(0, payment.Status),
                SearchText = payment => payment.Status,
            })
            .ToArray();
        var cut = RenderTable(Payments, columns, parameters => parameters
            .Add(table => table.State, state)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));

        var descriptor = Assert.Single(cut.Instance.GetState().Sorting);
        Assert.Equal("email", descriptor.ColumnId);
        Assert.Equal(DataTableSortDirection.Descending, descriptor.Direction);
    }

    [Fact]
    public void Sorting_CustomComparerChangesOrder()
    {
        var columns = new[]
        {
            new DataTableColumn<Payment>
            {
                Id = "email",
                Header = "Email",
                Cell = payment => builder => builder.AddContent(0, payment.Email),
                SortKey = payment => payment.Email,
                SortComparer = Comparer<IComparable?>.Create((left, right) =>
                    string.Compare(right?.ToString(), left?.ToString(), StringComparison.OrdinalIgnoreCase)),
            },
        };
        var cut = RenderTable(Payments, columns, parameters => parameters
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.DefaultSorting, new[]
            {
                new DataTableSortDescriptor("email", DataTableSortDirection.Ascending),
            }));

        Assert.Equal("Silas22@example.com", cut.FindAll("tbody [data-slot='table-cell']")[0].TextContent.Trim());
    }

    [Fact]
    public async Task Sorting_MenuEditsMultiColumnSortStateAndPriorityBadges()
    {
        var changed = new List<IReadOnlyList<DataTableSortDescriptor>>();
        var cut = RenderTable(Payments, Columns(), parameters => parameters
            .Add(table => table.ShowSortMenu, true)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.SortingChanged, value => changed.Add(value)));

        cut.Find("[data-sort-menu-trigger]").Click();
        cut.Find("[data-sort-add='email']").Click();
        cut.WaitForAssertion(() => Assert.Single(changed));
        Assert.Equal("email", changed[^1][0].ColumnId);

        // Add a second descriptor through the public controlled setter to test priority badges and
        // the menu's direction/move/remove controls.
        await cut.InvokeAsync(() => cut.Instance.SetSortingAsync(new[]
        {
            new DataTableSortDescriptor("status", DataTableSortDirection.Ascending),
            new DataTableSortDescriptor("email", DataTableSortDirection.Ascending),
        }));
        Assert.Equal("1", cut.Find("th[data-column-id='status'] [data-sort-priority]").TextContent.Trim());
        Assert.Equal("2", cut.Find("th[data-column-id='email'] [data-sort-priority]").TextContent.Trim());

        cut.Find("[data-sort-descriptor='status'] button[aria-label='Sort descending']").Click();
        cut.WaitForAssertion(() =>
            Assert.Equal(DataTableSortDirection.Descending, cut.Instance.GetState().Sorting[0].Direction));

        cut.Find("[data-sort-descriptor='email'] button[aria-label='Move sort up']").Click();
        cut.WaitForAssertion(() => Assert.Equal("email", cut.Instance.GetState().Sorting[0].ColumnId));

        cut.Find("button[aria-label='Clear sort']").Click();
        cut.WaitForAssertion(() => Assert.Empty(cut.Instance.GetState().Sorting));
    }

    [Fact]
    public void Sorting_QuerySortAppendsDeterministicTieBreaker()
    {
        var columns = new[]
        {
            new DataTableColumn<Payment>
            {
                Id = "status",
                Header = "Status",
                SortExpression = payment => payment.Status,
            },
            new DataTableColumn<Payment>
            {
                Id = "amount",
                Header = "Amount",
                SortExpression = payment => payment.Amount,
            },
        };
        var args = new DataTableLoadDataArgs
        {
            Sorts = new[] { new DataTableSortDescriptor("status", DataTableSortDirection.Ascending) },
            Skip = 1,
            Top = 2,
        };

        var withoutTie = DataTableQuery.Apply(Payments.AsQueryable(), args, columns).Select(payment => payment.Id).ToArray();
        var firstArgs = new DataTableLoadDataArgs
        {
            Sorts = args.Sorts,
            Skip = 0,
            Top = 3,
        };
        var secondArgs = new DataTableLoadDataArgs
        {
            Sorts = args.Sorts,
            Skip = 3,
            Top = 3,
        };
        var firstPage = DataTableQuery.Apply(Payments.AsQueryable(), firstArgs, columns,
            payment => payment.Amount).Select(payment => payment.Id).ToArray();
        var secondPage = DataTableQuery.Apply(Payments.AsQueryable(), secondArgs, columns,
            payment => payment.Amount).Select(payment => payment.Id).ToArray();

        Assert.Equal(2, withoutTie.Length);
        Assert.Equal(5, firstPage.Concat(secondPage).Distinct().Count());
        // Tie-breaker amount ascending inside status: failed 721; processing 837; success 242,316,874.
        Assert.Equal(new[] { "5", "3", "2", "1", "4" }, firstPage.Concat(secondPage).ToArray());
    }

    [Fact]
    public void Sorting_ServerExpressionOnlyColumnIsSortable()
    {
        var sortings = new List<IReadOnlyList<DataTableSortDescriptor>>();
        var columns = new[]
        {
            new DataTableColumn<Payment>
            {
                Id = "amount",
                Header = "Amount",
                Cell = payment => builder => builder.AddContent(0, payment.Amount.ToString()),
                SortExpression = payment => payment.Amount,
            },
        };
        var cut = RenderTable(Payments, columns, parameters => parameters
            .Add(table => table.LoadData, args => { })
            .Add(table => table.TotalCount, Payments.Length)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.SortingChanged, value => sortings.Add(value)));

        Assert.NotNull(cut.Find("th[data-column-id='amount'] [data-slot='dropdown-menu-trigger']"));
        cut.Find("th[data-column-id='amount'] [data-slot='dropdown-menu-trigger']").Click();
        cut.FindAll("[data-slot='dropdown-menu-content'] [data-slot='dropdown-menu-item']")
            .First(item => item.TextContent.Trim() == "Asc")
            .Click();
        cut.WaitForAssertion(() => Assert.Single(sortings));
        Assert.Equal("amount", sortings[^1][0].ColumnId);
    }

    // ---------------------------------------------------------------- Command filter / shortcuts / live region / templates

    [Fact]
    public async Task CommandFilter_OpensFiltersColumnsAndClears()
    {
        var filters = new List<IReadOnlyList<DataTableColumnFilter>>();
        var cut = RenderTable(Payments, Columns(), parameters => parameters
            .Add(table => table.ShowCommandFilter, true)
            .Add(table => table.ShowGlobalFilter, false)
            .Add(table => table.ShowFilterBar, false)
            .Add(table => table.ShowFilterChips, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.ColumnFiltersChanged, value => filters.Add(value)));

        cut.Find("[data-command-filter-trigger]").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-command-filter-column='email']")));

        cut.Find("[data-command-filter-column='email']").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-command-filter-editor='email']")));
        cut.Find("input[aria-label='Filter Email']").Input("ken");
        cut.WaitForAssertion(() => Assert.Single(filters));
        Assert.Equal("email", filters[^1][0].ColumnId);
        Assert.Single(cut.FindAll("tbody [data-slot='table-row']"));

        await cut.InvokeAsync(() => cut.Instance.OnShortcutAsync("command-filter"));
        // Close/reopen the dialog: selection resets to the column list.
        await cut.InvokeAsync(() => cut.Instance.OnShortcutAsync("command-filter"));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-command-filter-clear]")));
        cut.Find("[data-command-filter-clear]").Click();
        cut.WaitForAssertion(() => Assert.Empty(filters[^1]));
        Assert.Equal(5, cut.FindAll("tbody [data-slot='table-row']").Count);
    }

    [Fact]
    public async Task Shortcuts_ClearSelectionAndToggleCommandFilter()
    {
        var selected = new List<IReadOnlySet<string>>();
        var cut = RenderTable(Payments, Columns(), parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.ShowCommandFilter, true)
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.SelectedIdsChanged, value => selected.Add(value)));

        cut.FindAll("button[aria-label='Select row']")[0].Click();
        Assert.Single(selected[^1]);
        await cut.InvokeAsync(() => cut.Instance.OnShortcutAsync("clear-selection"));
        Assert.Empty(selected[^1]);

        await cut.InvokeAsync(() => cut.Instance.OnShortcutAsync("command-filter"));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-slot='dialog-content']")));
    }

    [Fact]
    public async Task Announcements_ReportResultsAfterDebounce()
    {
        var module = JSInterop.SetupModule("./_content/DB.Blazor.ShadcnUI/dp-datatable.js");
        var cut = RenderTable(Payments, Columns(), parameters => parameters
            .Add(table => table.ShowToolbar, true)
            .Add(table => table.ShowFilterBar, false)
            .Add(table => table.ShowFilterChips, false)
            .Add(table => table.ShowPagination, false));

        var live = cut.Find("[data-slot='data-table-live-region']");
        Assert.Equal("polite", live.GetAttribute("aria-live"));
        cut.WaitForAssertion(() => Assert.NotEmpty(module.Invocations["announce"]));
        Assert.Equal("5 results, page 1 of 1", module.Invocations["announce"][^1].Arguments[1]);
        Assert.Equal(500, module.Invocations["announce"][^1].Arguments[2]);

        cut.Find("input[data-slot='input']").Input("success");
        cut.WaitForAssertion(() => Assert.Contains(module.Invocations["announce"],
            invocation => Equals(invocation.Arguments[1], "3 results, page 1 of 1")));
        await Task.CompletedTask;
    }

    [Fact]
    public void Templates_ReplaceLoadingAndEmptyStates()
    {
        var loading = RenderTable(Payments, Columns(), parameters => parameters
            .Add(table => table.IsLoading, true)
            .Add(table => table.LoadingTemplate, builder => builder.AddContent(0, "loading-template"))
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));
        Assert.Contains("loading-template", loading.Find("[data-slot='data-table-loading']").TextContent);

        var empty = RenderTable(Array.Empty<Payment>(), Columns(), parameters => parameters
            .Add(table => table.EmptyTemplate, builder => builder.AddContent(0, "empty-template"))
            .Add(table => table.ShowToolbar, false)
            .Add(table => table.ShowPagination, false));
        Assert.Contains("empty-template", empty.Find("[data-slot='table-body']").TextContent);
    }
}
