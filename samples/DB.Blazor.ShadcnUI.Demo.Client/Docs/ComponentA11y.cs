namespace DB.Blazor.ShadcnUI.Demo.Client.Docs;

/// <summary>
/// The human-facing accessibility notes of a component page: what the parts are (anatomy), which
/// keys the component handles, and the ARIA contract a consumer has to keep when composing it.
/// </summary>
/// <remarks>
/// The data is deliberately small and centralized: the per-component XML docs already describe the
/// parameters, while this table answers the two questions a component page must answer before the
/// API reference: "what do I compose?" and "what happens when I press a key?". The default text is
/// still useful for the display-only families that have no keyboard model of their own.
/// </remarks>
public static class ComponentA11y
{
    /// <summary>One keyboard interaction of a component.</summary>
    /// <param name="Keys">The key or key combination, for example <c>ArrowDown</c>.</param>
    /// <param name="Action">What the component does.</param>
    public sealed record KeyBinding(string Keys, string Action);

    private static readonly IReadOnlyDictionary<string, KeyBinding[]> KeyboardBySlug =
        new Dictionary<string, KeyBinding[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["dialog"] =
            [
                new("Escape", "Closes the panel when CloseOnEscape is on."),
                new("Tab / Shift+Tab", "Cycles focus inside the modal panel."),
            ],
            ["alert-dialog"] =
            [
                new("Escape", "Closes the alert dialog."),
                new("Tab / Shift+Tab", "Keeps focus inside the panel."),
            ],
            ["sheet"] =
            [
                new("Escape", "Closes the sheet."),
                new("Tab / Shift+Tab", "Keeps focus inside the panel."),
            ],
            ["drawer"] =
            [
                new("Escape", "Closes the drawer."),
                new("ArrowDown / ArrowUp", "Moves the focused item when a snap point is active."),
            ],
            ["dropdown-menu"] =
            [
                new("Enter / Space", "Opens the menu or activates the item."),
                new("ArrowDown / ArrowUp", "Moves through the items."),
                new("ArrowRight / ArrowLeft", "Opens or closes a submenu."),
                new("Home / End", "Jumps to the first or last item."),
                new("Escape", "Closes the menu and returns focus to the trigger."),
            ],
            ["context-menu"] =
            [
                new("Shift+F10 / ContextMenu", "Opens the menu at the focused element."),
                new("ArrowDown / ArrowUp", "Moves through the items."),
                new("Escape", "Closes the menu."),
            ],
            ["menubar"] =
            [
                new("ArrowLeft / ArrowRight", "Moves between the top-level menus."),
                new("ArrowDown", "Opens the focused menu."),
                new("Escape", "Closes the open menu."),
            ],
            ["select"] =
            [
                new("ArrowDown / ArrowUp", "Moves the active option (or opens the list)."),
                new("Home / End", "Jumps to the first or last option."),
                new("Typeahead", "Moves to the next option starting with the typed text."),
                new("Enter / Space", "Selects the active option."),
                new("Escape", "Closes the listbox and returns focus to the trigger."),
            ],
            ["combobox"] =
            [
                new("ArrowDown / ArrowUp", "Moves through the filtered options."),
                new("Enter", "Selects the highlighted option."),
                new("Escape", "Closes the popup."),
            ],
            ["command"] =
            [
                new("ArrowDown / ArrowUp", "Moves the highlighted command."),
                new("Home / End", "Jumps to the first or last command."),
                new("Enter", "Runs the highlighted command."),
                new("Escape", "Closes the command palette."),
            ],
            ["tabs"] =
            [
                new("ArrowLeft / ArrowRight", "Moves between tabs (orientation-aware)."),
                new("Home / End", "Selects the first or last tab."),
                new("Enter / Space", "Activates the focused tab."),
            ],
            ["accordion"] =
            [
                new("ArrowUp / ArrowDown", "Moves between the headers."),
                new("Home / End", "Jumps to the first or last header."),
                new("Enter / Space", "Expands or collapses the focused section."),
            ],
            ["calendar"] =
            [
                new("Arrow keys", "Moves the focused day."),
                new("PageUp / PageDown", "Moves to the previous or next month."),
                new("Home / End", "Moves to the first or last day of the week."),
                new("Enter / Space", "Selects the focused day."),
            ],
            ["date-picker"] =
            [
                new("Alt+ArrowDown", "Opens the calendar."),
                new("Enter", "Commits the typed date."),
                new("Escape", "Reverts the draft and closes the popover."),
            ],
            ["time-picker"] =
            [
                new("Alt+ArrowDown", "Opens the time columns."),
                new("ArrowUp / ArrowDown", "Steps the focused column."),
                new("Enter", "Commits the value."),
            ],
            ["slider"] =
            [
                new("ArrowLeft / ArrowRight", "Changes the value by one step."),
                new("PageUp / PageDown", "Changes the value by a larger step."),
                new("Home / End", "Moves to the minimum or maximum."),
            ],
            ["tooltip"] =
            [
                new("Escape", "Closes the tooltip."),
                new("Tab", "Moves focus and closes the tooltip."),
            ],
            ["carousel"] =
            [
                new("ArrowLeft / ArrowRight", "Moves to the previous or next slide."),
                new("Home / End", "Moves to the first or last slide."),
            ],
            ["tree"] =
            [
                new("ArrowUp / ArrowDown", "Moves the focused row."),
                new("ArrowRight / ArrowLeft", "Expands or collapses the focused row."),
                new("Home / End", "Jumps to the first or last row."),
            ],
            ["cascader"] =
            [
                new("ArrowUp / ArrowDown", "Moves through the options."),
                new("ArrowRight", "Opens the next column."),
                new("ArrowLeft", "Returns to the previous column."),
                new("Escape", "Closes the popup."),
            ],
            ["spreadsheet"] =
            [
                new("Arrow keys", "Moves the active cell."),
                new("Enter / F2", "Starts editing the active cell."),
                new("Escape", "Cancels the edit."),
            ],
            ["data-table"] =
            [
                new("Space", "Toggles the selected row."),
                new("Enter", "Activates the row action or opens the detail row."),
                new("Tab", "Moves through the header controls and row actions."),
            ],
        };

    private static readonly IReadOnlyDictionary<string, string> NotesBySlug =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["dialog"] =
                "The panel renders role=\"dialog\" aria-modal=\"true\" and is named by its title (or AriaLabel) and described by its description. A modal without a title has no accessible name, so pass a title or <code>AriaLabel</code>.",
            ["alert-dialog"] =
                "Use it only for a decision that interrupts the task; the content is role=\"alertdialog\" and focus is trapped until the consumer closes it.",
            ["sheet"] =
                "The sheet is a modal dialog docked to an edge; keep the title in the DOM so the panel keeps its accessible name.",
            ["drawer"] =
                "The drawer exposes role=\"dialog\" and a swipe handle; the handle is decorative, the close button and Escape are the keyboard path.",
            ["select"] =
                "The trigger is a combobox and the panel is a listbox. The trigger takes its name from AriaLabel or the placeholder; every option is an aria-selected option and the listbox reports aria-setsize/aria-posinset, including when virtualized.",
            ["combobox"] =
                "The input owns the combobox role and the popup is the listbox. Filtering keeps the input value and the highlighted option in sync; give the input a label or AriaLabel.",
            ["data-table"] =
                "The wrapper is a labelled table region; the header checkbox is tri-state and every row action must have a name. Column resize handles are separators with aria-valuenow/min/max.",
            ["chart"] =
                "The SVG is role=\"img\" with a derived or explicit name, plus an optional <code>ChartDataTable</code> for the same numbers as a table. The focusable bands announce the category and its values.",
            ["spreadsheet"] =
                "The grid is role=\"grid\" with row/column counts and aria-readonly; cells keep their row/column index and the active cell is the single tab stop.",
            ["ai"] =
                "Streaming parts render data-status and aria-busy; a tool call keeps its input/output/error in the same card and the message actions have localized names.",
            ["calendar"] =
                "The day grid is a grid with a roving tabindex; the month/year captions are buttons and the selected day keeps aria-selected.",
            ["form"] =
                "Field wires the label, description and error ids automatically; a control inside a Field must not repeat its Id unless it deliberately overrides the context.",
            ["field"] =
                "Field wires the label, description and error ids automatically; a control inside a Field must not repeat its Id unless it deliberately overrides the context.",
            ["tooltip"] =
                "The trigger references the tooltip content only while it is open; the content itself has role=\"tooltip\".",
        };

    /// <summary>The keyboard interactions of <paramref name="slug"/>; empty for display-only families.</summary>
    /// <param name="slug">The component slug of the docs page.</param>
    /// <returns>The key bindings in reading order.</returns>
    public static IReadOnlyList<KeyBinding> Keyboard(string? slug) =>
        slug is not null && KeyboardBySlug.TryGetValue(slug, out var bindings) ? bindings : [];

    /// <summary>The accessibility note of <paramref name="slug"/>, or the generic contract.</summary>
    /// <param name="slug">The component slug of the docs page.</param>
    /// <returns>HTML markup for the note.</returns>
    public static string Accessibility(string? slug) =>
        slug is not null && NotesBySlug.TryGetValue(slug, out var note)
            ? note
            : "The component renders its native element and role, keeps a visible focus ring, and forwards <code>Class</code>, <code>Style</code> and unmatched <code>aria-*</code>/<code>data-*</code> attributes to its root. Pass <code>AriaLabel</code> when the visible content does not name the control.";

    /// <summary>
    /// The parts of the component family, root first. Used as the "Anatomy" list on the docs page.
    /// </summary>
    /// <param name="types">The resolved family; the root is the first item.</param>
    /// <returns>The type names in composition order.</returns>
    public static IReadOnlyList<string> Anatomy(IReadOnlyList<Type> types) =>
        types.Select(type => type.Name).ToArray();
}
