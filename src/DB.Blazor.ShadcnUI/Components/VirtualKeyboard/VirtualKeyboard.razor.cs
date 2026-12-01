using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui-styled virtual keyboard for kiosk, touch and HMI scenarios. It renders the Radzen
/// key layout/metrics (a digit row, three letter rows and a control row, with a 2.75rem key box)
/// while using the library's own tokens and <c>data-slot</c> contract.
/// </summary>
/// <remarks>
/// <para>
/// A key press inserts the key text at the attached input's caret, or appends to <see cref="Value"/>
/// when no target is attached. The caret-aware edit runs in <c>wwwroot/dp-virtual-keyboard.js</c>;
/// when the module is unavailable (prerender, WebAssembly host without the asset) the component
/// falls back to a pure-C# append/backspace so the model still moves.
/// </para>
/// <para>
/// <see cref="Shift"/> and <see cref="CapsLock"/> are latching modifiers, exactly like a mobile
/// keyboard. <see cref="Control"/> and <see cref="Alt"/> are sticky one-shot modifiers: they arm
/// the next key (so a host can implement Ctrl+C style shortcuts through <see cref="OnKey"/>) and
/// then reset. Characters are not inserted while Ctrl or Alt is armed.
/// </para>
/// <para>
/// Keyboard users navigate the key grid with the arrow keys, press the focused key with Enter or
/// Space and close the panel with Escape. The focused key carries the roving <c>tabindex="0"</c>,
/// and every key exposes an <c>aria-label</c>; toggles also expose <c>aria-pressed</c>.
/// </para>
/// </remarks>
public partial class VirtualKeyboard : ShadcnComponent, IAsyncDisposable
{
    /// <summary>The ES module that edits the attached input at its caret.</summary>
    internal const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-virtual-keyboard.js";

    private readonly List<KeyCap> _keys = [];
    private readonly List<List<KeyCap>> _rows = [];

    private IJSObjectReference? _module;
    private ElementReference _root;
    private VirtualKeyboardLayout _builtLayout = (VirtualKeyboardLayout)(-1);
    private int _activeIndex;
    private int _caret = -1;
    private long _lastKeyboardPressAt = -1;
    private int _lastKeyboardPressIndex = -1;
    private bool _internalOpen;
    private bool _lastSeenOpen;
    private bool _inlineDismissed;
    private bool _panelRendered;
    private string? _announcement;

    /// <summary>The key set to render.</summary>
    [Parameter]
    public VirtualKeyboardLayout Layout { get; set; } = VirtualKeyboardLayout.Qwerty;

    /// <summary>
    /// An input/textarea to edit at its caret. Takes precedence over <see cref="TargetId"/>;
    /// when neither is set the keyboard edits its own <see cref="Value"/>.
    /// </summary>
    [Parameter]
    public ElementReference? Target { get; set; }

    /// <summary>The id of the input/textarea to edit when <see cref="Target"/> is not set.</summary>
    [Parameter]
    public string? TargetId { get; set; }

    /// <summary>
    /// Controlled visibility for the floating panel. Ignored while <see cref="Inline"/> is set;
    /// pair it with <see cref="OpenChanged"/> (<c>@bind-Open</c>).
    /// </summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Raised when the panel opens or closes (<c>@bind-Open</c>).</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>Renders the keyboard in the document flow instead of a fixed bottom panel.</summary>
    [Parameter]
    public bool Inline { get; set; }

    /// <summary>Shows the panel's close button; <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowClose { get; set; } = true;

    /// <summary>Disables every key and prevents the panel from opening.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Keeps navigation and modifiers interactive but never changes the value.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>The accessible name of the keyboard panel; localised when omitted.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Two-way bound text edited by the keyboard (<c>@bind-Value</c>).</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Raised after a key changed <see cref="Value"/>.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>
    /// Raised for every accepted key, including modifiers, caret keys and keys that were handled
    /// without changing the text. <see cref="VirtualKeyboardKeyEventArgs.Value"/> already contains
    /// the post-press value.
    /// </summary>
    [Parameter]
    public EventCallback<VirtualKeyboardKeyEventArgs> OnKey { get; set; }

    /// <summary>The JS runtime used by the caret-aware target editor.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    private bool IsOpen => OpenChanged.HasDelegate ? Open : _internalOpen;

    private string StatusId => $"{ElementId}-status";

    private bool ShowPanel => Inline ? !_inlineDismissed : IsOpen;

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Virtual keyboard");

    private bool HasTarget =>
        (Target is { } target && !string.IsNullOrEmpty(target.Id)) ||
        !string.IsNullOrWhiteSpace(TargetId);

    private object TargetReference =>
        Target is { } target && !string.IsNullOrEmpty(target.Id) ? target : TargetId!;

    private int EffectiveCaret
    {
        get
        {
            var length = Value?.Length ?? 0;
            return _caret < 0 || _caret > length ? length : _caret;
        }
    }

    private bool Shift { get; set; }

    private bool CapsLock { get; set; }

    private bool Control { get; set; }

    private bool Alt { get; set; }

    private string LayoutName => Layout switch
    {
        VirtualKeyboardLayout.Azerty => "AZERTY",
        VirtualKeyboardLayout.Qwertz => "QWERTZ",
        VirtualKeyboardLayout.Numeric => "Numeric",
        VirtualKeyboardLayout.Phone => "Phone",
        _ => "QWERTY",
    };

    private string? RootClasses => MergeClass(Cx(
        "cn-virtual-keyboard w-full",
        Inline
            ? "inline-block"
            : Cx("fixed inset-x-0 bottom-0 z-50 flex justify-center p-2", ShowPanel ? null : "hidden")));

    private string? PanelClasses => Cx(
        "cn-virtual-keyboard-panel flex w-full max-w-3xl flex-col gap-2 rounded-xl border bg-popover p-2",
        "text-popover-foreground shadow-lg select-none",
        Disabled ? "opacity-60" : null);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();
        BuildLayout();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (_builtLayout != Layout)
        {
            BuildLayout();
        }

        if (!OpenChanged.HasDelegate && Open != _lastSeenOpen)
        {
            _internalOpen = Open;
        }

        if (Open)
        {
            _internalOpen = true;
            _inlineDismissed = false;
        }

        _lastSeenOpen = Open;

        var length = Value?.Length ?? 0;
        if (_caret < 0 || _caret > length)
        {
            _caret = length;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        var shouldAttach = ShowPanel && !_panelRendered && !Inline;
        var shouldDetach = !ShowPanel && _panelRendered && !Inline;
        _panelRendered = ShowPanel;

        if (!shouldAttach && !shouldDetach)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                return;
            }

            if (shouldAttach)
            {
                // The panel is pinned to the viewport edge: reserve its height and keep the bound
                // target clickable.
                await ShadcnJs.InvokeVoidAsync(_module, "attachPanel", _root, TargetReference);
            }
            else
            {
                await ShadcnJs.InvokeVoidAsync(_module, "detachPanel", _root);
            }
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException
            or JSDisconnectedException or ObjectDisposedException)
        {
            // Prerendering has no layout to scroll; the panel still opens at the viewport edge.
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_module is null)
        {
            return;
        }

        try
        {
            if (_panelRendered && !Inline)
            {
                await ShadcnJs.InvokeVoidAsync(_module, "detachPanel", _root);
            }

            await _module.DisposeAsync();
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException
            or ObjectDisposedException or InvalidOperationException)
        {
            // A torn-down circuit or prerendered page has nothing to release.
        }
    }

    /// <summary>Opens the floating panel. A disabled keyboard stays closed.</summary>
    public Task OpenAsync() => SetOpenAsync(true);

    /// <summary>Closes the floating panel and hides an inline keyboard until it is reopened.</summary>
    public Task CloseAsync() => SetOpenAsync(false);

    /// <summary>Toggles the floating panel (or the inline visibility).</summary>
    public Task ToggleAsync() => SetOpenAsync(!ShowPanel);

    /// <summary>
    /// Moves the caret of the attached target by <paramref name="offset"/> characters. Public so a
    /// host can keep the keyboard in sync with a native click/selection.
    /// </summary>
    /// <param name="offset">Negative for left, positive for right.</param>
    public async Task MoveCaretAsync(int offset)
    {
        if (Disabled)
        {
            return;
        }

        var length = Value?.Length ?? 0;
        _caret = Math.Clamp(EffectiveCaret + offset, 0, length);
        var insertion = await InvokeTargetAsync("moveCaretBy", offset);
        if (insertion is not null)
        {
            _caret = Math.Clamp(insertion.Caret, 0, length);
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task SetOpenAsync(bool value)
    {
        if (Disabled && value)
        {
            return;
        }

        _internalOpen = value;
        if (Inline)
        {
            _inlineDismissed = !value;
        }

        if (OpenChanged.HasDelegate)
        {
            Open = value;
        }

        await InvokeAsync(StateHasChanged);
        await OpenChanged.InvokeAsync(value);
    }

    private async Task PressAsync(int index)
    {
        if (Disabled || index < 0 || index >= _keys.Count)
        {
            return;
        }

        var key = _keys[index];
        if (ReadOnly && IsTextChanging(key.Kind))
        {
            return;
        }

        _activeIndex = index;
        _announcement = $"{DisplayLabel(key)} pressed";

        switch (key.Kind)
        {
            case VirtualKeyboardKeyKind.Shift:
                Shift = !Shift;
                break;
            case VirtualKeyboardKeyKind.CapsLock:
                CapsLock = !CapsLock;
                break;
            case VirtualKeyboardKeyKind.Control:
                Control = !Control;
                break;
            case VirtualKeyboardKeyKind.Alt:
                Alt = !Alt;
                break;
            case VirtualKeyboardKeyKind.Escape:
                await CloseAsync();
                break;
            case VirtualKeyboardKeyKind.Backspace:
                await DeleteBackwardAsync();
                break;
            case VirtualKeyboardKeyKind.Clear:
                await ClearAsync();
                break;
            case VirtualKeyboardKeyKind.ArrowLeft:
                await MoveCaretCoreAsync(-1, 0);
                break;
            case VirtualKeyboardKeyKind.ArrowRight:
                await MoveCaretCoreAsync(1, 0);
                break;
            case VirtualKeyboardKeyKind.ArrowUp:
                await MoveCaretCoreAsync(0, -1);
                break;
            case VirtualKeyboardKeyKind.ArrowDown:
                await MoveCaretCoreAsync(0, 1);
                break;
            default:
                if (!ReadOnly && !Control && !Alt && ResolveText(key) is { } text)
                {
                    await InsertAsync(text);
                }

                break;
        }

        await RaiseKeyAsync(key);

        if (key.Kind is not (VirtualKeyboardKeyKind.Shift or VirtualKeyboardKeyKind.CapsLock
            or VirtualKeyboardKeyKind.Control or VirtualKeyboardKeyKind.Alt))
        {
            // Ctrl/Alt are one-shot: a shortcut key consumes them, exactly like a physical keyboard.
            Control = false;
            Alt = false;
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task HandleClickAsync(int index)
    {
        // A physical Enter/Space keydown already pressed the key; the browser then synthesises a
        // click. The second event must not type the character twice.
        if (_lastKeyboardPressIndex == index &&
            Environment.TickCount64 - _lastKeyboardPressAt < 350)
        {
            _lastKeyboardPressIndex = -1;
            return;
        }

        await PressAsync(index);
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args, int index)
    {
        _activeIndex = index;

        switch (args.Key)
        {
            case "ArrowLeft":
                await MoveFocusAsync(0, -1);
                return;
            case "ArrowRight":
                await MoveFocusAsync(0, 1);
                return;
            case "ArrowUp":
                await MoveFocusAsync(-1, 0);
                return;
            case "ArrowDown":
                await MoveFocusAsync(1, 0);
                return;
            case "Home":
                await FocusRowEdgeAsync(index, first: true);
                return;
            case "End":
                await FocusRowEdgeAsync(index, first: false);
                return;
            case "Escape":
                await CloseAsync();
                return;
            case "Enter":
            case " ":
                _lastKeyboardPressAt = Environment.TickCount64;
                _lastKeyboardPressIndex = index;
                await PressAsync(index);
                return;
            default:
                return;
        }
    }

    private async Task MoveFocusAsync(int rowDelta, int columnDelta)
    {
        if (_keys.Count == 0)
        {
            return;
        }

        var current = _keys[Math.Clamp(_activeIndex, 0, _keys.Count - 1)];
        var targetRow = Math.Clamp(current.Row + rowDelta, 0, _rows.Count - 1);
        var row = _rows[targetRow];
        if (row.Count == 0)
        {
            return;
        }

        var targetColumn = Math.Clamp(current.Column + columnDelta, 0, row.Count - 1);
        await FocusKeyAsync(row[targetColumn].Index);
    }

    private async Task FocusRowEdgeAsync(int index, bool first)
    {
        if (index < 0 || index >= _keys.Count)
        {
            return;
        }

        var row = _rows[_keys[index].Row];
        if (row.Count == 0)
        {
            return;
        }

        await FocusKeyAsync(first ? row[0].Index : row[^1].Index);
    }

    private async Task FocusKeyAsync(int index)
    {
        _activeIndex = index;

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is not null)
            {
                await ShadcnJs.InvokeVoidAsync(_module, "focusKey", _root, index);
            }
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException
            or JSDisconnectedException or ObjectDisposedException)
        {
            // A prerendered page has no live element to focus; the roving tabindex still moves.
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task InsertAsync(string text)
    {
        var insertion = await InvokeTargetAsync("insertText", text);
        if (insertion is not null)
        {
            Value = insertion.Value;
            _caret = insertion.Caret;
        }
        else
        {
            var current = Value ?? string.Empty;
            var caret = EffectiveCaret;
            Value = current.Insert(caret, text);
            _caret = caret + text.Length;
        }

        await ValueChanged.InvokeAsync(Value);
    }

    private async Task DeleteBackwardAsync()
    {
        var insertion = await InvokeTargetAsync("deleteBackward");
        if (insertion is not null)
        {
            if (string.Equals(Value, insertion.Value, StringComparison.Ordinal))
            {
                return;
            }

            Value = insertion.Value;
            _caret = insertion.Caret;
        }
        else
        {
            var current = Value ?? string.Empty;
            var caret = EffectiveCaret;
            if (caret == 0)
            {
                return;
            }

            Value = current.Remove(caret - 1, 1);
            _caret = caret - 1;
        }

        await ValueChanged.InvokeAsync(Value);
    }

    private async Task ClearAsync()
    {
        if (string.IsNullOrEmpty(Value) && !HasTarget)
        {
            return;
        }

        var insertion = await InvokeTargetAsync("clear");
        var next = insertion?.Value ?? string.Empty;
        if (string.Equals(Value, next, StringComparison.Ordinal))
        {
            return;
        }

        Value = next;
        _caret = insertion?.Caret ?? 0;
        await ValueChanged.InvokeAsync(Value);
    }

    private async Task MoveCaretCoreAsync(int characterDelta, int edge)
    {
        var length = Value?.Length ?? 0;
        var next = edge switch
        {
            < 0 => 0,
            > 0 => length,
            _ => Math.Clamp(EffectiveCaret + characterDelta, 0, length),
        };

        var insertion = await InvokeTargetAsync(
            "moveCaret",
            edge < 0 ? "start" : edge > 0 ? "end" : characterDelta < 0 ? "left" : "right");

        _caret = insertion is null ? next : Math.Clamp(insertion.Caret, 0, length);
    }

    private Task RaiseKeyAsync(KeyCap key) => OnKey.InvokeAsync(new VirtualKeyboardKeyEventArgs(
        key.Kind,
        DisplayLabel(key),
        key.Kind is VirtualKeyboardKeyKind.Character or VirtualKeyboardKeyKind.Enter
            or VirtualKeyboardKeyKind.Space or VirtualKeyboardKeyKind.Tab
            ? ResolveText(key)
            : null,
        Value,
        EffectiveCaret,
        Shift,
        CapsLock,
        Control,
        Alt));

    private async Task<VirtualKeyboardInsertionResult?> InvokeTargetAsync(string function, params object?[] extra)
    {
        if (!HasTarget || Disabled || ReadOnly)
        {
            return null;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                return null;
            }

            var args = new object?[extra.Length + 1];
            args[0] = TargetReference;
            for (var i = 0; i < extra.Length; i++)
            {
                args[i + 1] = extra[i];
            }

            return await _module.InvokeAsync<VirtualKeyboardInsertionResult?>(function, args);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException
            or JSDisconnectedException or ObjectDisposedException)
        {
            // Prerender, a closed circuit or an older package: keep the C# fallback value.
            return null;
        }
    }

    private static bool IsTextChanging(VirtualKeyboardKeyKind kind) => kind
        is VirtualKeyboardKeyKind.Character or VirtualKeyboardKeyKind.Backspace
        or VirtualKeyboardKeyKind.Clear or VirtualKeyboardKeyKind.Enter
        or VirtualKeyboardKeyKind.Space or VirtualKeyboardKeyKind.Tab;

    private bool IsModifierActive(VirtualKeyboardKeyKind kind) => kind switch
    {
        VirtualKeyboardKeyKind.Shift => Shift,
        VirtualKeyboardKeyKind.CapsLock => CapsLock,
        VirtualKeyboardKeyKind.Control => Control,
        VirtualKeyboardKeyKind.Alt => Alt,
        _ => false,
    };

    private string DisplayLabel(KeyCap key)
    {
        if (key.Kind != VirtualKeyboardKeyKind.Character)
        {
            return key.Label;
        }

        if (key.IsLetter)
        {
            return Shift ^ CapsLock
                ? key.ShiftLabel ?? key.Text!.ToUpperInvariant()
                : key.Text!;
        }

        return Shift ? key.ShiftLabel ?? key.Label : key.Label;
    }

    private string? ResolveText(KeyCap key) => key.Kind switch
    {
        VirtualKeyboardKeyKind.Character => DisplayLabel(key),
        VirtualKeyboardKeyKind.Enter => "\n",
        VirtualKeyboardKeyKind.Space => " ",
        VirtualKeyboardKeyKind.Tab => "\t",
        _ => null,
    };

    private string KeyClasses(KeyCap key)
    {
        var classes = Cx(
            "inline-flex h-11 w-11 min-w-0 shrink items-center justify-center rounded-md border border-border",
            "bg-background px-1 font-medium text-foreground shadow-xs transition-all",
            "duration-75 hover:bg-accent hover:text-accent-foreground",
            "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring",
            "active:translate-y-px active:bg-accent active:shadow-none",
            "disabled:pointer-events-none disabled:opacity-50");

        if (key.IsGrow)
        {
            classes = Cx(classes, "grow max-w-96");
        }

        if (key.Kind != VirtualKeyboardKeyKind.Character)
        {
            classes = Cx(classes, "bg-muted text-sm text-muted-foreground");
        }
        else
        {
            classes = Cx(classes, "text-base");
        }

        if (IsModifierActive(key.Kind))
        {
            classes = Cx(classes, "bg-primary text-primary-foreground hover:bg-primary/90");
        }

        return classes ?? string.Empty;
    }

    private void BuildLayout()
    {
        _builtLayout = Layout;
        _rows.Clear();
        _keys.Clear();
        _activeIndex = 0;

        var (rows, shiftRows) = RowsFor(Layout);
        var index = 0;

        for (var rowIndex = 0; rowIndex < rows.Length; rowIndex++)
        {
            var tokens = rows[rowIndex];
            var shiftTokens = shiftRows is not null && rowIndex < shiftRows.Length ? shiftRows[rowIndex] : null;
            var row = new List<KeyCap>(tokens.Length);

            for (var column = 0; column < tokens.Length; column++)
            {
                var shiftToken = shiftTokens is not null && column < shiftTokens.Length ? shiftTokens[column] : null;
                var key = CreateKey(tokens[column], shiftToken, index, rowIndex, column);
                row.Add(key);
                _keys.Add(key);
                index++;
            }

            _rows.Add(row);
        }
    }

    private static KeyCap CreateKey(string token, string? shiftToken, int index, int row, int column)
    {
        if (token.StartsWith('{'))
        {
            return token switch
            {
                "{backspace}" => Special(VirtualKeyboardKeyKind.Backspace, "⌫", "Backspace", index, row, column),
                "{enter}" => Special(VirtualKeyboardKeyKind.Enter, "↵", "Enter", index, row, column),
                "{shift}" => Special(VirtualKeyboardKeyKind.Shift, "⇧", "Shift", index, row, column),
                "{caps}" => Special(VirtualKeyboardKeyKind.CapsLock, "⇪", "Caps Lock", index, row, column),
                "{ctrl}" => Special(VirtualKeyboardKeyKind.Control, "Ctrl", "Control", index, row, column),
                "{alt}" => Special(VirtualKeyboardKeyKind.Alt, "Alt", "Alt", index, row, column),
                "{space}" => Special(VirtualKeyboardKeyKind.Space, "Space", "Space", index, row, column, grow: true),
                "{tab}" => Special(VirtualKeyboardKeyKind.Tab, "⇥", "Tab", index, row, column),
                "{escape}" => Special(VirtualKeyboardKeyKind.Escape, "Esc", "Escape", index, row, column),
                "{clear}" => Special(VirtualKeyboardKeyKind.Clear, "C", "Clear", index, row, column),
                "{left}" => Special(VirtualKeyboardKeyKind.ArrowLeft, "←", "Arrow left", index, row, column),
                "{right}" => Special(VirtualKeyboardKeyKind.ArrowRight, "→", "Arrow right", index, row, column),
                "{up}" => Special(VirtualKeyboardKeyKind.ArrowUp, "↑", "Arrow up", index, row, column),
                "{down}" => Special(VirtualKeyboardKeyKind.ArrowDown, "↓", "Arrow down", index, row, column),
                _ => Special(VirtualKeyboardKeyKind.Character, token, token, index, row, column),
            };
        }

        var shifted = shiftToken is { Length: > 0 } && !shiftToken.StartsWith('{') ? shiftToken : null;
        return new KeyCap
        {
            Index = index,
            Row = row,
            Column = column,
            Kind = VirtualKeyboardKeyKind.Character,
            Label = token,
            ShiftLabel = shifted,
            Text = token,
            AriaLabel = token,
            IsLetter = token.Length == 1 && char.IsLetter(token[0]),
        };
    }

    private static KeyCap Special(
        VirtualKeyboardKeyKind kind,
        string label,
        string ariaLabel,
        int index,
        int row,
        int column,
        bool grow = false) => new()
        {
            Index = index,
            Row = row,
            Column = column,
            Kind = kind,
            Label = label,
            Text = null,
            AriaLabel = ariaLabel,
            IsGrow = grow,
        };

    private static (string[][] Rows, string[][]? ShiftRows) RowsFor(VirtualKeyboardLayout layout) => layout switch
    {
        VirtualKeyboardLayout.Azerty => (AzertyRows, AzertyShiftRows),
        VirtualKeyboardLayout.Qwertz => (QwertzRows, QwertzShiftRows),
        VirtualKeyboardLayout.Numeric => (NumericRows, null),
        VirtualKeyboardLayout.Phone => (PhoneRows, null),
        _ => (QwertyRows, QwertyShiftRows),
    };

    private static readonly string[][] QwertyRows =
    [
        ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0"],
        ["q", "w", "e", "r", "t", "y", "u", "i", "o", "p"],
        ["a", "s", "d", "f", "g", "h", "j", "k", "l"],
        ["{caps}", "{shift}", "z", "x", "c", "v", "b", "n", "m", "{backspace}"],
        ["{ctrl}", "{alt}", "{tab}", "{escape}", "{clear}", ",", "{space}", ".", "{enter}"],
        ["{left}", "{up}", "{down}", "{right}"],
    ];

    private static readonly string[][] QwertyShiftRows =
    [
        ["!", "@", "#", "$", "%", "^", "&", "*", "(", ")"],
        ["Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P"],
        ["A", "S", "D", "F", "G", "H", "J", "K", "L"],
        ["{caps}", "{shift}", "Z", "X", "C", "V", "B", "N", "M", "{backspace}"],
        ["{ctrl}", "{alt}", "{tab}", "{escape}", "{clear}", ";", "{space}", ":", "{enter}"],
    ];

    private static readonly string[][] QwertzRows =
    [
        ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0"],
        ["q", "w", "e", "r", "t", "z", "u", "i", "o", "p", "ü"],
        ["a", "s", "d", "f", "g", "h", "j", "k", "l", "ö", "ä"],
        ["{caps}", "{shift}", "y", "x", "c", "v", "b", "n", "m", "ß", "{backspace}"],
        ["{ctrl}", "{alt}", "{tab}", "{escape}", "{clear}", ",", "{space}", ".", "{enter}"],
        ["{left}", "{up}", "{down}", "{right}"],
    ];

    private static readonly string[][] QwertzShiftRows =
    [
        ["!", "\"", "§", "$", "%", "&", "/", "(", ")", "="],
        ["Q", "W", "E", "R", "T", "Z", "U", "I", "O", "P", "Ü"],
        ["A", "S", "D", "F", "G", "H", "J", "K", "L", "Ö", "Ä"],
        ["{caps}", "{shift}", "Y", "X", "C", "V", "B", "N", "M", "?", "{backspace}"],
        ["{ctrl}", "{alt}", "{tab}", "{escape}", "{clear}", ";", "{space}", ":", "{enter}"],
    ];

    private static readonly string[][] AzertyRows =
    [
        ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0"],
        ["a", "z", "e", "r", "t", "y", "u", "i", "o", "p"],
        ["q", "s", "d", "f", "g", "h", "j", "k", "l", "m"],
        ["{caps}", "{shift}", "w", "x", "c", "v", "b", "n", "'", "{backspace}"],
        ["{ctrl}", "{alt}", "{tab}", "{escape}", "{clear}", "é", "è", "ç", "à", "{space}", "{enter}"],
        ["{left}", "{up}", "{down}", "{right}"],
    ];

    private static readonly string[][] AzertyShiftRows =
    [
        ["&", "é", "\"", "'", "(", "-", "è", "_", "ç", "à"],
        ["A", "Z", "E", "R", "T", "Y", "U", "I", "O", "P"],
        ["Q", "S", "D", "F", "G", "H", "J", "K", "L", "M"],
        ["{caps}", "{shift}", "W", "X", "C", "V", "B", "N", "?", "{backspace}"],
        ["{ctrl}", "{alt}", "{tab}", "{escape}", "{clear}", "!", ";", ":", "/", "{space}", "{enter}"],
    ];

    private static readonly string[][] NumericRows =
    [
        ["7", "8", "9"],
        ["4", "5", "6"],
        ["1", "2", "3"],
        ["-", "0", "."],
        ["{clear}", "{backspace}", "{enter}"],
    ];

    private static readonly string[][] PhoneRows =
    [
        ["1", "2", "3"],
        ["4", "5", "6"],
        ["7", "8", "9"],
        ["*", "0", "#"],
        ["+", "{backspace}", "{enter}"],
    ];

    private sealed class KeyCap
    {
        public int Index { get; init; }

        public int Row { get; init; }

        public int Column { get; init; }

        public VirtualKeyboardKeyKind Kind { get; init; }

        public string Label { get; init; } = string.Empty;

        public string? ShiftLabel { get; init; }

        public string? Text { get; init; }

        public string AriaLabel { get; init; } = string.Empty;

        public bool IsLetter { get; init; }

        public bool IsGrow { get; init; }
    }
}
