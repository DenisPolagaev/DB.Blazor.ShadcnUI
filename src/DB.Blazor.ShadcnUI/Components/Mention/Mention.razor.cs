using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Mention</c> (Dice): a textarea with an <c>@</c>-triggered suggestion list, caret
/// detection, local or asynchronous filtering and keyboard selection.
/// </summary>
/// <remarks>
/// <para>
/// The component is data-driven: supply <see cref="Items"/> for a local list or
/// <see cref="Provider"/> for a server search. Typing <see cref="Trigger"/> at a word boundary opens
/// the menu; the text between the trigger and the end of the value is the search term. Picking a
/// suggestion inserts <c>@label </c>, raises <see cref="ValueChanged"/> and keeps focus in the
/// textarea.
/// </para>
/// <para>
/// The caret is read from the bound value rather than from the DOM: Blazor's input events do not
/// carry <c>selectionStart</c>, and the library ships no browser module that could read it. When the
/// value is edited at the end — the normal compose path — detection, positioning and insertion are
/// exact; editing in the middle of a long value is detected from the last trigger token.
/// </para>
/// </remarks>
public partial class Mention : ShadcnComponent
{
    private readonly HashSet<string> _mentionedIds = new(StringComparer.Ordinal);
    private readonly string _listId = ShadcnId.New("mention-list");
    private ElementReference _input;
    private string _text = string.Empty;
    private string? _valueReference;
    private bool _hasValueReference;
    private bool _open;
    private bool _loading;
    private string _query = string.Empty;
    private int _triggerIndex = -1;
    private int _highlighted = -1;
    private int _caretLine;
    private int _caretColumn;
    private int _loadVersion;
    private bool _suppressNextInput;
    private IReadOnlyList<MentionItem> _items = [];
    private IReadOnlyList<MentionItem>? _itemsReference;

    /// <summary>The controlled text of the textarea. Use <c>@bind-Value</c>.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Raised with the new text after typing or after a mention is inserted.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>The local suggestion list; ignored when <see cref="Provider"/> is set.</summary>
    [Parameter]
    public IReadOnlyList<MentionItem>? Items { get; set; }

    /// <summary>
    /// Replaces the default contains-match of <see cref="Items"/>; receives the full list and the
    /// text after the trigger and returns the suggestions to render.
    /// </summary>
    [Parameter]
    public Func<IReadOnlyList<MentionItem>, string, IReadOnlyList<MentionItem>>? Filter { get; set; }

    /// <summary>
    /// Asynchronous search invoked with the text after the trigger. The call is debounced by
    /// <see cref="DebounceMilliseconds"/>; a stale response is discarded.
    /// </summary>
    [Parameter]
    public Func<string, Task<IReadOnlyList<MentionItem>>>? Provider { get; set; }

    /// <summary>The character (or string) that opens the menu; <c>@</c> by default.</summary>
    [Parameter]
    public string Trigger { get; set; } = "@";

    /// <summary>How many characters must follow the trigger before the menu opens (zero by default).</summary>
    [Parameter]
    public int MinChars { get; set; }

    /// <summary>The maximum number of suggestions rendered; zero hides every suggestion.</summary>
    [Parameter]
    public int MaxSuggestions { get; set; } = 8;

    /// <summary>Debounce applied to <see cref="Provider"/>, in milliseconds.</summary>
    [Parameter]
    public int DebounceMilliseconds { get; set; } = 250;

    /// <summary>Placeholder of the textarea.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Native <c>name</c>, for plain form posts.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Disables the textarea and the menu.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Makes the textarea read-only and keeps the menu closed.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Accessible name of the textarea; localizes to "Mention" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Explicit id of the textarea; needed by a <c>FieldLabel For</c>.</summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>Marks the textarea <c>required</c> and <c>aria-required</c>.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>The textarea's <c>autocomplete</c>; omitted by default.</summary>
    [Parameter]
    public string? AutoComplete { get; set; }

    /// <summary>Expression for validation messages and <c>aria-invalid</c> inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<string?>>? Expression { get; set; }

    /// <summary>Alias of <see cref="Expression"/>, matching the other form-bound components.</summary>
    [Parameter]
    public Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>Replaces the default avatar/icon + label + description content of a suggestion.</summary>
    [Parameter]
    public RenderFragment<MentionItem>? ItemTemplate { get; set; }

    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <inheritdoc />
    protected override string SlotName => "mention";

    /// <summary>The ids of the suggestions picked since the last reset.</summary>
    public IReadOnlyList<string> SelectedItemIds => [.. _mentionedIds];

    /// <summary>The suggestions currently rendered (after filtering and <see cref="MaxSuggestions"/>).</summary>
    public IReadOnlyList<MentionItem> VisibleItems => _items;

    /// <summary>True when the suggestion list is open.</summary>
    public bool IsOpen => _open;

    /// <summary>True when the bound <see cref="Expression"/> currently has validation messages.</summary>
    public bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, ValueExpression ?? Expression);

    private string EffectiveTrigger => string.IsNullOrEmpty(Trigger) ? "@" : Trigger;

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Mention");

    private string? ActiveDescendant =>
        _open && _highlighted >= 0 && _highlighted < _items.Count
            ? ItemId(_highlighted)
            : null;

    private string? Classes => MergeClass("cn-mention relative flex w-full flex-col");

    /// <summary>Splatted root attributes with the explicit <c>Class</c>/<c>Style</c> winning.</summary>
    private IReadOnlyDictionary<string, object>? RootAttributes => FormAttributeSplat.Root(AdditionalAttributes);

    private string InputClasses =>
        "cn-mention-input flex min-h-16 w-full resize rounded-md border border-input bg-transparent px-3 py-2 text-sm shadow-xs outline-none transition-colors placeholder:text-muted-foreground focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50";

    private string ContentClasses =>
        "cn-mention-content absolute z-50 flex max-h-64 w-80 max-w-full flex-col overflow-y-auto rounded-md border bg-popover p-1 text-popover-foreground shadow-md transition-opacity";

    private string PositionStyle
    {
        get
        {
            var top = 26 + (_caretLine * 20);
            var left = Math.Min(12 + (_caretColumn * 7.2), 240);
            return string.Create(
                CultureInfo.InvariantCulture,
                $"top: {top}px; left: {left:0}px;");
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!_hasValueReference || !string.Equals(_valueReference, Value, StringComparison.Ordinal))
        {
            _hasValueReference = true;
            _valueReference = Value;
            _text = Value ?? string.Empty;
        }

        if (Provider is null && _open)
        {
            if (!ReferenceEquals(_itemsReference, Items))
            {
                _itemsReference = Items;
                RefreshLocalItems();
            }
        }
    }

    /// <summary>Opens the menu programmatically for the current value.</summary>
    public async Task RefreshAsync()
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        await UpdateTriggerStateAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Closes the suggestion list without touching the value.</summary>
    public void Close()
    {
        _open = false;
        _loading = false;
        _query = string.Empty;
        _highlighted = -1;
        _loadVersion++;
    }

    /// <summary>
    /// Leaving the field dismisses the popup: it is absolutely positioned over the page, so an
    /// abandoned suggestion list must not keep floating over other controls. Option items cancel
    /// their mousedown, so picking one does not blur the textarea first.
    /// </summary>
    private void HandleBlurAsync()
    {
        if (!_open)
        {
            return;
        }

        Close();
        StateHasChanged();
    }

    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        if (_suppressNextInput)
        {
            _suppressNextInput = false;
            return;
        }

        _text = args.Value?.ToString() ?? string.Empty;
        await NotifyValueChangedAsync();
        await UpdateTriggerStateAsync();
        await InvokeAsync(StateHasChanged);
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        if (!_open)
        {
            if (args.Key == "Escape")
            {
                Close();
                await InvokeAsync(StateHasChanged);
            }

            return;
        }

        switch (args.Key)
        {
            case "ArrowDown":
                MoveHighlight(1);
                break;
            case "ArrowUp":
                MoveHighlight(-1);
                break;
            case "Enter":
            case "Tab":
                if (_highlighted >= 0 && _highlighted < _items.Count && !_items[_highlighted].Disabled)
                {
                    // Enter inserts a newline before the server round trip ends; ignore that
                    // follow-up input. Tab only moves focus, so it must not swallow the next key.
                    _suppressNextInput = args.Key == "Enter";
                    await SelectItemAsync(_highlighted);
                    return;
                }

                break;
            case "Escape":
                Close();
                break;
            default:
                return;
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task SelectItemAsync(int index)
    {
        if (index < 0 || index >= _items.Count)
        {
            return;
        }

        var item = _items[index];
        if (item.Disabled)
        {
            return;
        }

        var trigger = EffectiveTrigger;
        var before = _triggerIndex >= 0 && _triggerIndex <= _text.Length
            ? _text[.._triggerIndex]
            : _text;
        _text = $"{before}{trigger}{item.Label} ";
        _mentionedIds.Add(item.Id);

        await NotifyValueChangedAsync();
        Close();
        await InvokeAsync(StateHasChanged);
        await FocusInputAsync();
    }

    private async Task NotifyValueChangedAsync()
    {
        await ValueChanged.InvokeAsync(_text);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression ?? Expression);
    }

    private async Task UpdateTriggerStateAsync()
    {
        var trigger = EffectiveTrigger;
        var index = FindTriggerIndex(trigger);
        if (index < 0)
        {
            Close();
            return;
        }

        var query = _text[(index + trigger.Length)..];
        if (query.Length < Math.Max(0, MinChars))
        {
            Close();
            return;
        }

        _triggerIndex = index;
        _query = query;
        _open = true;
        UpdateCaret(index + trigger.Length);

        if (Provider is not null)
        {
            await LoadProviderItemsAsync(query);
            return;
        }

        _itemsReference = Items;
        RefreshLocalItems();
    }

    private async Task LoadProviderItemsAsync(string query)
    {
        var version = ++_loadVersion;
        _loading = true;
        _items = [];
        _highlighted = -1;
        await InvokeAsync(StateHasChanged);

        try
        {
            if (DebounceMilliseconds > 0)
            {
                await Task.Delay(DebounceMilliseconds);
            }

            if (version != _loadVersion || !_open || !string.Equals(_query, query, StringComparison.Ordinal))
            {
                return;
            }

            var result = await Provider!(query) ?? [];
            if (version != _loadVersion || !_open)
            {
                return;
            }

            _items = result.Take(Math.Max(0, MaxSuggestions)).ToArray();
        }
        catch (Exception)
        {
            // A failed provider renders as an empty list; the consumer owns reporting the failure.
            _items = [];
        }
        finally
        {
            if (version == _loadVersion)
            {
                _loading = false;
                _highlighted = FirstEnabledIndex(_items);
            }
        }

        await InvokeAsync(StateHasChanged);
    }

    private void RefreshLocalItems()
    {
        var query = _query;
        var source = Items ?? [];
        var filtered = Filter is not null
            ? Filter(source, query)
            : string.IsNullOrEmpty(query)
                ? source
                : source.Where(item =>
                    item.Label.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || (item.Description?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
                    || item.Id.Contains(query, StringComparison.OrdinalIgnoreCase));

        _items = filtered.Take(Math.Max(0, MaxSuggestions)).ToArray();
        _highlighted = FirstEnabledIndex(_items);
        _loading = false;
        _loadVersion++;
    }

    private void MoveHighlight(int delta)
    {
        if (_items.Count == 0)
        {
            _highlighted = -1;
            return;
        }

        var index = _highlighted;
        for (var step = 0; step < _items.Count; step++)
        {
            index = ((index + delta) % _items.Count + _items.Count) % _items.Count;
            if (!_items[index].Disabled)
            {
                _highlighted = index;
                return;
            }
        }
    }

    private int FindTriggerIndex(string trigger)
    {
        var searchEnd = _text.Length;
        while (searchEnd >= 0)
        {
            var index = searchEnd >= _text.Length
                ? _text.LastIndexOf(trigger, StringComparison.Ordinal)
                : _text.LastIndexOf(trigger, Math.Max(0, searchEnd - 1), StringComparison.Ordinal);

            if (index < 0)
            {
                return -1;
            }

            var suffix = _text[(index + trigger.Length)..];
            if (IsWordBoundary(index) && !suffix.Any(char.IsWhiteSpace))
            {
                return index;
            }

            if (index == 0)
            {
                return -1;
            }

            searchEnd = index;
        }

        return -1;
    }

    private bool IsWordBoundary(int index) =>
        index == 0
        || (!char.IsLetterOrDigit(_text[index - 1]) && _text[index - 1] != '_');

    private void UpdateCaret(int caret)
    {
        var prefix = _text[..Math.Clamp(caret, 0, _text.Length)];
        _caretLine = prefix.Count(character => character == '\n');
        var lastNewLine = prefix.LastIndexOf('\n');
        _caretColumn = prefix.Length - lastNewLine - 1;
    }

    private async Task FocusInputAsync()
    {
        try
        {
            await _input.FocusAsync();
        }
        catch (InvalidOperationException)
        {
            // The element was removed by the consumer between the render and the focus call.
        }
        catch (JSDisconnectedException)
        {
            // The circuit disconnected while the user was composing.
        }
    }

    private static int FirstEnabledIndex(IReadOnlyList<MentionItem> items)
    {
        for (var index = 0; index < items.Count; index++)
        {
            if (!items[index].Disabled)
            {
                return index;
            }
        }

        return items.Count == 0 ? -1 : 0;
    }

    private static bool IsImageUrl(string value) =>
        value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("/", StringComparison.Ordinal);

    private string ItemId(int index) => $"{_listId}-{index.ToString(CultureInfo.InvariantCulture)}";

    private string ItemClasses(int index, bool disabled)
    {
        var classes = "cn-mention-item flex w-full cursor-default items-center gap-2 rounded-sm px-2 py-1.5 text-sm outline-none transition-colors";
        classes += index == _highlighted
            ? " bg-accent text-accent-foreground"
            : string.Empty;
        classes += disabled ? " pointer-events-none opacity-50" : " hover:bg-accent/60";
        return classes;
    }

    private static string AvatarClasses =>
        "inline-flex size-6 shrink-0 items-center justify-center overflow-hidden rounded-full bg-muted text-xs font-medium text-muted-foreground";
}
