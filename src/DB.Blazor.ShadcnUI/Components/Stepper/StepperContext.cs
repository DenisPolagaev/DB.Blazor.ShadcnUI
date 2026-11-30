namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The state shared by a <see cref="Stepper"/> and its <see cref="StepperItem"/> children: the active
/// index, the completed/disabled rules and the keyboard focus request.
/// </summary>
/// <remarks>
/// The context is a thin facade over the root component, so every item sees the same current state
/// after each render without a second copy of it. The root creates it once and cascades it with
/// <c>IsFixed="true"</c>.
/// </remarks>
public sealed class StepperContext
{
    private readonly Stepper _stepper;

    internal StepperContext(Stepper stepper) => _stepper = stepper;

    /// <summary>The active, 0-based step index.</summary>
    public int ActiveIndex => _stepper.ActiveIndex;

    /// <summary>The registered number of steps, or <c>null</c> when the consumer did not set <see cref="Stepper.StepCount"/>.</summary>
    public int? StepCount => _stepper.StepCount;

    /// <summary>The number of steps to expose as <c>aria-setsize</c>.</summary>
    public int EffectiveStepCount => _stepper.EffectiveStepCount;

    /// <summary>Layout direction inherited from the root.</summary>
    public ShadcnOrientation Orientation => _stepper.Orientation;

    /// <summary>True when the root blocks jumping ahead.</summary>
    public bool Linear => _stepper.Linear;

    /// <summary>True when a step can be clicked or activated from the keyboard.</summary>
    public bool Clickable => _stepper.Clickable;

    /// <summary>True when each item renders a separator after itself.</summary>
    public bool ShowSeparator => _stepper.ShowSeparator;

    /// <summary>The status of <paramref name="index"/>.</summary>
    public StepperItemState GetStatus(int index) => _stepper.GetStatus(index);

    /// <summary>True when <paramref name="index"/> counts as completed.</summary>
    public bool IsCompleted(int index) => _stepper.IsCompleted(index);

    /// <summary>True when <paramref name="index"/> may become active.</summary>
    public bool CanActivate(int index) => _stepper.CanActivate(index);

    /// <summary>Makes <paramref name="index"/> active and raises <see cref="Stepper.StepChanged"/>.</summary>
    public Task ActivateAsync(int index) => _stepper.ActivateAsync(index);

    /// <summary>The registered, enabled step indices in render order.</summary>
    public IReadOnlyList<int> GetEnabledIndices() => _stepper.GetEnabledIndices();

    /// <summary>Focuses the trigger of <paramref name="index"/> (best-effort).</summary>
    public Task FocusItemAsync(int index) => _stepper.FocusItemAsync(index);

    /// <summary>Registers an item so the root can skip disabled steps while navigating.</summary>
    internal void Register(int index, bool disabled, Func<ValueTask> focus) =>
        _stepper.RegisterItem(index, disabled, focus);

    /// <summary>Removes an item registration.</summary>
    internal void Unregister(int index) => _stepper.UnregisterItem(index);

    /// <summary>Marks a step completed or not completed (the item's <c>Completed</c> parameter).</summary>
    internal void SetCompleted(int index, bool completed) => _stepper.SetCompleted(index, completed);
}
