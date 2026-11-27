namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>Message</c> <c>align</c> prop.</summary>
public enum MessageAlign
{
    /// <summary><c>start</c></summary>
    Start,
    /// <summary><c>end</c></summary>
    End,
}

/// <summary>Maps the Message enums onto the exact strings shadcn/ui renders into <c>data-*</c> attributes.</summary>
public static class MessageNames
{
    /// <summary><c>MessageAlign</c> → <c>data-align</c>.</summary>
    public static string ToDataValue(this MessageAlign value) => value == MessageAlign.End ? "end" : "start";
}
