using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A stepper/wizard root: a tab list of <see cref="StepperItem"/> children that tracks the active
/// step, the completed steps and the linear/clickable navigation rules.
/// </summary>
/// <remarks>
/// The markup follows ReUI's compound stepper rather than a state-machine library: the root owns the
/// active index and the items read their status from <see cref="StepperContext"/>. Keyboard focus is
/// requested from the item that becomes active (<c>ElementReference.FocusAsync</c>) and is best-effort:
/// a prerendered or disconnected circuit simply keeps the activation.
/// </remarks>
public partial class Stepper : ShadcnPart
{
    private readonly Dictionary<int, ItemRegistration> _items = [];
    private readonly HashSet<int> _completed = [];
    private int _itemsVersion;
    private int _enabledIndicesVersion = -1;
    private IReadOnlyList<int>? _enabledIndices;

    private StepperContext _context = null!;
    private int _active;
    private int _furthestVisited;
    private int _lastParameterStep;

    /// <summary>The active, 0-based step index (initial value when the root is uncontrolled).</summary>
    [Parameter]
    public int Step { get; set; }

    /// <summary>Raised when the user activates another step.</summary>
    [Parameter]
    public EventCallback<int> StepChanged { get; set; }

    /// <summary>The number of steps; used for <c>aria-setsize</c> and to hide the last separator.</summary>
    [Parameter]
    public int? StepCount { get; set; }

    /// <summary>When true a step can only be reached after the previous one was visited.</summary>
    [Parameter]
    public bool Linear { get; set; }

    /// <summary>When false the stepper is read-only: clicks and arrow keys do not change the step.</summary>
    [Parameter]
    public bool Clickable { get; set; } = true;

    /// <summary>Layout direction.</summary>
    [Parameter]
    public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    /// <summary>Renders a separator after every item except the last (when <see cref="StepCount"/> is set).</summary>
    [Parameter]
    public bool ShowSeparator { get; set; } = true;

    /// <summary>
    /// Accessible name of the step list. When <c>null</c> (the default) the localized "Steps"
    /// string is used.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>ARIA role of the step list, <c>tablist</c> by default.</summary>
    [Parameter]
    public string Role { get; set; } = "tablist";

    /// <summary>Data-driven steps rendered instead of <see cref="ShadcnPart.ChildContent"/>.</summary>
    [Parameter]
    public IReadOnlyList<StepperStepDefinition>? Items { get; set; }

    /// <summary>Optional custom content rendered inside every generated <see cref="StepperItem"/>.</summary>
    [Parameter]
    public RenderFragment<StepperStepDefinition>? ItemTemplate { get; set; }

    /// <summary>Expression for validation messages when the stepper is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<int>>? ValueExpression { get; set; }

    /// <summary>The ambient form context, used only to report edits to <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The active, 0-based index.</summary>
    public int ActiveIndex => _active;

    /// <summary>The number of steps used for <c>aria-setsize</c>.</summary>
    public int EffectiveStepCount => StepCount ?? Items?.Count ?? _items.Count;

    /// <summary>True when the registered items have been seen at least once.</summary>
    public bool IsInvalid =>
        ValueExpression is not null &&
        CurrentEditContext is not null &&
        CurrentEditContext.GetValidationMessages(FieldIdentifier.Create(ValueExpression)).Any();

    private bool Invalid => IsInvalid;

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Steps");

    private string? Classes => MergeClass(
        "cn-stepper flex w-full data-[orientation=horizontal]:flex-row data-[orientation=horizontal]:items-center data-[orientation=vertical]:flex-col data-[orientation=vertical]:items-stretch");

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _context = new StepperContext(this);
        _active = Step;
        _lastParameterStep = Step;
        _furthestVisited = Step;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Step != _lastParameterStep)
        {
            _active = Step;
            _lastParameterStep = Step;
            _furthestVisited = Math.Max(_furthestVisited, Step);
        }
    }

    /// <summary>The status of <paramref name="index"/>.</summary>
    public StepperItemState GetStatus(int index)
    {
        if (index < 0)
        {
            return StepperItemState.Inactive;
        }

        if (IsCompleted(index))
        {
            return StepperItemState.Completed;
        }

        return index == _active ? StepperItemState.Active : StepperItemState.Inactive;
    }

    /// <summary>
    /// True when the step is completed: marked <c>Completed</c>, behind the active step, or behind the
    /// furthest step visited in <see cref="Linear"/> mode.
    /// </summary>
    public bool IsCompleted(int index) =>
        _completed.Contains(index) ||
        index < _active ||
        (Linear && index < _furthestVisited);

    /// <summary>True when the step may become active under the current <see cref="Linear"/> and <see cref="Clickable"/> rules.</summary>
    public bool CanActivate(int index)
    {
        if (index < 0 || !Clickable)
        {
            return false;
        }

        if (_items.TryGetValue(index, out var item) && item.Disabled)
        {
            return false;
        }

        return !Linear || index <= _furthestVisited + 1;
    }

    /// <summary>Makes <paramref name="index"/> active, raises <see cref="StepChanged"/> and reports the form field.</summary>
    public async Task ActivateAsync(int index)
    {
        if (index == _active || !CanActivate(index))
        {
            return;
        }

        _active = index;
        _furthestVisited = Math.Max(_furthestVisited, index);
        if (StepChanged.HasDelegate)
        {
            Step = index;
        }

        _lastParameterStep = Step;

        await StepChanged.InvokeAsync(index);
        NotifyFieldChanged();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The first enabled step after (or before) <paramref name="index"/>, wrapping around.</summary>
    public int FindNextIndex(int index, int direction)
    {
        var indices = GetEnabledIndices();

        if (indices.Count == 0)
        {
            return index;
        }

        var position = -1;
        for (var offset = 0; offset < indices.Count; offset++)
        {
            if (indices[offset] == index)
            {
                position = offset;
                break;
            }
        }

        if (position < 0)
        {
            foreach (var candidate in indices)
            {
                if (candidate > index)
                {
                    return candidate;
                }
            }

            return indices[^1];
        }

        return indices[((position + direction) % indices.Count + indices.Count) % indices.Count];
    }

    /// <summary>The first or last enabled step, or <paramref name="fallback"/> when none is enabled.</summary>
    public int FindEdgeIndex(bool last, int fallback)
    {
        var indices = GetEnabledIndices();

        return indices.Count == 0 ? fallback : last ? indices[^1] : indices[0];
    }

    /// <summary>The indices of the registered, enabled items in render order.</summary>
    public IReadOnlyList<int> GetEnabledIndices()
    {
        if (_enabledIndices is not null && _enabledIndicesVersion == _itemsVersion)
        {
            return _enabledIndices;
        }

        var indices = new List<int>(_items.Count);
        foreach (var (index, registration) in _items)
        {
            if (!registration.Disabled)
            {
                indices.Add(index);
            }
        }

        indices.Sort();
        _enabledIndices = indices;
        _enabledIndicesVersion = _itemsVersion;
        return indices;
    }

    internal void RegisterItem(int index, bool disabled, Func<ValueTask> focus)
    {
        if (!_items.TryGetValue(index, out var existing) || existing.Disabled != disabled)
        {
            _itemsVersion++;
        }

        _items[index] = new ItemRegistration(disabled, focus);
    }

    internal void UnregisterItem(int index)
    {
        if (_items.Remove(index))
        {
            _itemsVersion++;
        }
    }

    internal void SetCompleted(int index, bool completed)
    {
        if (completed)
        {
            _completed.Add(index);
        }
        else
        {
            _completed.Remove(index);
        }
    }

    internal async Task FocusItemAsync(int index)
    {
        if (!_items.TryGetValue(index, out var item))
        {
            return;
        }

        try
        {
            await item.Focus();
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // Focus is a progressive enhancement; activation already happened.
        }
    }

    private void NotifyFieldChanged()
    {
        if (CurrentEditContext is not null && ValueExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(ValueExpression));
        }
    }

    private readonly record struct ItemRegistration(bool Disabled, Func<ValueTask> Focus);
}
