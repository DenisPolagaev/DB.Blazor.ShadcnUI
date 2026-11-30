using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Combobox</c>: an input with a filtered listbox. Controlled or uncontrolled,
/// single or multiple, with the same combobox markup and keyboard model.
/// </summary>
public partial class Combobox : ShadcnFloatingRoot
{
    private readonly List<ComboboxItem> _items = [];
    private readonly List<string> _uncontrolledValues = [];
    private string? _uncontrolledValue;
    private string? _query;
    private string? _filter;
    private bool _highlightOnOpen;
    private DateTime _focusOpenIgnoredUntil;
    private string? _highlightedValue;
    private string? _lastSearch;
    private string? _lastValue;

    /// <summary>Raised when the value or the visible item set changes; items re-render from it.</summary>
    internal event Action? Changed;

    /// <summary>Allows selecting several values (chips).</summary>
    [Parameter]
    public bool Multiple { get; set; }

    /// <summary>Controlled single value.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Single value change callback.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Initial value of an uncontrolled single combobox.</summary>
    [Parameter]
    public string? DefaultValue { get; set; }

    /// <summary>Controlled multiple values.</summary>
    [Parameter]
    public IReadOnlyList<string>? Values { get; set; }

    /// <summary>Multiple values change callback.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<string>> ValuesChanged { get; set; }

    /// <summary>Initial values of an uncontrolled multiple combobox.</summary>
    [Parameter]
    public IReadOnlyList<string>? DefaultValues { get; set; }

    /// <summary>Controlled search text.</summary>
    [Parameter]
    public string? InputValue { get; set; }

    /// <summary>Search text change callback.</summary>
    [Parameter]
    public EventCallback<string?> InputValueChanged { get; set; }

    /// <summary>Highlights the first matching item while filtering.</summary>
    [Parameter]
    public bool AutoHighlight { get; set; }

    /// <summary>Disables the input and every item.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Allows creating values from the typed text. Only meaningful together with
    /// <see cref="Multiple"/>: a single combobox ignores it, like the source's tags input.
    /// </summary>
    [Parameter]
    public bool Creatable { get; set; }

    /// <summary>Format of the create option; <c>{0}</c> is replaced with the candidate value.</summary>
    [Parameter]
    public string CreateLabel { get; set; } = "Create \"{0}\"";

    /// <summary>
    /// Normalizes a created value; return <c>null</c> (or an empty/whitespace string) to reject it.
    /// When absent the trimmed input is used as-is.
    /// </summary>
    [Parameter]
    public Func<string, string?>? OnCreate { get; set; }

    /// <summary>Maximum number of selected values; <c>null</c> means no limit.</summary>
    [Parameter]
    public int? MaxItems { get; set; }

    /// <summary>Separators that split pasted text into several values; <c>[","]</c> by default.</summary>
    [Parameter]
    public IReadOnlyList<string>? Delimiters { get; set; }

    private static readonly string[] DefaultDelimiters = [","];

    /// <inheritdoc />
    protected override string SlotName => "combobox";

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();
        _uncontrolledValue = DefaultValue;
        if (DefaultValues is not null)
        {
            _uncontrolledValues.AddRange(DefaultValues);
        }
    }

    /// <summary>The selected value of a single combobox.</summary>
    public string? SelectedValue => ValueChanged.HasDelegate ? Value : _uncontrolledValue;

    /// <summary>The selected values of a multiple combobox.</summary>
    public IReadOnlyList<string> SelectedValues => ValuesChanged.HasDelegate
        ? Values ?? []
        : _uncontrolledValues;

    /// <summary>The current search text.</summary>
    public string? SearchValue => InputValueChanged.HasDelegate ? InputValue : _query;

    /// <summary>The text shown by the input: the typed query or the selected item's label.</summary>
    public string? InputText => SearchValue ?? (Multiple ? null : TextOf(SelectedValue));

    /// <summary>True when no registered item matches the current query.</summary>
    public bool IsEmpty => !_items.Any(item => Matches(item));

    /// <summary>True when at least one value is selected.</summary>
    public bool HasSelection => Multiple ? SelectedValues.Count > 0 : SelectedValue is not null;

    /// <summary>True when the item value is selected.</summary>
    public bool IsSelected(string? value) => Multiple
        ? SelectedValues.Contains(value ?? string.Empty, StringComparer.Ordinal)
        : string.Equals(SelectedValue, value, StringComparison.Ordinal);

    /// <summary>True when new values may be created from the typed text (multiple, enabled only).</summary>
    public bool CanCreate => Creatable && Multiple && !Disabled;

    /// <summary>The trimmed typed text that would become a new value, or <c>null</c> when empty.</summary>
    public string? CreateCandidate
    {
        get
        {
            var text = SearchValue?.Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }
    }

    /// <summary>True when the selection has reached <see cref="MaxItems"/>.</summary>
    public bool IsAtMaxItems => MaxItems is { } max && SelectedValues.Count >= max;

    /// <summary>True when the create option is rendered in the empty state.</summary>
    public bool IsCreateVisible => CanCreate && IsEmpty && !IsAtMaxItems && !HasValue(CreateCandidate);

    /// <summary>The text of the create option, built from <see cref="CreateLabel"/>.</summary>
    public string CreateText =>
        string.Format(CultureInfo.CurrentCulture, CreateLabel, CreateCandidate ?? string.Empty);

    /// <summary>True when <paramref name="value"/> is already selected (ordinal comparison).</summary>
    public bool HasValue(string? value) =>
        value is not null && SelectedValues.Contains(value, StringComparer.Ordinal);

    /// <summary>The label of the selected value, or <c>null</c>.</summary>
    public string? TextOf(string? value) =>
        value is null ? null : _items.FirstOrDefault(item => string.Equals(item.Value, value, StringComparison.Ordinal))?.Text ?? value;

    /// <summary>True when the item matches the current query.</summary>
    public bool Matches(ComboboxItem item)
    {
        // The filter is a snapshot of the query, not the query itself: selecting an item clears the
        // input while the popup is still playing its exit animation, and the list must not re-expand
        // under the user during those 100 ms.
        var query = _filter;
        return string.IsNullOrWhiteSpace(query)
            || (item.Text ?? item.Value ?? string.Empty).Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>True when the item is the keyboard highlight.</summary>
    public bool IsHighlighted(ComboboxItem item) =>
        !string.IsNullOrEmpty(_highlightedValue) && string.Equals(_highlightedValue, item.Value, StringComparison.Ordinal);

    internal void Register(ComboboxItem item)
    {
        if (_items.Contains(item))
        {
            return;
        }

        _items.Add(item);
        if (AutoHighlight || _highlightOnOpen)
        {
            if (_highlightedValue is null)
            {
                _highlightedValue = VisibleEnabledItems().FirstOrDefault()?.Value;
                _highlightOnOpen = false;
            }
        }

        Changed?.Invoke();
        _ = InvokeAsync(StateHasChanged);
    }

    internal void Unregister(ComboboxItem item) => _items.Remove(item);

    /// <summary>Updates the search text and filters the list.</summary>
    public async Task SetInputValueAsync(string? value)
    {
        if (InputValueChanged.HasDelegate)
        {
            InputValue = value;
        }
        else
        {
            _query = value;
        }

        _lastSearch = value;
        _filter = value;
        if (AutoHighlight)
        {
            _highlightedValue = VisibleEnabledItems().FirstOrDefault()?.Value;
            _highlightOnOpen = _highlightedValue is null;
        }

        Changed?.Invoke();
        await InputValueChanged.InvokeAsync(value);
        await ShowAsyncIfClosedAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Opens the list from a focus event.</summary>
    public Task OpenFromFocusAsync()
    {
        // Closing the list returns focus to the input. That focus must not reopen it: the panel
        // would remount in the same frame the exit animation unmounts it, and the popup visibly
        // flickers back for one frame. Only a deliberate focus (Tab) or a click opens the list.
        if (DateTime.UtcNow < _focusOpenIgnoredUntil)
        {
            return Task.CompletedTask;
        }

        return OpenFromInputAsync();
    }

    /// <summary>Opens the list and highlights the first enabled item when <see cref="AutoHighlight"/> is set.</summary>
    /// <param name="highlightFirst">Highlights the first enabled item even without <see cref="AutoHighlight"/> (keyboard open).</param>
    public async Task OpenFromInputAsync(bool highlightFirst = false)
    {
        if (Disabled)
        {
            return;
        }

        // Base UI clears the input when the popup opens, so the full list is available again.
        // Only do it when the popup was closed: a click inside an already open popup must not
        // wipe what the user typed.
        if (!IsOpen)
        {
            await ResetSearchAsync();
            _highlightOnOpen = AutoHighlight || highlightFirst;
        }

        await ShowAsync();
        if ((AutoHighlight || highlightFirst) && _highlightedValue is null)
        {
            _highlightedValue = VisibleEnabledItems().FirstOrDefault()?.Value;
            _highlightOnOpen = _highlightedValue is null;
            Changed?.Invoke();
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Selects an item (single closes, multiple toggles and stays open).</summary>
    internal async Task SelectItemAsync(ComboboxItem item)
    {
        if (item.Disabled)
        {
            return;
        }

        if (Multiple)
        {
            var next = SelectedValues.ToList();
            if (!next.Remove(item.Value ?? string.Empty))
            {
                if (IsAtMaxItems)
                {
                    return;
                }

                next.Add(item.Value ?? string.Empty);
            }

            if (ValuesChanged.HasDelegate)
            {
                Values = next;
            }
            else
            {
                _uncontrolledValues.Clear();
                _uncontrolledValues.AddRange(next);
            }

            _query = null;
            _filter = null;
            if (InputValueChanged.HasDelegate)
            {
                InputValue = null;
                await InputValueChanged.InvokeAsync(null);
            }

            _highlightedValue = null;
            Changed?.Invoke();
            await ValuesChanged.InvokeAsync(next);
            await InvokeAsync(StateHasChanged);
            return;
        }

        if (ValueChanged.HasDelegate)
        {
            Value = item.Value;
        }
        else
        {
            _uncontrolledValue = item.Value;
        }

        if (InputValueChanged.HasDelegate)
        {
            InputValue = null;
            await InputValueChanged.InvokeAsync(null);
        }
        else
        {
            // The selected label is rendered by InputText from SelectedValue. The filter snapshot
            // stays untouched so the closing list keeps its size; ResetSearchAsync clears it when
            // the popup is opened again.
            _query = null;
        }

        _highlightedValue = null;
        Changed?.Invoke();
        await ValueChanged.InvokeAsync(item.Value);

        // Closing returns focus to the input; that focus must not reopen the list.
        _focusOpenIgnoredUntil = DateTime.UtcNow.AddMilliseconds(CloseAnimationMilliseconds + 500);
        await CloseAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Clears the selection and the search text.</summary>
    public async Task ClearAsync()
    {
        if (Multiple)
        {
            _uncontrolledValues.Clear();
            if (ValuesChanged.HasDelegate)
            {
                Values = [];
            }

            await ValuesChanged.InvokeAsync([]);
        }
        else
        {
            _uncontrolledValue = null;
            if (ValueChanged.HasDelegate)
            {
                Value = null;
            }

            await ValueChanged.InvokeAsync(null);
        }

        _query = null;
        _filter = null;
        if (InputValueChanged.HasDelegate)
        {
            InputValue = null;
            await InputValueChanged.InvokeAsync(null);
        }

        _highlightedValue = null;
        Changed?.Invoke();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Removes one value from a multiple combobox (chip remove button).</summary>
    public async Task RemoveValueAsync(string? value)
    {
        if (!Multiple || value is null)
        {
            return;
        }

        var next = SelectedValues.Where(item => !string.Equals(item, value, StringComparison.Ordinal)).ToArray();
        if (ValuesChanged.HasDelegate)
        {
            Values = next;
        }
        else
        {
            _uncontrolledValues.Clear();
            _uncontrolledValues.AddRange(next);
        }

        Changed?.Invoke();
        await ValuesChanged.InvokeAsync(next);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>True when <paramref name="text"/> contains one of the configured <see cref="Delimiters"/>.</summary>
    public bool ContainsDelimiter(string? text) =>
        !string.IsNullOrEmpty(text)
        && EffectiveDelimiters.Any(delimiter => !string.IsNullOrEmpty(delimiter)
            && text.Contains(delimiter, StringComparison.Ordinal));

    /// <summary>Splits delimited text into trimmed, non-empty candidates.</summary>
    public IReadOnlyList<string> SplitValues(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var delimiters = EffectiveDelimiters.Where(delimiter => !string.IsNullOrEmpty(delimiter)).ToArray();
        string[] parts = delimiters.Length == 0
            ? [text]
            : text.Split(delimiters, StringSplitOptions.None);
        return parts.Select(part => part.Trim()).Where(part => part.Length > 0).ToArray();
    }

    /// <summary>Adds pasted text split by the delimiters; true when at least one value was added.</summary>
    public Task<bool> AddPastedTextAsync(string? text)
    {
        var values = SplitValues(text);
        return values.Count == 0 ? Task.FromResult(false) : AddCreatedValuesAsync(values);
    }

    /// <summary>
    /// Creates the given values: trims them, applies <see cref="OnCreate"/>, drops rejected and
    /// duplicate (ordinal) values, respects <see cref="MaxItems"/> and notifies once per call.
    /// </summary>
    /// <returns>True when at least one value was added.</returns>
    public async Task<bool> AddCreatedValuesAsync(IEnumerable<string?> values)
    {
        if (!CanCreate || values is null)
        {
            return false;
        }

        var next = SelectedValues.ToList();
        var added = false;
        foreach (var raw in values)
        {
            if (IsAtMaxItemsFor(next))
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var candidate = raw.Trim();
            var normalized = OnCreate is null ? candidate : OnCreate(candidate);
            if (string.IsNullOrWhiteSpace(normalized) || next.Contains(normalized, StringComparer.Ordinal))
            {
                continue;
            }

            next.Add(normalized);
            added = true;
        }

        if (!added)
        {
            return false;
        }

        await CommitValuesAsync(next);
        return true;
    }

    /// <summary>Creates a value from the current input text (Enter or a create-option click).</summary>
    public Task<bool> CreateFromInputAsync() =>
        CreateCandidate is { } candidate ? AddCreatedValuesAsync([candidate]) : Task.FromResult(false);

    /// <summary>
    /// Handles Enter in a creatable input: selects an exact match, otherwise creates the typed text.
    /// Without <see cref="Creatable"/> it selects the keyboard highlight, like before.
    /// </summary>
    public async Task SubmitInputAsync()
    {
        if (CanCreate && CreateCandidate is { } candidate)
        {
            var exact = _items.FirstOrDefault(item => !item.Disabled && Matches(item)
                && (string.Equals(item.Value, candidate, StringComparison.Ordinal)
                    || string.Equals(item.TextValue, candidate, StringComparison.Ordinal)));
            if (exact is not null)
            {
                if (IsSelected(exact.Value))
                {
                    await ResetSearchAsync();
                }
                else
                {
                    await SelectItemAsync(exact);
                }

                return;
            }

            // A rejected or duplicate value keeps the input, so the user can correct it.
            await CreateFromInputAsync();
            return;
        }

        await SelectHighlightedAsync();
    }

    /// <summary>Removes the last selected value (Backspace in an empty creatable input).</summary>
    public async Task RemoveLastValueAsync()
    {
        var values = SelectedValues;
        if (!Multiple || values.Count == 0)
        {
            return;
        }

        await RemoveValueAsync(values[^1]);
    }

    private IReadOnlyList<string> EffectiveDelimiters =>
        Delimiters is { Count: > 0 } ? Delimiters : DefaultDelimiters;

    private bool IsAtMaxItemsFor(IReadOnlyCollection<string> values) =>
        MaxItems is { } max && values.Count >= max;

    /// <summary>Stores the next set of values and clears the typed text; notifies exactly once.</summary>
    private async Task CommitValuesAsync(IReadOnlyList<string> next)
    {
        if (ValuesChanged.HasDelegate)
        {
            Values = next;
        }
        else
        {
            _uncontrolledValues.Clear();
            _uncontrolledValues.AddRange(next);
        }

        _query = null;
        _filter = null;
        _highlightedValue = null;
        _highlightOnOpen = false;
        if (InputValueChanged.HasDelegate)
        {
            InputValue = null;
            await InputValueChanged.InvokeAsync(null);
        }

        Changed?.Invoke();
        await ValuesChanged.InvokeAsync(next);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Moves the keyboard highlight through the matching enabled items.</summary>
    public async Task MoveHighlightAsync(int delta)
    {
        var visible = VisibleEnabledItems().ToList();
        if (visible.Count == 0)
        {
            return;
        }

        var index = visible.FindIndex(item => string.Equals(item.Value, _highlightedValue, StringComparison.Ordinal));
        if (index < 0)
        {
            index = 0;
        }
        else
        {
            index = (index + delta + visible.Count) % visible.Count;
        }

        _highlightedValue = visible[index].Value;
        Changed?.Invoke();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Highlights the first/last matching enabled item (Home/End).</summary>
    public async Task MoveHighlightToEdgeAsync(bool last)
    {
        var visible = VisibleEnabledItems().ToList();
        if (visible.Count == 0)
        {
            return;
        }

        _highlightedValue = visible[last ? visible.Count - 1 : 0].Value;
        Changed?.Invoke();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Selects the highlighted item (Enter).</summary>
    public Task SelectHighlightedAsync()
    {
        var item = VisibleEnabledItems().FirstOrDefault(candidate =>
            string.Equals(candidate.Value, _highlightedValue, StringComparison.Ordinal));
        return item is null ? Task.CompletedTask : SelectItemAsync(item);
    }

    /// <summary>Closes the list (Escape/Tab).</summary>
    public Task DismissAsync()
    {
        _focusOpenIgnoredUntil = DateTime.UtcNow.AddMilliseconds(CloseAnimationMilliseconds + 500);
        return CloseAsync();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        var search = SearchValue;
        var selected = Multiple ? string.Join('\u001f', SelectedValues) : SelectedValue;
        if (string.Equals(_lastSearch, search, StringComparison.Ordinal)
            && string.Equals(_lastValue, selected, StringComparison.Ordinal))
        {
            return;
        }

        _lastSearch = search;
        _lastValue = selected;
        Changed?.Invoke();
    }

    private IEnumerable<ComboboxItem> VisibleEnabledItems() =>
        _items.Where(item => !item.Disabled && Matches(item));

    /// <summary>Clears the typed query and the filter snapshot; the input falls back to the label.</summary>
    private async Task ResetSearchAsync()
    {
        if (string.IsNullOrEmpty(SearchValue) && _filter is null)
        {
            return;
        }

        _query = null;
        _filter = null;
        _highlightedValue = null;
        if (InputValueChanged.HasDelegate)
        {
            InputValue = null;
            await InputValueChanged.InvokeAsync(null);
        }

        Changed?.Invoke();
    }

    private async Task ShowAsyncIfClosedAsync()
    {
        if (!IsOpen && !Disabled)
        {
            await ShowAsync();
        }
    }
}
