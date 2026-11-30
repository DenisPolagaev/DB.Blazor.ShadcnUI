namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The visual state of one <see cref="StepperItem"/>.</summary>
public enum StepperItemState
{
    /// <summary>The step has not been reached.</summary>
    Inactive,

    /// <summary>The step is the active one.</summary>
    Active,

    /// <summary>The step was completed (visited earlier, or marked <c>Completed</c>).</summary>
    Completed,

    /// <summary>The step is invalid; the consumer sets <c>Error</c> on the item.</summary>
    Error,
}

/// <summary>Maps <see cref="StepperItemState"/> onto the <c>data-state</c> strings the components render.</summary>
public static class StepperItemStateNames
{
    /// <summary><c>inactive</c>, <c>active</c>, <c>completed</c> or <c>error</c>.</summary>
    public static string ToDataValue(this StepperItemState state) => state switch
    {
        StepperItemState.Active => "active",
        StepperItemState.Completed => "completed",
        StepperItemState.Error => "error",
        _ => "inactive",
    };
}
