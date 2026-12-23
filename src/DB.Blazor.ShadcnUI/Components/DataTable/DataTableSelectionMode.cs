using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// How a <see cref="DataTable{TItem}"/> lets the user select rows.
/// </summary>
/// <remarks>
/// Selection still requires <c>DataTable.RowId</c> to identify a row and can be disabled entirely
/// with <c>DataTable.Selectable</c>. The default is <see cref="CheckBox"/>, the behaviour the table
/// had before the mode existed.
/// </remarks>
public enum DataTableSelectionMode
{
    /// <summary>No row selection: no checkbox column and row clicks do not change the selection.</summary>
    None,

    /// <summary>
    /// A row click selects exactly one row, replacing the previous selection. No checkbox column is
    /// rendered.
    /// </summary>
    Single,

    /// <summary>
    /// A row click toggles the row in the selection; a shift-click selects the range from the last
    /// clicked row to this one. No checkbox column is rendered.
    /// </summary>
    Multiple,

    /// <summary>
    /// The leading checkbox column and its select-all header checkbox. The header selects or clears
    /// the rows of the current page (the shadcn tasks table's <c>toggleAllPageRowsSelected</c>), and
    /// a shift-click selects a range. Row clicks do not change the selection.
    /// </summary>
    CheckBox,
}

/// <summary>
/// The payload of <c>DataTable.CellClick</c> and <c>DataTable.CellContextMenu</c>: the row item,
/// the column definition and the originating mouse event.
/// </summary>
/// <param name="Item">The item of the row the cell belongs to.</param>
/// <param name="Column">The column definition of the clicked cell.</param>
/// <param name="Mouse">The mouse event that raised the callback.</param>
public sealed record DataTableCellEventArgs<TItem>(
    TItem Item,
    DataTableColumn<TItem> Column,
    MouseEventArgs Mouse);
