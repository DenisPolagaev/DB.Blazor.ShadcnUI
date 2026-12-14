using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A compact action bar for a row selection: the selected-row count, the content the consumer wants
/// next to it and a clear button. <see cref="DataTable{TItem}"/> renders it above its toolbar while
/// rows are selected; standalone it is fully controlled through <see cref="SelectedCount"/> and
/// <see cref="OnClear"/>.
/// </summary>
/// <remarks>
/// The count is the only live region (<c>role="status"</c> + <c>aria-live="polite"</c>), so every
/// selection change is announced once. <see cref="ChildContent"/> replaces the default localized
/// "{0} selected" label and receives the same count, which keeps a custom bar in sync without
/// re-reading the table state.
/// </remarks>
public partial class DataTableSelectionBar : ShadcnComponent
{
    private string? Classes =>
        MergeClass("flex flex-wrap items-center gap-2 rounded-md border bg-muted/50 px-3 py-2 text-sm");

    /// <summary>The number of selected rows, rendered by the default label and passed to <see cref="ChildContent"/>.</summary>
    [Parameter]
    public int SelectedCount { get; set; }

    /// <summary>
    /// Custom content next to the count, for example a "Delete" or "Export" button. It receives the
    /// selected-row count; when omitted the bar renders the localized "{0} selected" text.
    /// </summary>
    [Parameter]
    public RenderFragment<int>? ChildContent { get; set; }

    /// <summary>Raised when the clear button is pressed. The bar hides itself only when the owner clears the selection.</summary>
    [Parameter]
    public EventCallback OnClear { get; set; }

    /// <summary>Label of the clear button. Defaults to the localized "Clear".</summary>
    [Parameter]
    public string? ClearLabel { get; set; }
}
