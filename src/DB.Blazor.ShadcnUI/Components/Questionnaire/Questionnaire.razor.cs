using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Questionnaire</c> root. Renders a native <c>&lt;form data-slot="questionnaire"&gt;</c>
/// and owns the ordered items, the active item, the answer store, validation, progress and
/// navigation — the same state machine as <c>@shadcn/react/questionnaire</c>.
/// </summary>
/// <remarks>
/// The React primitive also accepts an SSR-only <c>items</c> collection. This port has no
/// equivalent: the declarative <see cref="QuestionnaireItem"/> children are the collection, in
/// document order, exactly like the unstyled primitive without <c>items</c>.
/// </remarks>
public partial class Questionnaire : ShadcnComponent
{
    private readonly List<QuestionnaireItem> _items = [];
    private readonly Dictionary<string, HashSet<string>> _selections = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> _inputs = new(StringComparer.Ordinal);
    private readonly HashSet<string> _skipped = new(StringComparer.Ordinal);
    private readonly HashSet<string> _validated = new(StringComparer.Ordinal);
    private readonly HashSet<string> _touched = new(StringComparer.Ordinal);

    private string? _uncontrolledItem;
    private QuestionnaireShortcutMode? _lastShortcuts;
    private QuestionnaireAnswers? _lastAnswers;
    private string? _lastItem;

    /// <summary>Raised after any state change so the item / choice / navigation children re-render.</summary>
    internal event Action? Changed;

    /// <summary>
    /// Controlled active item name. When set, navigation reports <see cref="ItemChanged"/> but the
    /// host decides which item becomes active; when <c>null</c> the root tracks it itself.
    /// </summary>
    [Parameter]
    public string? Item { get; set; }

    /// <summary>Reports the item the questionnaire wants to move to.</summary>
    [Parameter]
    public EventCallback<string?> ItemChanged { get; set; }

    /// <summary>Initial active item of an uncontrolled questionnaire.</summary>
    [Parameter]
    public string? DefaultItem { get; set; }

    /// <summary>Keyboard shortcut style; <c>null</c> (the default) disables shortcuts.</summary>
    [Parameter]
    public QuestionnaireShortcutMode? Shortcuts { get; set; }

    /// <summary>Optional externally supplied answers (resume / controlled snapshot).</summary>
    [Parameter]
    public QuestionnaireAnswers? Answers { get; set; }

    /// <summary>Raised with a new snapshot whenever the answers change.</summary>
    [Parameter]
    public EventCallback<QuestionnaireAnswers> AnswersChanged { get; set; }

    /// <summary>Raised with the complete answers once the questionnaire validates and submits.</summary>
    [Parameter]
    public EventCallback<QuestionnaireAnswers> Submitted { get; set; }

    /// <summary>The progress, items and actions of the questionnaire.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The shortcut style, exposed to <see cref="QuestionnaireChoices"/> and the choices.</summary>
    internal QuestionnaireShortcutMode? ShortcutMode => Shortcuts;

    /// <summary>Registered items that take part in navigation (disabled items are excluded, like the primitive).</summary>
    internal IReadOnlyList<QuestionnaireItem> EnabledItems =>
        _items.Where(item => !item.EffectiveDisabled && !string.IsNullOrEmpty(item.Name)).ToList();

    /// <summary>The item the questionnaire currently points at, or the first enabled item.</summary>
    internal QuestionnaireItem? ActiveItem =>
        EnabledItems.FirstOrDefault(candidate => string.Equals(candidate.Name, ActiveItemName, StringComparison.Ordinal));

    /// <summary>The resolved active item name (controlled value, uncontrolled value, default or first).</summary>
    internal string? ActiveItemName
    {
        get
        {
            var items = EnabledItems;
            if (items.Count == 0)
            {
                return null;
            }

            var name = Item ?? _uncontrolledItem ?? DefaultItem;
            var match = items.FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal));
            return match?.Name ?? items[0].Name;
        }
    }

    /// <summary>Number of enabled items.</summary>
    internal int Total => EnabledItems.Count;

    /// <summary>One-based index of the active item, <c>0</c> when there is none.</summary>
    internal int Current
    {
        get
        {
            var index = IndexOf(ActiveItem);
            return index < 0 ? 0 : index + 1;
        }
    }

    /// <summary>True when the active item is the first one.</summary>
    internal bool First => Total > 0 && IndexOf(ActiveItem) == 0;

    /// <summary>True when the active item is the last one.</summary>
    internal bool Last => Total > 0 && IndexOf(ActiveItem) == Total - 1;

    /// <summary><c>null</c> when no item is active, otherwise whether the active item is required.</summary>
    internal bool? ActiveItemRequired => ActiveItem?.Required;

    /// <summary><c>null</c> when no item is active, otherwise the active item status.</summary>
    internal QuestionnaireItemStatus? ActiveItemStatus => ActiveItem?.Status;

    /// <summary>One-based document position of <paramref name="item"/>, or <c>-1</c>.</summary>
    internal int IndexOfItem(QuestionnaireItem? item) => IndexOf(item);

    /// <summary>Notifies every subscribed part that the root state changed.</summary>
    internal void NotifyChanged() => Changed?.Invoke();

    internal void RegisterItem(QuestionnaireItem item)
    {
        if (_items.Contains(item))
        {
            return;
        }

        _items.Add(item);
        NotifyChanged();
    }

    internal void UnregisterItem(QuestionnaireItem item) => _items.Remove(item);

    /// <summary>The status the primitive derives: skipped, answered (any answer control filled) or unanswered.</summary>
    internal QuestionnaireItemStatus StatusOf(string name)
    {
        if (_skipped.Contains(name))
        {
            return QuestionnaireItemStatus.Skipped;
        }

        return HasAnswer(name) ? QuestionnaireItemStatus.Answered : QuestionnaireItemStatus.Unanswered;
    }

    internal bool IsValidated(string name) => _validated.Contains(name);

    /// <summary>True when the choice <paramref name="value"/> is selected for item <paramref name="name"/>.</summary>
    internal bool IsChoiceSelected(string name, string value)
    {
        if (_touched.Contains(name) || HasStoreAnswer(name))
        {
            return _selections.TryGetValue(name, out var values) && values.Contains(value);
        }

        return ExternalValues(name).Contains(value);
    }

    /// <summary>The freeform input value of item <paramref name="name"/>, or <c>null</c>.</summary>
    internal string? InputValue(string name)
    {
        if (_touched.Contains(name) || HasStoreAnswer(name))
        {
            return _inputs.TryGetValue(name, out var value) ? value : null;
        }

        return null;
    }

    /// <summary>True when item <paramref name="name"/> has at least one answer.</summary>
    internal bool HasAnswer(string name)
    {
        if (_touched.Contains(name) || HasStoreAnswer(name))
        {
            return HasStoreAnswer(name);
        }

        return ExternalValues(name).Any(value => !string.IsNullOrWhiteSpace(value));
    }

    /// <summary>
    /// Records a choice interaction. A single-choice item keeps one value; a multiple item appends.
    /// Picking a choice in a single-choice item supersedes a freeform answer, like the primitive.
    /// </summary>
    internal async Task SetChoiceAsync(string name, string value, bool selected, bool multiple)
    {
        _touched.Add(name);
        _skipped.Remove(name);

        if (!_selections.TryGetValue(name, out var values))
        {
            values = new HashSet<string>(StringComparer.Ordinal);
            _selections[name] = values;
        }

        if (selected)
        {
            if (!multiple)
            {
                values.Clear();
                _inputs.Remove(name);
            }

            values.Add(value);
        }
        else
        {
            values.Remove(value);
        }

        if (values.Count == 0)
        {
            _selections.Remove(name);
        }

        await NotifyAnswersAsync();
    }

    /// <summary>Records a freeform input value. A non-blank value supersedes choices in a single-choice item.</summary>
    internal async Task SetInputAsync(string name, string? value)
    {
        _touched.Add(name);
        _skipped.Remove(name);

        if (string.IsNullOrWhiteSpace(value))
        {
            _inputs.Remove(name);
        }
        else
        {
            _inputs[name] = value;

            if (FindItem(name) is not { Multiple: true })
            {
                _selections.Remove(name);
            }
        }

        await NotifyAnswersAsync();
    }

    /// <summary>Reads the initial <c>DefaultChecked</c> selection without raising <see cref="AnswersChanged"/>.</summary>
    internal void SetChoiceDefault(string name, string value, bool multiple)
    {
        if (!_selections.TryGetValue(name, out var values))
        {
            values = new HashSet<string>(StringComparer.Ordinal);
            _selections[name] = values;
        }

        if (!multiple && values.Count > 0)
        {
            return;
        }

        values.Add(value);
    }

    /// <summary>Reads the initial <c>DefaultValue</c> of a freeform input without raising <see cref="AnswersChanged"/>.</summary>
    internal void SetInputDefault(string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _inputs[name] = value;
        }
    }

    /// <summary>Mirrors a controlled <c>Checked</c> prop into the answer store without raising a change.</summary>
    internal void SyncChoice(string name, string value, bool selected, bool multiple)
    {
        _touched.Add(name);

        if (selected)
        {
            _skipped.Remove(name);
        }

        if (!_selections.TryGetValue(name, out var values))
        {
            values = new HashSet<string>(StringComparer.Ordinal);
            _selections[name] = values;
        }

        if (selected)
        {
            if (!multiple)
            {
                values.Clear();
                _inputs.Remove(name);
            }

            values.Add(value);
        }
        else
        {
            values.Remove(value);
        }

        if (values.Count == 0)
        {
            _selections.Remove(name);
        }
    }

    /// <summary>Mirrors a controlled input <c>Value</c> into the answer store without raising a change.</summary>
    internal void SyncInput(string name, string? value)
    {
        _touched.Add(name);

        if (string.IsNullOrWhiteSpace(value))
        {
            _inputs.Remove(name);
            return;
        }

        _inputs[name] = value;

        if (FindItem(name) is not { Multiple: true })
        {
            _selections.Remove(name);
        }
    }

    /// <summary>Validates one item and records the failed attempt so its error becomes visible.</summary>
    internal bool ValidateItem(QuestionnaireItem item)
    {
        _validated.Add(item.Name);
        return item.IsValid;
    }

    /// <summary>Moves to the previous item (no validation, like the primitive).</summary>
    internal async Task GoPreviousAsync()
    {
        var items = EnabledItems;
        var index = IndexOf(ActiveItem);
        if (index <= 0)
        {
            return;
        }

        await SetCurrentAsync(items[index - 1].Name);
    }

    /// <summary>Validates the active item and moves to the next one when it is valid.</summary>
    internal async Task GoNextAsync()
    {
        var items = EnabledItems;
        var active = ActiveItem;
        var index = IndexOf(active);

        if (active is null || index < 0 || index >= items.Count - 1)
        {
            return;
        }

        if (!ValidateItem(active))
        {
            NotifyChanged();
            return;
        }

        await SetCurrentAsync(items[index + 1].Name);
    }

    /// <summary>Validates the active item; on the last item this submits instead of advancing.</summary>
    internal async Task ConfirmCurrentAsync()
    {
        var active = ActiveItem;
        if (active is null)
        {
            return;
        }

        if (!ValidateItem(active))
        {
            NotifyChanged();
            return;
        }

        if (Last)
        {
            await SubmitAsync();
            return;
        }

        var items = EnabledItems;
        var index = IndexOf(active);
        if (index >= 0 && index < items.Count - 1)
        {
            await SetCurrentAsync(items[index + 1].Name);
        }
    }

    /// <summary>Marks an optional item skipped (clearing its answers) and advances or submits.</summary>
    internal async Task SkipCurrentAsync()
    {
        var active = ActiveItem;
        if (active is null || active.Required)
        {
            return;
        }

        _touched.Add(active.Name);
        _skipped.Add(active.Name);
        _selections.Remove(active.Name);
        _inputs.Remove(active.Name);

        NotifyChanged();
        await AnswersChanged.InvokeAsync(BuildAnswers());

        var items = EnabledItems;
        var index = IndexOf(active);
        if (index >= 0 && index < items.Count - 1)
        {
            await SetCurrentAsync(items[index + 1].Name);
            return;
        }

        await SubmitAsync();
    }

    /// <summary>Validates every enabled item in order and raises <see cref="Submitted"/> when all pass.</summary>
    internal async Task<bool> SubmitAsync()
    {
        QuestionnaireItem? firstInvalid = null;

        foreach (var item in EnabledItems)
        {
            _validated.Add(item.Name);

            if (!item.IsValid)
            {
                firstInvalid = item;
                break;
            }
        }

        if (firstInvalid is not null)
        {
            NotifyChanged();
            await SetCurrentAsync(firstInvalid.Name);
            return false;
        }

        NotifyChanged();
        var answers = BuildAnswers();
        await Submitted.InvokeAsync(answers);
        return true;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Shortcuts != _lastShortcuts)
        {
            _lastShortcuts = Shortcuts;
            NotifyChanged();
        }

        if (!ReferenceEquals(Answers, _lastAnswers))
        {
            _lastAnswers = Answers;
            NotifyChanged();
        }

        if (!string.Equals(Item, _lastItem, StringComparison.Ordinal))
        {
            _lastItem = Item;
            NotifyChanged();
        }
    }

    private async Task SetCurrentAsync(string name)
    {
        if (string.Equals(name, ActiveItemName, StringComparison.Ordinal))
        {
            NotifyChanged();
            return;
        }

        if (Item is null)
        {
            _uncontrolledItem = name;
        }

        NotifyChanged();
        await ItemChanged.InvokeAsync(name);
    }

    private async Task HandleSubmitAsync(EventArgs args)
    {
        _ = args;
        await SubmitAsync();
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Shortcuts is null)
        {
            return;
        }

        if (args.Key == "Enter" && (args.CtrlKey || args.MetaKey) && !args.AltKey && !args.ShiftKey)
        {
            await ConfirmCurrentAsync();
            return;
        }

        if (args.CtrlKey || args.MetaKey || args.AltKey)
        {
            return;
        }

        var active = ActiveItem;
        var key = QuestionnaireShortcutKeys.FromKey(args.Key, Shortcuts.Value);
        if (active is null || key is null)
        {
            return;
        }

        await active.SelectByShortcutAsync(key);
    }

    private int IndexOf(QuestionnaireItem? item)
    {
        if (item is null)
        {
            return -1;
        }

        var items = EnabledItems;
        for (var index = 0; index < items.Count; index++)
        {
            if (ReferenceEquals(items[index], item))
            {
                return index;
            }
        }

        return -1;
    }

    private QuestionnaireItem? FindItem(string name) =>
        _items.FirstOrDefault(item => string.Equals(item.Name, name, StringComparison.Ordinal));

    private bool HasStoreAnswer(string name)
    {
        var hasChoice = _selections.TryGetValue(name, out var values) && values.Count > 0;
        var hasInput = _inputs.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value);
        return hasChoice || hasInput;
    }

    private IReadOnlyList<string> ExternalValues(string name) => Answers?.Selected(name) ?? Array.Empty<string>();

    private async Task NotifyAnswersAsync()
    {
        NotifyChanged();

        if (AnswersChanged.HasDelegate)
        {
            await AnswersChanged.InvokeAsync(BuildAnswers());
        }
    }

    private QuestionnaireAnswers BuildAnswers()
    {
        var values = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        foreach (var item in _items)
        {
            if (string.IsNullOrEmpty(item.Name))
            {
                continue;
            }

            var itemValues = item.AnswerValues();
            if (itemValues.Count > 0)
            {
                values[item.Name] = itemValues;
            }
        }

        if (Answers is not null)
        {
            foreach (var pair in Answers)
            {
                if (!_touched.Contains(pair.Key) &&
                    !values.ContainsKey(pair.Key) &&
                    pair.Value.Any(value => !string.IsNullOrWhiteSpace(value)))
                {
                    values[pair.Key] = pair.Value;
                }
            }
        }

        return new QuestionnaireAnswers(values);
    }
}
