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
}
