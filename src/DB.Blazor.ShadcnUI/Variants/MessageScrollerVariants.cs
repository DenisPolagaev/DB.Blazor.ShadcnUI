namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Which transcript edge a <c>MessageScrollerButton</c> scrolls toward.</summary>
public enum MessageScrollerDirection
{
    /// <summary><c>start</c>: scroll to the first row.</summary>
    Start,

    /// <summary><c>end</c>: scroll to the latest message.</summary>
    End,
}

/// <summary>Where a transcript opens on the first non-empty render.</summary>
public enum MessageScrollerDefaultScrollPosition
{
    /// <summary><c>start</c>: the oldest message.</summary>
    Start,

    /// <summary><c>end</c>: the absolute latest message.</summary>
    End,

    /// <summary><c>last-anchor</c>: the last <c>scrollAnchor</c> row, or the end when it fits.</summary>
    LastAnchor,
}

/// <summary>
/// Viewport alignment for <c>ScrollToMessageAsync</c> and the programmatic jumps: the primitive's
/// <c>MessageScrollerScrollAlign</c>.
/// </summary>
public enum MessageScrollerScrollAlign
{
    /// <summary><c>start</c> (the primitive's default): the row's top meets the reading line.</summary>
    Start,

    /// <summary><c>center</c>: the row is centred in the viewport.</summary>
    Center,

    /// <summary><c>end</c>: the row's bottom meets the viewport's bottom.</summary>
    End,

    /// <summary><c>nearest</c>: no move when the row is already fully visible.</summary>
    Nearest,
}

/// <summary>The native <c>ScrollBehavior</c> a programmatic jump uses.</summary>
public enum MessageScrollerScrollBehavior
{
    /// <summary><c>auto</c>: an instant jump.</summary>
    Auto,

    /// <summary><c>smooth</c> (the primitive's default): the platform animates the move.</summary>
    Smooth,
}

/// <summary>
/// Options for <see cref="MessageScroller.ScrollToMessageAsync"/>, <see cref="MessageScroller.ScrollToEndAsync"/>
/// and <see cref="MessageScroller.ScrollToStartAsync"/>: the primitive's
/// <c>MessageScrollerScrollOptions</c>.
/// </summary>
/// <param name="Align">Viewport edge (or centre) to align the target to, <c>start</c> by default.</param>
/// <param name="Behavior">Native scroll behavior, smooth by default.</param>
/// <param name="ScrollMargin">
/// Margin on the aligned edge in pixels; <c>null</c> uses the provider/frame <c>ScrollMargin</c>.
/// </param>
public sealed record MessageScrollerScrollOptions(
    MessageScrollerScrollAlign Align = MessageScrollerScrollAlign.Start,
    MessageScrollerScrollBehavior Behavior = MessageScrollerScrollBehavior.Smooth,
    double? ScrollMargin = null);

/// <summary>
/// The snapshot published by <c>useMessageScrollerVisibility</c>: the anchor turn the reader is in
/// and the <c>MessageId</c>s intersecting the viewport, in document order.
/// </summary>
/// <param name="CurrentAnchorId">
/// The last anchor to have reached the reading line, or <c>null</c> when none has. Stays set after
/// the anchor scrolls above the viewport.
/// </param>
/// <param name="VisibleMessageIds">The <c>MessageId</c> values currently visible.</param>
public sealed record MessageScrollerVisibility(
    string? CurrentAnchorId,
    IReadOnlyList<string> VisibleMessageIds)
{
    /// <summary>The initial snapshot: nothing tracked, no current anchor.</summary>
    public static MessageScrollerVisibility Empty { get; } = new(null, []);
}

/// <summary>Maps the Message Scroller enums onto the exact strings shadcn/ui renders into <c>data-*</c> attributes.</summary>
public static class MessageScrollerNames
{
    /// <summary><c>MessageScrollerDirection</c> → <c>data-direction</c>.</summary>
    public static string ToDataValue(this MessageScrollerDirection value) =>
        value == MessageScrollerDirection.Start ? "start" : "end";

    /// <summary><c>MessageScrollerDefaultScrollPosition</c> → the value handed to the JS module.</summary>
    public static string ToDataValue(this MessageScrollerDefaultScrollPosition value) => value switch
    {
        MessageScrollerDefaultScrollPosition.Start => "start",
        MessageScrollerDefaultScrollPosition.LastAnchor => "last-anchor",
        _ => "end",
    };

    /// <summary><c>MessageScrollerScrollAlign</c> → the primitive's <c>align</c> value.</summary>
    public static string ToDataValue(this MessageScrollerScrollAlign value) => value switch
    {
        MessageScrollerScrollAlign.Center => "center",
        MessageScrollerScrollAlign.End => "end",
        MessageScrollerScrollAlign.Nearest => "nearest",
        _ => "start",
    };

    /// <summary><c>MessageScrollerScrollBehavior</c> → the native <c>behavior</c> value.</summary>
    public static string ToDataValue(this MessageScrollerScrollBehavior value) =>
        value == MessageScrollerScrollBehavior.Auto ? "auto" : "smooth";
}
