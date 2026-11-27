namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>TraceLine</c> <c>status</c> prop.</summary>
public enum TraceStatus
{
    /// <summary><c>running</c></summary>
    Running,
    /// <summary><c>error</c></summary>
    Error,
    /// <summary><c>pending</c></summary>
    Pending,
}

/// <summary>Maps the Trace enums onto the exact strings shadcn/ui renders into <c>data-*</c> attributes.</summary>
public static class TraceNames
{
    /// <summary><c>TraceStatus</c> → <c>data-status</c>.</summary>
    public static string ToDataValue(this TraceStatus value) => value switch
    {
        TraceStatus.Error => "error",
        TraceStatus.Pending => "pending",
        _ => "running",
    };
}
