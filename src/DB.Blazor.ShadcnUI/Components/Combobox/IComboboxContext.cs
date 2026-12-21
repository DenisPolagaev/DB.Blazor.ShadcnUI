using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The non-generic surface of <see cref="Combobox{TItem}"/> used by the shell parts. The
/// value-bearing items (<c>ComboboxItem&lt;TItem&gt;</c>, <c>ComboboxChip&lt;TItem&gt;</c>) consume
/// the typed root directly.
/// </summary>
public interface IComboboxContext
{
    /// <summary>Raised when the value or the visible item set changes.</summary>
    event Action? Changed;

    /// <summary>True when the panel is open.</summary>
    bool IsOpen { get; }

    /// <summary>True while the panel is rendered (open or playing its exit animation).</summary>
    bool IsVisible { get; }

    /// <summary>Disables the input and every item.</summary>
    bool Disabled { get; }

    /// <summary>Allows selecting several values (chips).</summary>
    bool Multiple { get; }

    /// <summary>True when the select-all row is rendered for a multiple combobox.</summary>
    bool ShowSelectAll => false;

    /// <summary>True when every currently loaded/filtered option is selected.</summary>
    bool IsAllSelected => false;

    /// <summary>True when no registered item matches the current query.</summary>
    bool IsEmpty { get; }

    /// <summary>True while a server-side <c>ItemsProvider</c> request is in flight.</summary>
    bool IsLoading { get; }

    /// <summary>True when the bound field has validation messages (drives <c>aria-invalid</c>).</summary>
    bool IsInvalid { get; }

    /// <summary>
    /// True when the combobox is invalid — the bound field has validation messages, or the
    /// enclosing <c>Field</c> is invalid. The value the input writes to <c>aria-invalid</c> and
    /// <c>data-invalid</c>.
    /// </summary>
    bool EffectiveInvalid => IsInvalid;

    /// <summary>
    /// The ids the enclosing <c>Field</c> registered for its description and error, or
    /// <c>null</c> when the combobox is standalone or the field has neither part — the value the
    /// input writes to <c>aria-describedby</c>.
    /// </summary>
    string? DescribedBy => null;

    /// <summary>
    /// The id of the input that receives focus: an explicit <c>Id</c> or the enclosing
    /// <c>Field</c>'s control id, or <c>null</c> when neither is set — the positioned wrapper keeps
    /// the generated <see cref="TriggerId"/>, so the input never duplicates it.
    /// </summary>
    string? ControlId => null;

    /// <summary>Optional CSS selector of an explicit anchor element.</summary>
    string? AnchorSelector => null;

    /// <summary>Optional text direction of the panel (<c>ltr</c>/<c>rtl</c>).</summary>
    string? Dir => null;

    /// <summary>True when the root opted into portalling its panel.</summary>
    bool ShouldPortal => false;

    /// <summary>The portal target selector, or <c>null</c> for <c>document.body</c>.</summary>
    string? Container => null;

    /// <summary>The id of the trigger element.</summary>
    string TriggerId { get; }

    /// <summary>The id of the panel.</summary>
    string ContentId { get; }

    /// <summary>The text shown by the input.</summary>
    string? InputText { get; }

    /// <summary>The current search text.</summary>
    string? SearchValue { get; }

    /// <summary>True when new values may be created from the typed text.</summary>
    bool CanCreate { get; }

    /// <summary>True when the create option is rendered in the empty state.</summary>
    bool IsCreateVisible { get; }

    /// <summary>The text of the create option.</summary>
    string CreateText { get; }

    /// <summary>Generated item list when the root has <c>Items</c>; <c>null</c> for manual children.</summary>
    RenderFragment? ItemsContent { get; }

    /// <summary>True when the text contains one of the configured delimiters.</summary>
    bool ContainsDelimiter(string? text);

    /// <summary>Updates the search text and filters the list.</summary>
    Task SetInputValueAsync(string? value);

    /// <summary>Opens the list from a focus event.</summary>
    Task OpenFromFocusAsync();

    /// <summary>Opens the list from the input.</summary>
    Task OpenFromInputAsync(bool highlightFirst = false);

    /// <summary>Opens or closes the panel.</summary>
    Task ToggleAsync();

    /// <summary>Notifies the shell parts after an open/close that bypassed their own path.</summary>
    void NotifyChanged()
    {
    }

    /// <summary>Moves the keyboard highlight.</summary>
    Task MoveHighlightAsync(int delta);

    /// <summary>Handles Enter in the input.</summary>
    Task SubmitInputAsync();

    /// <summary>Selects the highlighted item.</summary>
    Task SelectHighlightedAsync();

    /// <summary>Highlights the first/last matching enabled item.</summary>
    Task MoveHighlightToEdgeAsync(bool last);

    /// <summary>Removes the last selected value.</summary>
    Task RemoveLastValueAsync();

    /// <summary>Closes the list (Escape/Tab).</summary>
    Task DismissAsync();

    /// <summary>Clears the selection and the search text.</summary>
    Task ClearAsync();

    /// <summary>Toggles every currently loaded/filtered option.</summary>
    Task ToggleSelectAllAsync() => Task.CompletedTask;

    /// <summary>Adds pasted text split by the delimiters.</summary>
    Task<bool> AddPastedTextAsync(string? text);

    /// <summary>Creates a value from the current input text.</summary>
    Task<bool> CreateFromInputAsync();

    /// <summary>Closes the panel.</summary>
    Task CloseAsync();
}
