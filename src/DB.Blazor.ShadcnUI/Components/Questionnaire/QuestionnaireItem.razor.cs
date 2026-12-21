using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Questionnaire.Item</c>: one step of the questionnaire. Renders a
/// <c>&lt;fieldset data-slot="questionnaire-item"&gt;</c> and cascades itself so the title,
/// description, choices, input and error can read its state.
/// </summary>
public partial class QuestionnaireItem : ShadcnPart, IDisposable
{
    private readonly List<QuestionnaireChoice> _choices = [];
    private readonly List<string> _descriptionIds = [];
    private readonly List<string> _errorIds = [];
    private int _inputCount;
    private QuestionnaireItemStatus _lastStatus;
    private string? _lastName;
    private bool _lastRequired;
    private bool _lastMultiple;
    private bool _lastDisabled;
    private bool _lastInvalid;

    [CascadingParameter]
    private Questionnaire? Root { get; set; }

    /// <summary>The answer-store key of the item; required.</summary>
    [Parameter]
    public string Name { get; set; } = "";

    /// <summary>Marks the question as required, which also hides <see cref="QuestionnaireSkip"/>.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>Allows more than one fixed choice (checkboxes instead of radios).</summary>
    [Parameter]
    public bool Multiple { get; set; }

    /// <summary>External invalidity, e.g. from a host-side schema, like the primitive's <c>invalid</c> prop.</summary>
    [Parameter]
    public bool Invalid { get; set; }

    /// <summary>Disables the whole item: it is excluded from navigation and its controls are disabled.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Optional condition over the current answers. When it returns <see langword="false"/> the item
    /// is hidden and excluded from progress, navigation and validation.
    /// </summary>
    [Parameter]
    public Func<QuestionnaireAnswers, bool>? VisibleWhen { get; set; }

    /// <summary>
    /// Optional asynchronous validator for the item's answer. Returning a non-empty message keeps
    /// the item invalid and shows the message in <see cref="QuestionnaireError"/>; navigation and
    /// submit await it.
    /// </summary>
    [Parameter]
    public Func<QuestionnaireAnswers, CancellationToken, Task<string?>>? ValidateAsync { get; set; }

    /// <summary>Raised whenever the derived <see cref="Status"/> changes.</summary>
    [Parameter]
    public EventCallback<QuestionnaireItemStatus> StatusChanged { get; set; }

    /// <summary>The questionnaire that owns this item.</summary>
    internal Questionnaire? Owner => Root;

    /// <summary>The derived status: skipped, answered or unanswered.</summary>
    internal QuestionnaireItemStatus Status => Root?.StatusOf(Name) ?? QuestionnaireItemStatus.Unanswered;

    /// <summary>True when the item's <see cref="VisibleWhen"/> condition allows it to take part.</summary>
    internal bool IsVisible => Root?.IsItemVisible(this) ?? (VisibleWhen is null || VisibleWhen(new QuestionnaireAnswers()));

    /// <summary>The current asynchronous validation message for this item, if any.</summary>
    internal string? ErrorMessage => Root?.AsyncError(Name);

    /// <summary>True when this is the item the questionnaire currently shows.</summary>
    internal bool IsActive => Root is null || ReferenceEquals(Root.ActiveItem, this);

    /// <summary>True when the item is disabled.</summary>
    internal bool EffectiveDisabled => Disabled;

    /// <summary>True when at least one <see cref="QuestionnaireInput"/> is rendered inside the item.</summary>
    internal bool HasInputAnswer => _inputCount > 0;

    /// <summary>The primitive's <c>valid</c> derivation.</summary>
    internal bool IsValid =>
        EffectiveDisabled ||
        IsIntentionallySkipped ||
        (!Invalid && ErrorMessage is null && Status == QuestionnaireItemStatus.Answered);

    /// <summary>The primitive's <c>invalid</c> derivation.</summary>
    internal bool IsInvalid =>
        !EffectiveDisabled &&
        !IsIntentionallySkipped &&
        (Invalid || ErrorMessage is not null || ((Root?.IsValidated(Name) ?? false) && !IsValid));

    private bool IsIntentionallySkipped => Status == QuestionnaireItemStatus.Skipped && !Required;

    /// <summary>The registered choices, in document order.</summary>
    internal IReadOnlyList<QuestionnaireChoice> Choices => _choices;

    /// <summary>The description and (when invalid) error ids associated with the fieldset.</summary>
    internal string? DescribedBy
    {
        get
        {
            var ids = _descriptionIds.AsEnumerable();
            if (IsInvalid)
            {
                ids = ids.Concat(_errorIds);
            }

            var value = string.Join(' ', ids.Where(id => !string.IsNullOrEmpty(id)));
            return value.Length == 0 ? null : value;
        }
    }

    /// <summary>
    /// The primitive's <c>aria-keyshortcuts</c> list. The active item advertises Ctrl/Cmd+Enter,
    /// the answer arrows, and the item arrows the root handles; a consumer-supplied
    /// <c>aria-keyshortcuts</c> stays in front, like the primitive's prop merge.
    /// </summary>
    internal string? KeyShortcuts
    {
        get
        {
            var values = new List<string>();

            if (AdditionalAttributes is not null &&
                AdditionalAttributes.TryGetValue("aria-keyshortcuts", out var supplied) &&
                supplied?.ToString() is { Length: > 0 } custom)
            {
                values.Add(custom);
            }

            if (!IsActive)
            {
                return values.Count == 0 ? null : string.Join(' ', values);
            }

            values.Add("Meta+Enter Control+Enter");

            var answerCount = _inputCount + _choices.Count(choice => !choice.EffectiveDisabled);
            if (answerCount > 0)
            {
                values.Add("ArrowUp ArrowDown");
            }

            if (Root is { First: false })
            {
                values.Add("ArrowLeft");
            }

            if (Root is { Last: false } && Status != QuestionnaireItemStatus.Unanswered)
            {
                values.Add("ArrowRight");
            }

            return string.Join(' ', values);
        }
    }

    /// <summary>The values submitted for this item: selected choices in order, then freeform text.</summary>
    internal IReadOnlyList<string> AnswerValues()
    {
        var values = new List<string>();

        if (Root is not null)
        {
            foreach (var choice in _choices)
            {
                if (Root.IsChoiceSelected(Name, choice.Value))
                {
                    values.Add(choice.Value);
                }
            }

            var input = Root.InputValue(Name);
            if (!string.IsNullOrWhiteSpace(input))
            {
                values.Add(input);
            }
        }

        return values;
    }

    internal void RegisterChoice(QuestionnaireChoice choice)
    {
        if (_choices.Contains(choice))
        {
            return;
        }

        _choices.Add(choice);
        Root?.NotifyChanged();
    }

    internal void UnregisterChoice(QuestionnaireChoice choice) => _choices.Remove(choice);

    internal void RegisterInput()
    {
        _inputCount++;
        Root?.NotifyChanged();
    }

    internal void UnregisterInput() => _inputCount = Math.Max(0, _inputCount - 1);

    internal void RegisterDescription(string id)
    {
        if (_descriptionIds.Contains(id))
        {
            return;
        }

        _descriptionIds.Add(id);
        Root?.NotifyChanged();
    }

    internal void UnregisterDescription(string id) => _descriptionIds.Remove(id);

    internal void RegisterError(string id)
    {
        if (_errorIds.Contains(id))
        {
            return;
        }

        _errorIds.Add(id);
        Root?.NotifyChanged();
    }

    internal void UnregisterError(string id) => _errorIds.Remove(id);

    /// <summary>The shortcut assigned to a choice: enabled choices take the keys in document order.</summary>
    internal string? ShortcutFor(QuestionnaireChoice choice)
    {
        var root = Root;
        var mode = root?.ShortcutMode;
        if (root is null || mode is null)
        {
            return null;
        }

        var keys = QuestionnaireShortcutKeys.Keys(mode.Value);

        if (root.HasCollection)
        {
            // With `items`, the primitive derives the shortcut map from the definition's choices,
            // in definition order. A rendered choice missing from the definition gets no shortcut.
            var definition = root.DefinitionFor(Name);
            if (definition is null)
            {
                return null;
            }

            var shortcutIndex = 0;
            foreach (var defined in definition.Choices ?? Array.Empty<QuestionnaireChoiceDefinition>())
            {
                if (defined.Disabled)
                {
                    continue;
                }

                if (string.Equals(defined.Value, choice.Value, StringComparison.Ordinal))
                {
                    return shortcutIndex < keys.Count ? keys[shortcutIndex] : null;
                }

                shortcutIndex++;
            }

            return null;
        }

        if (choice.EffectiveDisabled)
        {
            return null;
        }

        var index = 0;

        foreach (var candidate in _choices)
        {
            if (candidate.EffectiveDisabled)
            {
                continue;
            }

            if (ReferenceEquals(candidate, choice))
            {
                return index < keys.Count ? keys[index] : null;
            }

            index++;
        }

        return null;
    }

    /// <summary>Selects the choice whose displayed shortcut matches <paramref name="key"/>.</summary>
    internal async Task<bool> SelectByShortcutAsync(string key)
    {
        foreach (var choice in _choices)
        {
            if (choice.EffectiveDisabled)
            {
                continue;
            }

            if (string.Equals(ShortcutFor(choice), key, StringComparison.Ordinal))
            {
                await choice.ActivateFromShortcutAsync();
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _lastName = Name;
        _lastRequired = Required;
        _lastMultiple = Multiple;
        _lastDisabled = Disabled;
        _lastInvalid = Invalid;
        _lastStatus = Status;

        Root?.RegisterItem(this);
        if (Root is not null)
        {
            Root.Changed += OnRootChanged;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (string.Equals(_lastName, Name, StringComparison.Ordinal) &&
            _lastRequired == Required &&
            _lastMultiple == Multiple &&
            _lastDisabled == Disabled &&
            _lastInvalid == Invalid)
        {
            return;
        }

        _lastName = Name;
        _lastRequired = Required;
        _lastMultiple = Multiple;
        _lastDisabled = Disabled;
        _lastInvalid = Invalid;
        Root?.NotifyChanged();
    }

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender)
    {
        var status = Status;

        if (firstRender)
        {
            _lastStatus = status;
            return;
        }

        if (_lastStatus == status)
        {
            return;
        }

        _lastStatus = status;
        _ = StatusChanged.InvokeAsync(status);
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Root is not null)
        {
            Root.Changed -= OnRootChanged;
            Root.UnregisterItem(this);
        }

        GC.SuppressFinalize(this);
    }


    /// <summary>
    /// The native <c>hidden</c> attribute loses to the item's own display utility, so the inactive
    /// item is also hidden through the class list (upstream's primitive removes it from layout).
    /// </summary>
    private string? Classes => Root?.Unstyled == true
        ? Cx(Class, IsActive && IsVisible ? null : "hidden")
        : MergeClass(Cx("cn-questionnaire-item min-w-0 border-0 p-0 outline-none", IsActive && IsVisible ? null : "hidden"));

}
