using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One step of a <see cref="Stepper"/>: a trigger with an indicator (number or check), an optional
/// title/description and a separator after the item.
/// </summary>
/// <remarks>
/// The item registers itself with <see cref="StepperContext"/> so the root can skip disabled steps
/// while moving focus, and it reads its status from the root instead of keeping a second copy. Its
/// own <see cref="Error"/> and <see cref="Completed"/> parameters win over the derived state.
/// </remarks>
public partial class StepperItem : ShadcnComponent, IDisposable
{
    private ElementReference _button;
    private int? _registeredIndex;
    private int? _keyboardActivatedIndex;
    private long _keyboardActivationTick;

    /// <summary>The stepper this item belongs to.</summary>
    [CascadingParameter]
    private StepperContext? Context { get; set; }

    /// <summary>
    /// The root's active index as a cascading value. Reading it here subscribes the item to the
    /// notification the root emits when the step changes; the shared context object itself is fixed,
    /// so without this subscriber the remaining items would keep their previous <c>data-state</c>.
    /// </summary>
    [CascadingParameter(Name = "StepperActiveIndex")]
    private int CascadedActiveIndex { get; set; }

    /// <summary>The 0-based step index (used when <see cref="Value"/> is not set).</summary>
    [Parameter]
    public int Index { get; set; }

    /// <summary>An alternative name for <see cref="Index"/>, matching the string-value steppers.</summary>
    [Parameter]
    public int? Value { get; set; }

    /// <summary>The step title.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>A line under the title.</summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>Shows an “(Optional)” hint after the title.</summary>
    [Parameter]
    public bool Optional { get; set; }

    /// <summary>Forces the step into the completed state.</summary>
    [Parameter]
    public bool Completed { get; set; }

    /// <summary>Forces the step into the error state.</summary>
    [Parameter]
    public bool Error { get; set; }

    /// <summary>Disables the trigger and excludes the step from keyboard navigation.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Custom content rendered inside the trigger, after the title/description.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Optional accessible name of the step trigger. When <c>null</c> (the default) the trigger is
    /// named by its title/description content; set it when the visible title is not descriptive
    /// enough, for example to include the step number.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The effective 0-based index (<see cref="Value"/> or <see cref="Index"/>).</summary>
    public int EffectiveIndex => Value ?? Index;

    /// <summary>The visual state, with the item's <see cref="Error"/> and <see cref="Completed"/> taking precedence.</summary>
    public StepperItemState Status => Error
        ? StepperItemState.Error
        : Completed
            ? StepperItemState.Completed
            : Context?.GetStatus(EffectiveIndex) ?? StepperItemState.Inactive;

    /// <summary>True when this is the active step.</summary>
    public bool IsActive => Status == StepperItemState.Active;

    /// <summary>True when the root's active index points at this item, even when it is in the error state.</summary>
    public bool IsCurrent => Context is not null && CascadedActiveIndex == EffectiveIndex;

    /// <summary>True when the trigger is disabled.</summary>
    public bool IsDisabled => Disabled;

    private bool IsLast =>
        Context is not null &&
        Context.StepCount is int count &&
        count > 0 &&
        EffectiveIndex >= count - 1;

    private string StateValue => Status.ToDataValue();

    private string SeparatorStateValue =>
        Status == StepperItemState.Completed ? "completed" : "inactive";

    private string OrientationValue =>
        (Context?.Orientation ?? ShadcnOrientation.Horizontal).ToDataValue();

    private string? SetSizeText =>
        Context?.StepCount is int count ? count.ToString(CultureInfo.InvariantCulture) : null;

    private bool ShowSeparator => Context?.ShowSeparator ?? true;

    private string? Classes => MergeClass(
        "cn-stepper-item group/step flex min-w-0 gap-2 data-[orientation=horizontal]:flex-1 data-[orientation=horizontal]:items-center data-[orientation=vertical]:flex-col data-[orientation=vertical]:items-start");

    private static string TriggerClasses =>
        "cn-stepper-trigger inline-flex items-center gap-2 rounded-full outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:pointer-events-none disabled:opacity-60";

    private static string IndicatorClasses =>
        "cn-stepper-indicator relative flex size-6 shrink-0 items-center justify-center rounded-full bg-accent text-xs text-accent-foreground data-[state=active]:bg-primary data-[state=active]:text-primary-foreground data-[state=completed]:bg-primary data-[state=completed]:text-primary-foreground data-[state=error]:bg-destructive data-[state=error]:text-white";

    private static string SeparatorClasses =>
        "cn-stepper-separator shrink-0 bg-border data-[orientation=horizontal]:h-px data-[orientation=horizontal]:flex-1 data-[orientation=vertical]:ms-3 data-[orientation=vertical]:h-6 data-[orientation=vertical]:w-px";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Context is null)
        {
            return;
        }

        if (_registeredIndex is int previous && previous != EffectiveIndex)
        {
            Context.Unregister(previous);
        }

        _registeredIndex = EffectiveIndex;
        Context.Register(EffectiveIndex, Disabled, FocusAsync);
        Context.SetCompleted(EffectiveIndex, Completed);
    }

    private async Task HandleClickAsync()
    {
        if (Context is null || IsDisabled || !Context.Clickable)
        {
            return;
        }

        // A native button fires `click` after Enter/Space; the keydown handler already activated the
        // step, so this click must not raise a second change.
        if (Environment.TickCount64 - _keyboardActivationTick < 300 &&
            _keyboardActivatedIndex == EffectiveIndex)
        {
            _keyboardActivatedIndex = null;
            _keyboardActivationTick = 0;
            return;
        }

        await Context.ActivateAsync(EffectiveIndex);
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Context is null || IsDisabled)
        {
            return;
        }

        if (args.Key is "Enter" or " ")
        {
            if (!Context.Clickable)
            {
                return;
            }

            _keyboardActivatedIndex = EffectiveIndex;
            _keyboardActivationTick = Environment.TickCount64;
            await Context.ActivateAsync(EffectiveIndex);
            return;
        }

        if (!Context.Clickable)
        {
            return;
        }

        var horizontal = Context.Orientation == ShadcnOrientation.Horizontal;
        int? target = args.Key switch
        {
            "ArrowRight" when horizontal => FindNext(Context.ActiveIndex, 1),
            "ArrowLeft" when horizontal => FindNext(Context.ActiveIndex, -1),
            "ArrowDown" when !horizontal => FindNext(Context.ActiveIndex, 1),
            "ArrowUp" when !horizontal => FindNext(Context.ActiveIndex, -1),
            "Home" => FindEdge(false),
            "End" => FindEdge(true),
            _ => null,
        };

        if (target is not int next || next < 0)
        {
            return;
        }

        await Context.ActivateAsync(next);
        await Context.FocusItemAsync(next);
    }

    private int FindNext(int from, int direction)
    {
        var indices = Context?.GetEnabledIndices() ?? [];
        if (indices.Count == 0)
        {
            return from;
        }

        var position = indices.ToList().IndexOf(from);
        if (position < 0)
        {
            return indices.FirstOrDefault(value => value > from, indices[^1]);
        }

        return indices[((position + direction) % indices.Count + indices.Count) % indices.Count];
    }

    private int FindEdge(bool last)
    {
        var indices = Context?.GetEnabledIndices() ?? [];
        return indices.Count == 0 ? -1 : last ? indices[^1] : indices[0];
    }

    private async ValueTask FocusAsync()
    {
        try
        {
            await _button.FocusAsync();
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // Focus is best-effort; the activation already happened.
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Context is not null && _registeredIndex is int index)
        {
            Context.Unregister(index);
        }
    }
}
