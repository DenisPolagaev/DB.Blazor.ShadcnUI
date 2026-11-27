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
