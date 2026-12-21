using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Questionnaire</c> root. Renders a native <c>&lt;form data-slot="questionnaire"&gt;</c>
/// and owns the ordered items, the active item, the answer store, validation, progress and
/// navigation — the same state machine as <c>@shadcn/react/questionnaire</c>.
/// </summary>
/// <remarks>
/// The React primitive accepts an optional <c>items</c> collection. <see cref="Items"/> is its
/// C# equivalent: when set, the definitions own the logical item order, the enabled set, the
/// required/disabled flags, the validation order and the shortcut map. The declarative
/// <see cref="QuestionnaireItem"/> children still render the parts and hold the answers; without
/// <see cref="Items"/> the rendered children are the collection, in document order, exactly like
/// the unstyled primitive without <c>items</c>.
/// </remarks>
public partial class Questionnaire : ShadcnPart
{
    private readonly List<QuestionnaireItem> _items = [];
    private readonly Dictionary<string, HashSet<string>> _selections = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> _inputs = new(StringComparer.Ordinal);
    private readonly HashSet<string> _skipped = new(StringComparer.Ordinal);
    private readonly HashSet<string> _validated = new(StringComparer.Ordinal);
    private readonly HashSet<string> _touched = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> _asyncErrors = new(StringComparer.Ordinal);

    private string? _uncontrolledItem;
    private QuestionnaireShortcutMode? _lastShortcuts;
    private QuestionnaireAnswers? _lastAnswers;
    private string? _lastItem;
    private IReadOnlyList<QuestionnaireItemDefinition>? _lastItems;
    private ItemCollection? _collection;
    private int _stateVersion;
    private int _enabledCacheVersion = -1;
    private IReadOnlyList<QuestionnaireItem>? _enabledCache;
    private int _logicalCacheVersion = -1;
    private IReadOnlyList<string>? _logicalCache;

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

    /// <summary>
    /// The declarative collection of the questionnaire - the C# port of the primitive's
    /// <c>items</c> prop. It supplies the enabled items, their order and their
    /// <c>required</c>/<c>disabled</c>/<c>choices</c> metadata; progress, navigation, validation
    /// order and shortcuts follow it. The <see cref="QuestionnaireItem"/> children render the
    /// parts and remain the answer store, so this is additive to the existing child-content API.
    /// </summary>
    [Parameter]
    public IReadOnlyList<QuestionnaireItemDefinition>? Items { get; set; }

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

    /// <summary>
    /// Drops the built-in visual classes from the questionnaire root and generated items so a
    /// consumer can style the primitive from scratch; content components keep their semantic
    /// <c>data-slot</c> markers. The parameter is additive and off by default.
    /// </summary>
    [Parameter]
    public bool Unstyled { get; set; }

    /// <summary>The shortcut style, exposed to <see cref="QuestionnaireChoices"/> and the choices.</summary>
    internal QuestionnaireShortcutMode? ShortcutMode => Shortcuts;

    /// <summary>Registered items that take part in navigation (disabled items are excluded, like the primitive).</summary>
    internal IReadOnlyList<QuestionnaireItem> EnabledItems
    {
        get
        {
            if (_enabledCache is not null && _enabledCacheVersion == _stateVersion)
            {
                return _enabledCache;
            }

            var enabled = new List<QuestionnaireItem>(_items.Count);
            foreach (var item in _items)
            {
                if (!item.EffectiveDisabled && !string.IsNullOrEmpty(item.Name) && IsItemVisible(item))
                {
                    enabled.Add(item);
                }
            }

            _enabledCache = enabled;
            _enabledCacheVersion = _stateVersion;
            return enabled;
        }
    }

    /// <summary>True when <paramref name="item"/> is visible under its <c>VisibleWhen</c> and definition condition.</summary>
    internal bool IsItemVisible(QuestionnaireItem item)
    {
        if (item.VisibleWhen is not { } predicate && DefinitionFor(item.Name)?.VisibleWhen is null)
        {
            return true;
        }

        var answers = BuildAnswers();
        if (item.VisibleWhen is { } itemPredicate && !itemPredicate(answers))
        {
            return false;
        }

        return DefinitionFor(item.Name)?.VisibleWhen is not { } definitionPredicate || definitionPredicate(answers);
    }

    /// <summary>The current asynchronous validation message of <paramref name="name"/>, if any.</summary>
    internal string? AsyncError(string name) =>
        _asyncErrors.TryGetValue(name, out var message) && !string.IsNullOrWhiteSpace(message) ? message : null;

    /// <summary>
    /// True when the root was given a declarative <see cref="Items"/> collection. The collection
    /// then owns the logical order, the enabled set and the shortcut map, exactly like
    /// <c>Questionnaire.Root.items</c>; the rendered items only contribute their answers.
    /// </summary>
    internal bool HasCollection => _collection is not null;

    /// <summary>The definition of <paramref name="name"/> when <see cref="Items"/> supplies one.</summary>
    internal QuestionnaireItemDefinition? DefinitionFor(string name) =>
        _collection is not null && _collection.ByName.TryGetValue(name, out var definition)
            ? definition
            : null;

    /// <summary>
    /// The names that drive progress and navigation: the enabled definitions when
    /// <see cref="Items"/> is set, otherwise the enabled rendered items in document order.
    /// </summary>
    private IReadOnlyList<string> LogicalNames
    {
        get
        {
            if (_logicalCache is not null && _logicalCacheVersion == _stateVersion)
            {
                return _logicalCache;
            }

            List<string> names;
            if (_collection is not null)
            {
                names = new List<string>(_collection.EnabledItems.Count);
                var answers = _collection.EnabledItems.Any(definition => definition.VisibleWhen is not null)
                    ? BuildAnswers()
                    : null;
                foreach (var definition in _collection.EnabledItems)
                {
                    if (definition.VisibleWhen is null || definition.VisibleWhen(answers!))
                    {
                        names.Add(definition.Name);
                    }
                }
            }
            else
            {
                var enabled = EnabledItems;
                names = new List<string>(enabled.Count);
                foreach (var item in enabled)
                {
                    names.Add(item.Name);
                }
            }

            _logicalCache = names;
            _logicalCacheVersion = _stateVersion;
            return names;
        }
    }

    /// <summary>
    /// The rendered item the questionnaire currently points at, or <c>null</c> when the active
    /// definition has no rendered <see cref="QuestionnaireItem"/>.
    /// </summary>
    internal QuestionnaireItem? ActiveItem =>
        _items.FirstOrDefault(candidate =>
            !candidate.EffectiveDisabled &&
            string.Equals(candidate.Name, ActiveItemName, StringComparison.Ordinal));

    /// <summary>The resolved active item name (controlled value, uncontrolled value, default or first).</summary>
    internal string? ActiveItemName
    {
        get
        {
            var names = LogicalNames;
            if (names.Count == 0)
            {
                return null;
            }

            var name = Item ?? _uncontrolledItem ?? DefaultItem;
            if (!string.IsNullOrEmpty(name) &&
                names.Any(candidate => string.Equals(candidate, name, StringComparison.Ordinal)))
            {
                return name;
            }

            return names[0];
        }
    }

    /// <summary>Number of enabled items in the logical collection.</summary>
    internal int Total => LogicalNames.Count;

    /// <summary>One-based index of the active item, <c>0</c> when there is none.</summary>
    internal int Current
    {
        get
        {
            var index = IndexOfName(ActiveItemName);
            return index < 0 ? 0 : index + 1;
        }
    }

    /// <summary>True when the active item is the first one.</summary>
    internal bool First => Total > 0 && IndexOfName(ActiveItemName) == 0;

    /// <summary>True when the active item is the last one.</summary>
    internal bool Last => Total > 0 && IndexOfName(ActiveItemName) == Total - 1;

    /// <summary>
    /// <c>null</c> when no item is active, otherwise whether the active item is required. A
    /// definition from <see cref="Items"/> wins over the rendered item's parameter, like the
    /// primitive's <c>activeItemRequired</c>.
    /// </summary>
    internal bool? ActiveItemRequired
    {
        get
        {
            var name = ActiveItemName;
            if (name is null)
            {
                return null;
            }

            if (_collection is not null)
            {
                return _collection.ByName.TryGetValue(name, out var definition)
                    ? definition.Required
                    : ActiveItem?.Required ?? false;
            }

            return ActiveItem?.Required;
        }
    }

    /// <summary><c>null</c> when no item is active, otherwise the active item status.</summary>
    internal QuestionnaireItemStatus? ActiveItemStatus =>
        ActiveItemName is null ? null : ActiveItem?.Status ?? QuestionnaireItemStatus.Unanswered;

    /// <summary>One-based document position of <paramref name="item"/>, or <c>-1</c>.</summary>
    internal int IndexOfItem(QuestionnaireItem? item) => item is null ? -1 : IndexOfName(item.Name);

    /// <summary>Notifies every subscribed part that the root state changed.</summary>
    internal void NotifyChanged()
    {
        _stateVersion++;
        Changed?.Invoke();
        _ = InvokeAsync(StateHasChanged);
    }

    internal void RegisterItem(QuestionnaireItem item)
    {
        if (_items.Contains(item))
        {
            return;
        }

        _items.Add(item);
        NotifyChanged();
    }

    internal void UnregisterItem(QuestionnaireItem item)
    {
        if (_items.Remove(item))
        {
            _stateVersion++;
        }
    }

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

        var external = ExternalValues(name);
        for (var index = external.Count - 1; index >= 0; index--)
        {
            if (!string.IsNullOrWhiteSpace(external[index]))
            {
                return external[index];
            }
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

    /// <summary>
    /// Validates one item, awaiting its <see cref="QuestionnaireItem.ValidateAsync"/> callback (or
    /// the matching definition callback) when present. A cancelled or failed validator leaves the
    /// item invalid and stores its message for the error part.
    /// </summary>
    internal async Task<bool> ValidateItemAsync(QuestionnaireItem item, CancellationToken cancellationToken = default)
    {
        _validated.Add(item.Name);
        if (!item.IsValid)
        {
            return false;
        }

        var validator = item.ValidateAsync ?? DefinitionFor(item.Name)?.ValidateAsync;
        if (validator is null)
        {
            _asyncErrors.Remove(item.Name);
            return true;
        }

        try
        {
            var message = await validator(BuildAnswers(), cancellationToken);
            if (string.IsNullOrWhiteSpace(message))
            {
                _asyncErrors.Remove(item.Name);
                return true;
            }

            _asyncErrors[item.Name] = message;
            NotifyChanged();
            return false;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception exception)
        {
            _asyncErrors[item.Name] = string.IsNullOrWhiteSpace(exception.Message)
                ? ShadcnLocalizer.Get("InvalidValue")
                : exception.Message;
            NotifyChanged();
            return false;
        }
    }

    /// <summary>Moves to the previous item (no validation, like the primitive).</summary>
    internal async Task GoPreviousAsync()
    {
        var names = LogicalNames;
        var index = IndexOfName(ActiveItemName);
        if (index <= 0)
        {
            return;
        }

        await SetCurrentAsync(names[index - 1]);
    }

    /// <summary>Validates the active item and moves to the next one when it is valid.</summary>
    internal async Task GoNextAsync()
    {
        var names = LogicalNames;
        var active = ActiveItem;
        var index = IndexOfName(ActiveItemName);

        if (active is null || index < 0 || index >= names.Count - 1)
        {
            return;
        }

        if (!await ValidateItemAsync(active))
        {
            NotifyChanged();
            return;
        }

        await SetCurrentAsync(names[index + 1]);
    }

    /// <summary>Validates the active item; on the last item this submits instead of advancing.</summary>
    internal async Task ConfirmCurrentAsync()
    {
        var active = ActiveItem;
        if (active is null)
        {
            return;
        }

        if (!await ValidateItemAsync(active))
        {
            NotifyChanged();
            return;
        }

        if (Last)
        {
            await SubmitAsync();
            return;
        }

        var names = LogicalNames;
        var index = IndexOfName(ActiveItemName);
        if (index >= 0 && index < names.Count - 1)
        {
            await SetCurrentAsync(names[index + 1]);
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

        var names = LogicalNames;
        var index = IndexOfName(ActiveItemName);
        if (index >= 0 && index < names.Count - 1)
        {
            await SetCurrentAsync(names[index + 1]);
            return;
        }

        await SubmitAsync();
    }

    /// <summary>Validates every enabled item in collection order and raises <see cref="Submitted"/> when all pass.</summary>
    internal async Task<bool> SubmitAsync()
    {
        QuestionnaireItem? firstInvalid = null;

        foreach (var item in OrderedRegistrations())
        {
            if (!await ValidateItemAsync(item))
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

        if (!ReferenceEquals(Items, _lastItems))
        {
            _lastItems = Items;
            _collection = Items is null ? null : CreateCollection(Items);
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

    private int IndexOfName(string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return -1;
        }

        var names = LogicalNames;
        for (var index = 0; index < names.Count; index++)
        {
            if (string.Equals(names[index], name, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>The rendered items that submit validation walks: collection order, rendered items only.</summary>
    private IReadOnlyList<QuestionnaireItem> OrderedRegistrations()
    {
        var enabled = EnabledItems;
        if (_collection is null)
        {
            return enabled;
        }

        var byName = new Dictionary<string, QuestionnaireItem>(StringComparer.Ordinal);
        foreach (var item in enabled)
        {
            byName[item.Name] = item;
        }

        var ordered = new List<QuestionnaireItem>(_collection.EnabledItems.Count);
        foreach (var definition in _collection.EnabledItems)
        {
            if (byName.TryGetValue(definition.Name, out var item))
            {
                ordered.Add(item);
            }
        }

        return ordered;
    }

    private static ItemCollection CreateCollection(IReadOnlyList<QuestionnaireItemDefinition> items)
    {
        var all = items.Where(item => !string.IsNullOrEmpty(item.Name)).ToList();
        var byName = new Dictionary<string, QuestionnaireItemDefinition>(StringComparer.Ordinal);

        foreach (var item in all)
        {
            // A later duplicate wins, like `new Map(items.map(...))` in the primitive.
            byName[item.Name] = item;
        }

        return new ItemCollection
        {
            EnabledItems = all.Where(item => !item.Disabled).ToList(),
            ByName = byName,
        };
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

    /// <summary>The derived <c>Root.items</c> collection: enabled definitions and the name lookup.</summary>
    private sealed class ItemCollection
    {
        public required IReadOnlyList<QuestionnaireItemDefinition> EnabledItems { get; init; }

        public required IReadOnlyDictionary<string, QuestionnaireItemDefinition> ByName { get; init; }
    }


    private string? ShortcutsValue => Shortcuts is { } mode ? mode.ToDataValue() : null;

    private string? Classes => Unstyled
        ? Class
        : MergeClass("cn-questionnaire flex w-full min-w-0 flex-col");

}
