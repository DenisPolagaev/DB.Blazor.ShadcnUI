namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One item of a programmatic context menu. A <see cref="Label"/> entry renders as a menu item; a
/// separator entry has <see cref="IsSeparator"/> set and ignores the other values.
/// </summary>
/// <param name="Label">The item text; ignored by a separator.</param>
public sealed record ContextMenuEntry(string Label)
{
    /// <summary>Runs when the item is chosen; the menu closes afterwards.</summary>
    public Func<Task>? OnClick { get; init; }

    /// <summary>Disables the item and ignores clicks.</summary>
    public bool Disabled { get; init; }

    /// <summary>Renders a separator instead of an item; <see cref="Label"/> is ignored.</summary>
    public bool IsSeparator { get; init; }

    /// <summary>Optional keyboard shortcut shown at the end of the item.</summary>
    public string? Shortcut { get; init; }

    /// <summary>Renders the item in the destructive colour.</summary>
    public bool Destructive { get; init; }

    /// <summary>Creates a separator entry.</summary>
    public static ContextMenuEntry Separator() => new(string.Empty) { IsSeparator = true };
}

/// <summary>One programmatic context menu the <see cref="ContextMenuHost"/> renders.</summary>
/// <param name="X">Left coordinate of the panel in viewport pixels.</param>
/// <param name="Y">Top coordinate of the panel in viewport pixels.</param>
/// <param name="Items">The menu items, in render order.</param>
/// <param name="AriaLabel">Optional accessible name of the menu panel.</param>
public sealed record ContextMenuRequest(double X, double Y, IReadOnlyList<ContextMenuEntry> Items, string? AriaLabel = null);

/// <summary>
/// Opens a context menu from code at explicit viewport coordinates. Register it scoped with
/// <c>AddShadcnContextMenus()</c> and render <see cref="ContextMenuHost"/> once in the layout.
/// </summary>
/// <remarks>
/// Additive and opt-in: the declarative <see cref="ContextMenu"/> composition is unchanged, and
/// this service is only visible when the host is rendered. A single current request is kept, so
/// showing another menu replaces the first.
/// </remarks>
public sealed class ContextMenuService
{
    /// <summary>Raised when the current request changes.</summary>
    public event Action? Changed;

    /// <summary>The menu currently shown, or <see langword="null"/>.</summary>
    public ContextMenuRequest? Current { get; private set; }

    /// <summary>Shows a menu at <paramref name="x"/>, <paramref name="y"/>.</summary>
    /// <param name="x">Left coordinate in viewport pixels.</param>
    /// <param name="y">Top coordinate in viewport pixels.</param>
    /// <param name="items">The menu items, in render order.</param>
    /// <param name="ariaLabel">Optional accessible name of the menu panel.</param>
    public Task ShowAsync(double x, double y, IEnumerable<ContextMenuEntry> items, string? ariaLabel = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        var list = items as IReadOnlyList<ContextMenuEntry> ?? items.ToArray();
        if (list.Count == 0)
        {
            throw new ArgumentException("A context menu needs at least one entry.", nameof(items));
        }

        Current = new ContextMenuRequest(x, y, list, ariaLabel);
        Notify();
        return Task.CompletedTask;
    }

    /// <summary>Shows a menu at <paramref name="x"/>, <paramref name="y"/>.</summary>
    /// <param name="x">Left coordinate in viewport pixels.</param>
    /// <param name="y">Top coordinate in viewport pixels.</param>
    /// <param name="items">The menu items, in render order.</param>
    public Task ShowAsync(double x, double y, params ContextMenuEntry[] items) =>
        ShowAsync(x, y, (IEnumerable<ContextMenuEntry>)items);

    /// <summary>Hides the current menu.</summary>
    public Task HideAsync()
    {
        if (Current is null)
        {
            return Task.CompletedTask;
        }

        Current = null;
        Notify();
        return Task.CompletedTask;
    }

    /// <summary>Hides every programmatic context menu (there is at most one, but this makes the intent explicit).</summary>
    public Task HideAllAsync() => HideAsync();

    private void Notify() => Changed?.Invoke();
}
