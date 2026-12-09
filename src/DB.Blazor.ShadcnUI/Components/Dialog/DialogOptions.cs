namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The edge a dialog is anchored to. <see cref="Center"/> is the classic floating dialog; the other
/// values dock the panel to that edge of the viewport, like a <see cref="Sheet"/>.
/// </summary>
public enum DialogSide
{
    /// <summary>Centered floating dialog (the default).</summary>
    Center,

    /// <summary>Docked to the left edge.</summary>
    Start,

    /// <summary>Docked to the right edge.</summary>
    End,

    /// <summary>Docked to the top edge.</summary>
    Top,

    /// <summary>Docked to the bottom edge.</summary>
    Bottom,
}

/// <summary>
/// Presentation options of a dialog opened through <see cref="IShadcnDialogService"/>: the values
/// that end up on the <see cref="ResponsiveDialog"/> host.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Title"/> and <see cref="Description"/> render the matching header of the active tree;
/// <see cref="Breakpoint"/> selects the drawer below that viewport width; <see cref="Class"/> is the
/// panel class list, merged exactly like the component's own <c>Class</c> parameter.
/// </para>
/// <para>
/// <see cref="Width"/>, <see cref="Height"/>, <see cref="MinWidth"/> and <see cref="MinHeight"/> are
/// CSS lengths (<c>480px</c>, <c>40rem</c>, <c>70vh</c>) applied as an inline style to the panel, so
/// they win over the preset/theme width. <see cref="Side"/> docks the desktop panel to an edge; below
/// <see cref="Breakpoint"/> the same choice becomes the drawer direction. Dragging and resizing are
/// implemented by <c>dp-dialog.js</c>, clamp to the viewport and keep the final rectangle; the module
/// also focuses the first element and handles Escape for a non-modal panel. Both gestures are
/// pointer-only: keyboard resizing is not built in, so a consumer can pair them with explicit size
/// controls when keyboard access is required.
/// </para>
/// </remarks>
public sealed record DialogOptions
{
    /// <summary>Optional heading rendered above the dialog body.</summary>
    public string? Title { get; init; }

    /// <summary>Optional supporting text rendered under the heading.</summary>
    public string? Description { get; init; }

    /// <summary>Width in pixels below which the drawer replaces the dialog; 768 by default.</summary>
    public int Breakpoint { get; init; } = 768;

    /// <summary>Optional class list applied to the active panel.</summary>
    public string? Class { get; init; }

    /// <summary>Optional class list applied to the overlay/host wrapper instead of the panel.</summary>
    public string? WrapperClass { get; init; }

    /// <summary>Optional inline style applied to the panel together with the computed size declarations.</summary>
    public string? Style { get; init; }

    /// <summary>Panel width as a CSS length (for example <c>480px</c>); <see langword="null"/> keeps the preset width.</summary>
    public string? Width { get; init; }

    /// <summary>Panel height as a CSS length (for example <c>70vh</c>); <see langword="null"/> keeps the content height.</summary>
    public string? Height { get; init; }

    /// <summary>Optional minimum panel width as a CSS length.</summary>
    public string? MinWidth { get; init; }

    /// <summary>Optional minimum panel height as a CSS length.</summary>
    public string? MinHeight { get; init; }

    /// <summary>
    /// Edge the desktop panel is docked to; <see cref="DialogSide.Center"/> by default. Below
    /// <see cref="Breakpoint"/> the drawer slides from the matching edge.
    /// </summary>
    public DialogSide Side { get; init; }

    /// <summary>Allows dragging the panel by its header strip; <see langword="false"/> by default.</summary>
    public bool Draggable { get; init; }

    /// <summary>Renders the resize handles and allows resizing the panel; <see langword="false"/> by default.</summary>
    public bool Resizable { get; init; }

    /// <summary>
    /// Focuses the first focusable element of the panel after opening, falling back to the panel
    /// itself; <see langword="true"/> by default.
    /// </summary>
    public bool AutoFocusFirstElement { get; init; } = true;

    /// <summary>Closes the dialog when the overlay is clicked; <see langword="true"/> by default.</summary>
    public bool CloseOnOverlayClick { get; init; } = true;

    /// <summary>Closes the dialog on Escape; <see langword="true"/> by default.</summary>
    public bool CloseOnEscape { get; init; } = true;

    /// <summary>Renders the built-in close button; <see langword="true"/> by default.</summary>
    public bool ShowCloseButton { get; init; } = true;

    /// <summary>
    /// Applies the modal behaviour (focus trap, scroll lock, Escape); <see langword="true"/> by
    /// default. A non-modal panel keeps the overlay and the close flags but does not lock the page.
    /// </summary>
    public bool Modal { get; init; } = true;

    /// <summary>Inline <c>z-index</c> of the overlay and panel; 50 by default.</summary>
    public int ZIndex { get; init; } = 50;

    /// <summary>Returns focus to the opener when the dialog closes; <see langword="true"/> by default.</summary>
    public bool RestoreFocus { get; init; } = true;

    /// <summary>Keeps Tab inside the panel while it is open; <see langword="true"/> by default.</summary>
    public bool TrapFocus { get; init; } = true;

    /// <summary>Accessible name of the panel; replaces the generated title reference when set.</summary>
    public string? AriaLabel { get; init; }

    /// <summary>Text direction of the panel: <c>ltr</c>, <c>rtl</c> or <see langword="null"/>.</summary>
    public string? Dir { get; init; }

    /// <summary>
    /// Moves the panel (with its overlay) into the container resolved from <see cref="Container"/>
    /// after it renders, instead of leaving it in the component tree; <see langword="false"/> by
    /// default, which keeps the in-place markup. Opt-in: see the portal remarks on
    /// <see cref="DialogContent"/>.
    /// </summary>
    public bool Portal { get; init; }

    /// <summary>
    /// CSS selector of the portal target; <see langword="null"/> (the default) uses
    /// <c>document.body</c>. Ignored unless <see cref="Portal"/> is <see langword="true"/>.
    /// </summary>
    public string? Container { get; init; }
}

/// <summary>The panel rectangle reported by the drag/resize module.</summary>
public readonly record struct DialogBounds
{
    /// <summary>Creates a bounds value.</summary>
    /// <param name="x">Left edge in viewport pixels.</param>
    /// <param name="y">Top edge in viewport pixels.</param>
    /// <param name="width">Panel width in pixels.</param>
    /// <param name="height">Panel height in pixels.</param>
    public DialogBounds(double x, double y, double width, double height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    /// <summary>Left edge in viewport pixels.</summary>
    public double X { get; }

    /// <summary>Top edge in viewport pixels.</summary>
    public double Y { get; }

    /// <summary>Panel width in pixels.</summary>
    public double Width { get; }

    /// <summary>Panel height in pixels.</summary>
    public double Height { get; }
}
