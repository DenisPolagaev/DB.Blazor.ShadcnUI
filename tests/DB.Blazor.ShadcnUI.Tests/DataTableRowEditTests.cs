using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins F8: the row editor (start/save/cancel/create, the default and custom forms and the value
/// contract), expand/collapse all and lazily loaded child rows with their cache and error states.
/// </summary>
public class DataTableRowEditTests : BunitContext
{
    public DataTableRowEditTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    private sealed record Payment(string Id, string Status, string Email, int Amount);

    private static readonly Payment[] Payments =
    {
        new("1", "success", "ken99@example.com", 316),
        new("2", "success", "Abe45@example.com", 242),
        new("3", "processing", "Monserrat44@example.com", 837),
        new("4", "success", "Silas22@example.com", 874),
        new("5", "failed", "carmella@example.com", 721),
    };

    private static IReadOnlyList<DataTableColumn<Payment>> CreateColumns(bool editable = false) => new[]
    {
        new DataTableColumn<Payment>
        {
            Id = "status",
            Header = "Status",
            Hideable = false,
            Cell = payment => builder => builder.AddContent(0, payment.Status),
            SearchText = payment => payment.Status,
            ExportValue = payment => payment.Status,
        },
        new DataTableColumn<Payment>
        {
            Id = "email",
            Header = "Email",
            Cell = payment => builder => builder.AddContent(0, payment.Email.ToLowerInvariant()),
            SortKey = payment => payment.Email,
            SearchText = payment => payment.Email,
            ExportValue = payment => payment.Email,
            Editable = editable,
            CellEditor = editable
                ? payment => builder =>
                {
                    builder.OpenElement(0, "input");
                    builder.AddAttribute(1, "data-cell-editor", "true");
                    builder.CloseElement();
                }
                : null,
        },
        new DataTableColumn<Payment>
        {
            Id = "amount",
            Header = "Amount",
            Cell = payment => builder => builder.AddContent(0, payment.Amount.ToString()),
            SortKey = payment => payment.Amount,
            ExportValue = payment => payment.Amount,
        },
    };

    private static Payment UpdatePayment(Payment payment, string columnId, string? value) => columnId switch
    {
        "status" => payment with { Status = value ?? string.Empty },
        "email" => payment with { Email = value ?? string.Empty },
        "amount" => payment with { Amount = int.TryParse(value, out var amount) ? amount : payment.Amount },
        _ => payment,
    };

    private IRenderedComponent<DataTable<Payment>> RenderTable(
        Action<ComponentParameterCollectionBuilder<DataTable<Payment>>>? configure = null,
        bool editable = false)
    {
        return Render<DataTable<Payment>>(parameters =>
        {
            parameters
                .Add(table => table.Items, Payments)
                .Add(table => table.Columns, CreateColumns(editable))
                .Add(table => table.Selectable, false)
                .Add(table => table.ShowPagination, false);
            configure?.Invoke(parameters);
        });
    }

    [Fact]
    public void DataTable_RowActionsAppearOnlyWhenRowEditingIsEnabled()
    {
        var disabled = RenderTable();
        Assert.Empty(disabled.FindAll("[data-slot='data-table-row-edit']"));
        Assert.Empty(disabled.FindAll("[data-slot='data-table-add-row']"));

        var enabled = RenderTable(parameters => parameters.Add(table => table.AllowRowEdit, true));
        Assert.Equal(5, enabled.FindAll("[data-slot='data-table-row-edit']").Count);
        Assert.NotNull(enabled.Find("[data-slot='data-table-add-row']"));
        Assert.NotNull(enabled.Find("th [class='sr-only']"));
    }

    [Fact]
    public void DataTable_EditModeRowEnablesRowEditingWithoutTheShorthand()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.EditMode, DataTableEditMode.Row));

        Assert.Equal(5, cut.FindAll("[data-slot='data-table-row-edit']").Count);
    }

    [Fact]
    public void DataTable_EditModeNoneDisablesBothEditors()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.EditMode, DataTableEditMode.None)
            .Add(table => table.AllowRowEdit, true), editable: true);

        Assert.Empty(cut.FindAll("[data-slot='data-table-row-edit']"));
        Assert.Empty(cut.FindAll("[data-slot='data-table-add-row']"));

        var email = cut.FindAll("tbody [data-slot='table-row']")[0]
            .QuerySelectorAll("[data-slot='table-cell']")[1];
        Assert.Null(email.GetAttribute("tabindex"));
        email.TriggerEvent("ondblclick", new MouseEventArgs { Detail = 2 });
        Assert.Empty(cut.FindAll("div[data-editing='true']"));
    }

    [Fact]
    public void DataTable_EditButtonOpensTheRowFormAndRaisesRowEdit()
    {
        Payment? edited = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.AllowRowEdit, true)
            .Add(table => table.RowEdit, payment => edited = payment));

        cut.FindAll("[data-slot='data-table-row-edit']")[0].Click();

        Assert.NotNull(edited);
        Assert.Equal("1", edited!.Id);
        Assert.NotNull(cut.Find("[data-slot='data-table-row-edit-form']"));
        Assert.NotNull(cut.Find("input[data-row-edit-column='email']"));
        Assert.NotNull(cut.Find("input[data-row-edit-column='amount']"));
    }

    [Fact]
    public async Task DataTable_StartRowEditExposesValuesFromExportValue()
    {
        var cut = RenderTable(parameters => parameters.Add(table => table.AllowRowEdit, true));

        await cut.InvokeAsync(() => cut.Instance.StartRowEditAsync(Payments[1]));

        Assert.True(cut.Instance.IsRowEditing(Payments[1]));
        Assert.NotNull(cut.Instance.CurrentRowEdit);
        Assert.Equal("Abe45@example.com", cut.Instance.CurrentRowEdit!.GetValue("email"));
        Assert.Equal("242", cut.Instance.CurrentRowEdit.GetValue("amount"));
        Assert.Equal("success", cut.Instance.CurrentRowEdit.GetValue("status"));
        Assert.Equal("Abe45@example.com", cut.Find("input[data-row-edit-column='email']").GetAttribute("value"));
    }

    [Fact]
    public async Task DataTable_CancelRowEditClosesTheFormWithoutRowUpdate()
    {
        Payment? updated = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.AllowRowEdit, true)
            .Add(table => table.RowUpdate, payment => updated = payment));

        await cut.InvokeAsync(() => cut.Instance.StartRowEditAsync(Payments[0]));
        cut.Find("input[data-row-edit-column='email']").Input("changed@example.com");
        await cut.InvokeAsync(() => cut.Instance.CancelRowEditAsync());

        Assert.Null(cut.Instance.CurrentRowEdit);
        Assert.False(cut.Instance.IsRowEditing(Payments[0]));
        Assert.Null(updated);
        Assert.Empty(cut.FindAll("input[data-row-edit-column]"));
    }

    [Fact]
    public async Task DataTable_SaveAppliesRowUpdateValueForEveryVisibleColumn()
    {
        Payment? updated = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.AllowRowEdit, true)
            .Add(table => table.RowUpdateValue, (Func<Payment, string, string?, Payment>)UpdatePayment)
            .Add(table => table.RowUpdate, payment => updated = payment));

        await cut.InvokeAsync(() => cut.Instance.StartRowEditAsync(Payments[0]));
        cut.Find("input[data-row-edit-column='email']").Input("changed@example.com");
        cut.Find("input[data-row-edit-column='amount']").Input("500");
        cut.Find("[data-row-edit-action='save']").Click();

        Assert.NotNull(updated);
        Assert.Equal("changed@example.com", updated!.Email);
        Assert.Equal(500, updated.Amount);
        Assert.Equal("success", updated.Status);
        Assert.Null(cut.Instance.CurrentRowEdit);
        Assert.Empty(cut.FindAll("input[data-row-edit-column]"));
    }

    [Fact]
    public async Task DataTable_SaveWithoutMapperRaisesTheOriginalItem()
    {
        Payment? updated = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.AllowRowEdit, true)
            .Add(table => table.RowUpdate, payment => updated = payment));

        await cut.InvokeAsync(() => cut.Instance.StartRowEditAsync(Payments[2]));
        cut.Find("input[data-row-edit-column='email']").Input("ignored@example.com");
        await cut.InvokeAsync(() => cut.Instance.SaveRowEditAsync());

        Assert.NotNull(updated);
        Assert.Same(Payments[2], updated);
        Assert.Null(cut.Instance.CurrentRowEdit);
    }

    [Fact]
    public async Task DataTable_SaveWithAnExplicitItemUsesIt()
    {
        Payment? updated = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.AllowRowEdit, true)
            .Add(table => table.RowUpdate, payment => updated = payment));

        await cut.InvokeAsync(() => cut.Instance.StartRowEditAsync(Payments[0]));
        var replacement = Payments[0] with { Email = "explicit@example.com", Amount = 999 };
        await cut.InvokeAsync(() => cut.Instance.SaveRowEditAsync(replacement));

        Assert.NotNull(updated);
        Assert.Equal("explicit@example.com", updated!.Email);
        Assert.Equal(999, updated.Amount);
    }

    [Fact]
    public async Task DataTable_EnterSavesAndEscapeCancelsTheRowForm()
    {
        Payment? updated = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.AllowRowEdit, true)
            .Add(table => table.RowUpdateValue, (Func<Payment, string, string?, Payment>)UpdatePayment)
            .Add(table => table.RowUpdate, payment => updated = payment));

        await cut.InvokeAsync(() => cut.Instance.StartRowEditAsync(Payments[0]));
        cut.Find("input[data-row-edit-column='email']").Input("enter@example.com");
        cut.Find("[data-slot='data-table-row-edit-form']").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Equal("enter@example.com", updated?.Email);

        await cut.InvokeAsync(() => cut.Instance.StartRowEditAsync(Payments[1]));
        cut.Find("[data-slot='data-table-row-edit-form']").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.Null(cut.Instance.CurrentRowEdit);
    }

    [Fact]
    public async Task DataTable_AddRowUsesTheFactoryAndRaisesRowCreate()
    {
        Payment? created = null;
        Payment? updated = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.AllowRowEdit, true)
            .Add(table => table.RowFactory, () => new Payment("new", "pending", string.Empty, 0))
            .Add(table => table.RowCreate, payment => created = payment)
            .Add(table => table.RowUpdateValue, (Func<Payment, string, string?, Payment>)UpdatePayment)
            .Add(table => table.RowUpdate, payment => updated = payment));

        cut.Find("[data-slot='data-table-add-row']").Click();

        Assert.NotNull(created);
        Assert.Equal("new", created!.Id);
        Assert.True(cut.Instance.IsAddingRow);
        Assert.NotNull(cut.Find("[data-slot='data-table-create-row']"));

        cut.Find("input[data-row-edit-column='email']").Input("created@example.com");
        cut.Find("[data-row-edit-action='save']").Click();

        Assert.NotNull(updated);
        Assert.Equal("created@example.com", updated!.Email);
        Assert.Equal("new", updated.Id);
        Assert.False(cut.Instance.IsAddingRow);
        Assert.Empty(cut.FindAll("[data-slot='data-table-create-row']"));
    }

    [Fact]
    public async Task DataTable_AddRowAcceptsAnExplicitItem()
    {
        Payment? created = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.AllowRowEdit, true)
            .Add(table => table.RowCreate, payment => created = payment));

        var draft = new Payment("draft", "pending", "draft@example.com", 10);
        await cut.InvokeAsync(() => cut.Instance.AddRowAsync(draft));

        Assert.Same(draft, created);
        Assert.True(cut.Instance.IsAddingRow);
        Assert.Equal("draft@example.com", cut.Find("input[data-row-edit-column='email']").GetAttribute("value"));
    }

    [Fact]
    public void DataTable_AddRowWithoutFactoryUsesDefaultAndStillRenders()
    {
        var raised = false;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.AllowRowEdit, true)
            .Add(table => table.RowCreate, _ => raised = true));

        cut.Find("[data-slot='data-table-add-row']").Click();

        Assert.True(raised);
        Assert.True(cut.Instance.IsAddingRow);
        Assert.NotNull(cut.Find("[data-slot='data-table-create-row']"));
        Assert.Equal(3, cut.FindAll("input[data-row-edit-column]").Count);
    }

    [Fact]
    public async Task DataTable_CustomRowEditTemplateReplacesTheDefaultForm()
    {
        Payment? updated = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.AllowRowEdit, true)
            .Add(table => table.RowEditTemplate, payment => builder =>
            {
                builder.OpenElement(0, "div");
                builder.AddAttribute(1, "data-testid", "custom-row-form");
                builder.AddContent(2, "Editing " + payment.Id);
                builder.CloseElement();
            })
            .Add(table => table.RowUpdate, payment => updated = payment));

        await cut.InvokeAsync(() => cut.Instance.StartRowEditAsync(Payments[0]));

        Assert.NotNull(cut.Find("[data-testid='custom-row-form']"));
        Assert.Empty(cut.FindAll("input[data-row-edit-column]"));

        var replacement = Payments[0] with { Email = "custom@example.com" };
        cut.Find("[data-row-edit-action='save']").Click();
        Assert.NotNull(updated);
        Assert.Same(Payments[0], updated);

        await cut.InvokeAsync(() => cut.Instance.StartRowEditAsync(Payments[0]));
        await cut.InvokeAsync(() => cut.Instance.SaveRowEditAsync(replacement));
        Assert.Equal("custom@example.com", updated!.Email);
    }

    [Fact]
    public void DataTable_ExpandAllRowsExpandsTheExpandableRowsAndReportsIds()
    {
        IReadOnlySet<string>? expanded = null;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.RowDetail, payment => builder => builder.AddContent(0, "detail-" + payment.Id))
            .Add(table => table.ExpandedRowIdsChanged, ids => expanded = ids));

        cut.Find("[data-slot='data-table-expand-all']").Click();

        Assert.Equal(5, cut.FindAll("[data-slot='table-row'][data-state='expanded']").Count);
        Assert.Equal(5, cut.FindAll("button[aria-label='Collapse row']").Count);
        Assert.NotNull(expanded);
        Assert.Equal(5, expanded!.Count);
        Assert.Equal("true", cut.Find("[data-slot='data-table-expand-all']").GetAttribute("aria-pressed"));

        cut.Find("[data-slot='data-table-expand-all']").Click();
        Assert.Empty(cut.FindAll("[data-slot='table-row'][data-state='expanded']"));
        Assert.Empty(expanded!);
    }

    [Fact]
    public void DataTable_ExpandAllRespectsRowCanExpand()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.RowDetail, payment => builder => builder.AddContent(0, "detail"))
            .Add(table => table.RowCanExpand, payment => payment.Status != "failed"));

        cut.Find("[data-slot='data-table-expand-all']").Click();

        Assert.Equal(4, cut.FindAll("[data-slot='table-row'][data-state='expanded']").Count);
        Assert.Equal(4, cut.FindAll("button[aria-label='Collapse row']").Count);
    }

    [Fact]
    public void DataTable_ExpandAllParameterSeedsTheExpandedRows()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.RowDetail, payment => builder => builder.AddContent(0, "detail"))
            .Add(table => table.ExpandAll, true));

        Assert.Equal(5, cut.FindAll("[data-slot='table-row'][data-state='expanded']").Count);

        var hiddenButton = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.RowDetail, payment => builder => builder.AddContent(0, "detail"))
            .Add(table => table.ExpandAll, true)
            .Add(table => table.ShowExpandAll, false));
        Assert.Empty(hiddenButton.FindAll("[data-slot='data-table-expand-all']"));
    }

    [Fact]
    public async Task DataTable_ProgrammaticExpandAndCollapseAllWork()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.RowDetail, payment => builder => builder.AddContent(0, "detail")));

        await cut.InvokeAsync(() => cut.Instance.ExpandAllRowsAsync());
        Assert.Equal(5, cut.FindAll("[data-slot='table-row'][data-state='expanded']").Count);

        await cut.InvokeAsync(() => cut.Instance.CollapseAllRowsAsync());
        Assert.Empty(cut.FindAll("[data-slot='table-row'][data-state='expanded']"));
    }

    [Fact]
    public void DataTable_LoadChildDataRendersALoadingRowThenNestsTheChildren()
    {
        var completion = new TaskCompletionSource<IReadOnlyList<Payment>>();
        var calls = 0;
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.LoadChildData, payment =>
            {
                calls++;
                return completion.Task;
            }));

        cut.Find("button[aria-label='Expand row']").Click();
        Assert.Single(cut.FindAll("[data-slot='data-table-child-loading']"));

        completion.SetResult(new[] { new Payment("1-a", "success", "child@example.com", 1) });
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='data-table-child-row']")));
        Assert.Equal(1, calls);
        Assert.Empty(cut.FindAll("[data-slot='data-table-child-loading']"));
        Assert.Contains("child@example.com", cut.Find("[data-slot='data-table-child-row']").TextContent);
        Assert.Equal("1", cut.Find("[data-slot='data-table-child-row']").GetAttribute("data-depth"));

        // Collapse and expand again: the cache answers without a second load.
        cut.Find("button[aria-label='Collapse row']").Click();
        cut.Find("button[aria-label='Expand row']").Click();
        Assert.Single(cut.FindAll("[data-slot='data-table-child-row']"));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void DataTable_LoadChildDataFailureRendersAnErrorRow()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.LoadChildData, _ => throw new InvalidOperationException("boom")));

        cut.Find("button[aria-label='Expand row']").Click();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='data-table-child-error']")));
        Assert.Contains("Could not load child rows.", cut.Find("[data-slot='data-table-child-error']").TextContent);
    }

    [Fact]
    public void DataTable_ChildRowTemplateReplacesTheDefaultCells()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.LoadChildData, payment => Task.FromResult<IReadOnlyList<Payment>>(
                new[] { new Payment(payment.Id + "-a", payment.Status, "nested@example.com", 1) }))
            .Add(table => table.ChildRowTemplate, payment => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "data-testid", "child-template");
                builder.AddContent(2, payment.Email);
                builder.CloseElement();
            }));

        cut.Find("button[aria-label='Expand row']").Click();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-testid='child-template']")));
        Assert.Equal("nested@example.com", cut.Find("[data-testid='child-template']").TextContent);
        Assert.Empty(cut.FindAll("[data-slot='data-table-child-row'] input"));
    }

    [Fact]
    public void DataTable_ChildRowsHaveTheirOwnExpanders()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.LoadChildData, payment => Task.FromResult<IReadOnlyList<Payment>>(
                payment.Id switch
                {
                    "1" => new[] { new Payment("1-a", "success", "child@example.com", 1) },
                    "1-a" => new[] { new Payment("1-a-1", "success", "grandchild@example.com", 2) },
                    _ => Array.Empty<Payment>(),
                })));

        cut.Find("button[aria-label='Expand row']").Click();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='data-table-child-row']")));

        cut.Find("button[aria-label='Expand child row']").Click();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='data-table-child-row'][data-depth='2']")));
    }

    [Fact]
    public void DataTable_RowDetailAndChildRowsRenderTogether()
    {
        var cut = RenderTable(parameters => parameters
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.RowDetail, payment => builder => builder.AddContent(0, "detail-" + payment.Id))
            .Add(table => table.LoadChildData, payment => Task.FromResult<IReadOnlyList<Payment>>(
                new[] { new Payment(payment.Id + "-a", payment.Status, "child@example.com", 1) })));

        cut.Find("button[aria-label='Expand row']").Click();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='data-table-child-row']")));
        Assert.Single(cut.FindAll("[data-slot='table-row'][data-state='expanded']"));
        Assert.Contains("detail-1", cut.Find("[data-slot='table-row'][data-state='expanded']").TextContent);
    }

    [Fact]
    public void DataTable_RowEditingStillWorksInLoadDataMode()
    {
        var loads = 0;
        Payment? updated = null;
        var cut = Render<DataTable<Payment>>(parameters => parameters
            .Add(table => table.Items, Payments)
            .Add(table => table.Columns, CreateColumns())
            .Add(table => table.Selectable, false)
            .Add(table => table.ShowPagination, false)
            .Add(table => table.LoadData, _ => loads++)
            .Add(table => table.RowId, payment => payment.Id)
            .Add(table => table.AllowRowEdit, true)
            .Add(table => table.RowUpdateValue, (Func<Payment, string, string?, Payment>)UpdatePayment)
            .Add(table => table.RowUpdate, payment => updated = payment));

        cut.WaitForAssertion(() => Assert.Equal(1, loads));

        cut.Find("[data-slot='data-table-row-edit']").Click();
        cut.Find("input[data-row-edit-column='email']").Input("server@example.com");
        cut.Find("[data-row-edit-action='save']").Click();

        Assert.NotNull(updated);
        Assert.Equal("server@example.com", updated!.Email);
        Assert.Equal(1, loads);
    }

    [Fact]
    public async Task DataTable_StartRowEditIgnoresAnItemThatIsNotRendered()
    {
        var cut = RenderTable(parameters => parameters.Add(table => table.AllowRowEdit, true));
        var stranger = new Payment("999", "pending", "stranger@example.com", 1);

        await cut.InvokeAsync(() => cut.Instance.StartRowEditAsync(stranger));

        Assert.Null(cut.Instance.CurrentRowEdit);
        Assert.Empty(cut.FindAll("input[data-row-edit-column]"));
    }
}
