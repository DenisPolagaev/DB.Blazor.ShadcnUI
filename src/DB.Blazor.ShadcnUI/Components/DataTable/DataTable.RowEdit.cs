using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The row-edit half of <see cref="DataTable{TItem}"/>: a per-row form in addition to the inline
/// cell editor, plus the create path ("Add row").
/// </summary>
/// <remarks>
/// <para>
/// <see cref="DataTableEditMode.Cell"/> keeps the previous behaviour (a double click or Enter opens
/// the column's <see cref="DataTableColumn{TItem}.CellEditor"/>).
/// <see cref="DataTableEditMode.Row"/> adds a trailing actions column with an edit button that
/// replaces the row with a form. <see cref="AllowRowEdit"/> is the shorthand for
/// <c>EditMode="Row"</c>; <see cref="DataTableEditMode.None"/> turns both editors off.
/// </para>
/// <para>
/// The default form renders one text input per visible column. Values are collected in
/// <see cref="DataTableRowEdit{TItem}"/> and converted back to the row type through
/// <see cref="RowUpdateValue"/>. A consumer that edits an immutable record returns the updated
/// record from that function; without it the values are available through
/// <see cref="CurrentRowEdit"/> and the table raises <see cref="RowUpdate"/> with the original
/// item, so a mutable class can be updated in place. A custom <see cref="RowEditTemplate"/> may
/// keep its own model and call <see cref="SaveRowEditAsync(TItem)"/> with the finished item.
/// </para>
/// </remarks>
public partial class DataTable<TItem>
{
    private DataTableRowEdit<TItem>? _rowEdit;
    private string? _rowEditKey;

    /// <summary>
    /// How the table edits rows. <see cref="DataTableEditMode.Cell"/> is the default and keeps the
    /// inline cell editor; <see cref="DataTableEditMode.Row"/> switches on the row form.
    /// </summary>
    [Parameter]
    public DataTableEditMode EditMode { get; set; } = DataTableEditMode.Cell;

    /// <summary>
    /// Shorthand for <c>EditMode="Row"</c>. Ignored when <see cref="EditMode"/> is
    /// <see cref="DataTableEditMode.None"/>.
    /// </summary>
    [Parameter]
    public bool AllowRowEdit { get; set; }

    /// <summary>
    /// Raised when an existing row enters edit mode (the edit button or
    /// <see cref="StartRowEditAsync"/>). The argument is the row item being edited; a create raises
    /// <see cref="RowCreate"/> instead.
    /// </summary>
    [Parameter]
    public EventCallback<TItem> RowEdit { get; set; }

    /// <summary>
    /// Raised when a row edit or a create is saved, with the finished item: the original item after
    /// <see cref="RowUpdateValue"/> applied every value, the item passed to
    /// <see cref="SaveRowEditAsync(TItem)"/>, or the original item when no mapper is configured.
    /// The table never mutates <see cref="Items"/>; the consumer applies the result.
    /// </summary>
    [Parameter]
    public EventCallback<TItem> RowUpdate { get; set; }

    /// <summary>
    /// Raised by <c>AddRowAsync()</c> with a new/default item, before its form opens. Use
    /// <see cref="RowFactory"/> when <typeparamref name="TItem"/> has no parameterless constructor.
    /// </summary>
    [Parameter]
    public EventCallback<TItem> RowCreate { get; set; }

    /// <summary>
    /// Custom row form. When set it replaces the default grid of text inputs; the context is the
    /// row item. Bind the inputs to <see cref="CurrentRowEdit"/> and finish with
    /// <see cref="SaveRowEditAsync(TItem)"/> (or call <see cref="SaveRowEditAsync()"/> to apply the
    /// collected values through <see cref="RowUpdateValue"/>).
    /// </summary>
    [Parameter]
    public RenderFragment<TItem>? RowEditTemplate { get; set; }

    /// <summary>
    /// Converts one collected text value into the row item:
    /// <c>(item, columnId, value) =&gt; updatedItem</c>. It is applied for every visible column, in
    /// render order, when <see cref="SaveRowEditAsync()"/> runs. When omitted the table cannot
    /// change a typed item and raises <see cref="RowUpdate"/> with the unchanged item.
    /// </summary>
    [Parameter]
    public Func<TItem, string, string?, TItem>? RowUpdateValue { get; set; }

    /// <summary>
    /// Creates the item a create form starts from. When omitted the table uses
    /// <c>Activator.CreateInstance&lt;TItem&gt;()</c> and falls back to <c>default</c>, which a
    /// record without a parameterless constructor needs to override.
    /// </summary>
    [Parameter]
    public Func<TItem>? RowFactory { get; set; }

    /// <summary>
    /// The active row-edit session, or <c>null</c> when no form is open. The object is stable for
    /// the lifetime of the form; <see cref="DataTableRowEdit{TItem}.Values"/> reflects the current
    /// inputs.
    /// </summary>
    public DataTableRowEdit<TItem>? CurrentRowEdit => _rowEdit;

    /// <summary>Whether a create form is open (as opposed to editing an existing row).</summary>
    public bool IsAddingRow => _rowEdit is { IsNew: true };

    /// <summary>Whether the table renders row-edit controls at all.</summary>
    private bool CanRowEdit =>
        EditMode != DataTableEditMode.None && (AllowRowEdit || EditMode == DataTableEditMode.Row);

    /// <summary>Whether the current edit session belongs to <paramref name="item"/>.</summary>
    /// <param name="item">The row item to test.</param>
    /// <returns><c>true</c> while the row form of that item is open.</returns>
    public bool IsRowEditing(TItem item) =>
        _rowEdit is { IsNew: false } edit && EqualityComparer<TItem>.Default.Equals(edit.Item, item);

    /// <summary>
    /// Opens the row form for an existing item and raises <see cref="RowEdit"/>. It is a no-op when
    /// row editing is off or the item is not one of the rendered rows.
    /// </summary>
    /// <param name="item">The row to edit; it must be one of <see cref="Items"/>.</param>
    /// <returns>A task that completes after the form is rendered.</returns>
    public async Task StartRowEditAsync(TItem item)
    {
        if (!CanRowEdit)
        {
            return;
        }

        if (FindLeaf(item) is not { } leaf)
        {
            // Only a rendered row can host the form; without it there is no stable key.
            return;
        }

        CancelCellEdit();
        _rowEditOriginalValues.Clear();
        _rowEdit = CreateRowEdit(item, isNew: false, SnapshotRowValues(item));
        _rowEditKey = leaf.Key;
        Invalidate();
        StateHasChanged();
        await RowEdit.InvokeAsync(item);
    }

    /// <summary>
    /// Saves the open row form: applies <see cref="RowUpdateValue"/> for every visible column,
    /// raises <see cref="RowUpdate"/> and closes the form. Values are applied in visible-column
    /// order, so a mapper that recomputes a dependent field sees the earlier columns.
    /// </summary>
    /// <returns>A task that completes after <see cref="RowUpdate"/> ran.</returns>
    public async Task SaveRowEditAsync()
    {
        var edit = _rowEdit;
        if (edit is null)
        {
            return;
        }

        if (edit.EditContext is not null)
        {
            var valid = edit.EditContext.Validate();
            await RowEditValidated.InvokeAsync(valid);
            if (!valid)
            {
                StateHasChanged();
                return;
            }
        }
        else if (UseEditForm)
        {
            await RowEditValidated.InvokeAsync(true);
        }

        await CompleteRowEditAsync(ApplyRowValues(edit));
    }

    /// <summary>
    /// Saves the open form with an item the consumer built itself (the custom
    /// <see cref="RowEditTemplate"/> path) and raises <see cref="RowUpdate"/>.
    /// </summary>
    /// <param name="updatedItem">The finished item.</param>
    /// <returns>A task that completes after <see cref="RowUpdate"/> ran.</returns>
    public async Task SaveRowEditAsync(TItem updatedItem)
    {
        if (_rowEdit is null)
        {
            return;
        }

        await CompleteRowEditAsync(updatedItem);
    }

    /// <summary>Closes the open row form without raising <see cref="RowUpdate"/>.</summary>
    /// <returns>A completed task after the table re-renders.</returns>
    public Task CancelRowEditAsync()
    {
        if (_rowEdit is null)
        {
            return Task.CompletedTask;
        }

        RestoreRowEditValues(_rowEdit);
        _rowEdit = null;
        _rowEditKey = null;
        _rowEditOriginalValues.Clear();
        Invalidate();
        StateHasChanged();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Opens a create form with a new/default item and raises <see cref="RowCreate"/>.
    /// <see cref="RowFactory"/> should be set when <typeparamref name="TItem"/> is a record without a
    /// parameterless constructor; the default item is otherwise <c>default</c>.
    /// </summary>
    /// <returns>A task that completes after the form is rendered.</returns>
    public Task AddRowAsync() => AddRowAsync(CreateRowItem());

    /// <summary>Opens a create form with <paramref name="item"/> and raises <see cref="RowCreate"/>.</summary>
    /// <param name="item">The new row item.</param>
    /// <returns>A task that completes after the form is rendered.</returns>
    public async Task AddRowAsync(TItem item)
    {
        if (!CanRowEdit)
        {
            return;
        }

        CancelCellEdit();
        _rowEditOriginalValues.Clear();
        _rowEdit = CreateRowEdit(item, isNew: true, SnapshotRowValues(item));
        _rowEditKey = null;
        Invalidate();
        StateHasChanged();
        await RowCreate.InvokeAsync(item);
        Invalidate();
    }

    /// <summary>Whether the row is the open edit session.</summary>
    private bool IsEditingRow(DataTableLeaf leaf) =>
        _rowEdit is { IsNew: false } && _rowEditKey is not null &&
        string.Equals(_rowEditKey, leaf.Key, StringComparison.Ordinal);

    /// <summary>
    /// The text shown in a row-form input: the export value, then the sort/search/filter accessor,
    /// because a cell is a render fragment the table cannot read back.
    /// </summary>
    private static string? RowEditText(DataTableColumn<TItem> column, TItem item) =>
        ExportText(AggregateSource(column, item));

    private async Task OnRowEditKeyDownAsync(KeyboardEventArgs args)
    {
        if (string.Equals(args.Key, "Enter", StringComparison.Ordinal))
        {
            await SaveRowEditAsync();
        }
        else if (string.Equals(args.Key, "Escape", StringComparison.Ordinal))
        {
            await CancelRowEditAsync();
        }
    }

    private TItem ApplyRowValues(DataTableRowEdit<TItem> edit)
    {
        var mapper = RowUpdateValue;
        if (mapper is null)
        {
            return edit.Item;
        }

        var item = edit.Item;
        foreach (var column in VisibleColumns)
        {
            item = mapper(item, column.Id, edit.GetValue(column.Id));
        }

        return item;
    }

    private async Task CompleteRowEditAsync(TItem item)
    {
        _rowEdit = null;
        _rowEditKey = null;
        _rowEditOriginalValues.Clear();
        Invalidate();
        StateHasChanged();
        await RowUpdate.InvokeAsync(item);
        Invalidate();
    }

    private TItem CreateRowItem()
    {
        if (RowFactory is { } factory)
        {
            return factory();
        }

        try
        {
            return Activator.CreateInstance<TItem>() ?? default!;
        }
        catch (MissingMethodException)
        {
            return default!;
        }
        catch (NotSupportedException)
        {
            return default!;
        }
    }

    /// <summary>The leaf of an item currently in the rendered view, if any.</summary>
    private DataTableLeaf? FindLeaf(TItem item)
    {
        foreach (var row in View.DisplayRows)
        {
            if (row is DataTableItemRow itemRow &&
                EqualityComparer<TItem>.Default.Equals(itemRow.Leaf.Item, item))
            {
                return itemRow.Leaf;
            }
        }

        foreach (var row in View.PinnedTopRows)
        {
            if (EqualityComparer<TItem>.Default.Equals(row.Leaf.Item, item))
            {
                return row.Leaf;
            }
        }

        foreach (var row in View.PinnedBottomRows)
        {
            if (EqualityComparer<TItem>.Default.Equals(row.Leaf.Item, item))
            {
                return row.Leaf;
            }
        }

        return null;
    }
}
