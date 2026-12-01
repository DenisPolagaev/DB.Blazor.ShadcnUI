namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The key set rendered by <see cref="VirtualKeyboard"/>. The alphanumeric presets mirror the
/// Radzen virtual-keyboard rows (digit row, three letter rows and a control row); the numeric and
/// phone presets are three-column pads.
/// </summary>
public enum VirtualKeyboardLayout
{
    /// <summary>A US QWERTY keyboard with a digit row.</summary>
    Qwerty,

    /// <summary>A French AZERTY keyboard with a digit row.</summary>
    Azerty,

    /// <summary>A German QWERTZ keyboard with a digit row.</summary>
    Qwertz,

    /// <summary>A three-column decimal keypad.</summary>
    Numeric,

    /// <summary>A three-column phone pad with <c>*</c>, <c>#</c> and <c>+</c>.</summary>
    Phone,
}

/// <summary>The semantic action of a key rendered by <see cref="VirtualKeyboard"/>.</summary>
public enum VirtualKeyboardKeyKind
{
    /// <summary>A printable character key.</summary>
    Character,

    /// <summary>Deletes the character before the caret (or the current selection).</summary>
    Backspace,

    /// <summary>Inserts a newline and raises <see cref="VirtualKeyboard.OnKey"/>.</summary>
    Enter,

    /// <summary>Inserts a single space.</summary>
    Space,

    /// <summary>Inserts a tab character.</summary>
    Tab,

    /// <summary>Closes the keyboard.</summary>
    Escape,

    /// <summary>Toggles the sticky Shift modifier.</summary>
    Shift,

    /// <summary>Toggles Caps Lock.</summary>
    CapsLock,

    /// <summary>Arms the one-shot Control modifier.</summary>
    Control,

    /// <summary>Arms the one-shot Alt modifier.</summary>
    Alt,

    /// <summary>Clears the whole value.</summary>
    Clear,

    /// <summary>Moves the caret one character to the left.</summary>
    ArrowLeft,

    /// <summary>Moves the caret one character to the right.</summary>
    ArrowRight,

    /// <summary>Moves the caret to the start of the value.</summary>
    ArrowUp,

    /// <summary>Moves the caret to the end of the value.</summary>
    ArrowDown,
}

/// <summary>Maps the public enums onto the <c>data-*</c> strings the markup exposes.</summary>
public static class VirtualKeyboardNames
{
    /// <summary><see cref="VirtualKeyboardLayout"/> → <c>qwerty</c>, <c>azerty</c>, …</summary>
    public static string ToDataValue(this VirtualKeyboardLayout layout) => layout switch
    {
        VirtualKeyboardLayout.Azerty => "azerty",
        VirtualKeyboardLayout.Qwertz => "qwertz",
        VirtualKeyboardLayout.Numeric => "numeric",
        VirtualKeyboardLayout.Phone => "phone",
        _ => "qwerty",
    };

    /// <summary><see cref="VirtualKeyboardKeyKind"/> → <c>character</c>, <c>backspace</c>, …</summary>
    public static string ToDataValue(this VirtualKeyboardKeyKind kind) => kind switch
    {
        VirtualKeyboardKeyKind.Character => "character",
        VirtualKeyboardKeyKind.Backspace => "backspace",
        VirtualKeyboardKeyKind.Enter => "enter",
        VirtualKeyboardKeyKind.Space => "space",
        VirtualKeyboardKeyKind.Tab => "tab",
        VirtualKeyboardKeyKind.Escape => "escape",
        VirtualKeyboardKeyKind.Shift => "shift",
        VirtualKeyboardKeyKind.CapsLock => "caps-lock",
        VirtualKeyboardKeyKind.Control => "control",
        VirtualKeyboardKeyKind.Alt => "alt",
        VirtualKeyboardKeyKind.Clear => "clear",
        VirtualKeyboardKeyKind.ArrowLeft => "arrow-left",
        VirtualKeyboardKeyKind.ArrowRight => "arrow-right",
        VirtualKeyboardKeyKind.ArrowUp => "arrow-up",
        _ => "arrow-down",
    };
}

/// <summary>
/// The state of the keyboard after a key was pressed. <see cref="Value"/> is the text the bound
/// target (or the component itself, when no target is attached) contains after the press.
/// </summary>
/// <param name="Kind">The semantic key that was pressed.</param>
/// <param name="Label">The visible label of the key (already shifted/capitalised).</param>
/// <param name="Text">The text the key inserted, or <c>null</c> for modifiers and caret keys.</param>
/// <param name="Value">The complete value after the press.</param>
/// <param name="Caret">The caret offset after the press.</param>
/// <param name="Shift">Whether sticky Shift is active after the press.</param>
/// <param name="CapsLock">Whether Caps Lock is active after the press.</param>
/// <param name="Control">Whether the one-shot Control modifier is armed after the press.</param>
/// <param name="Alt">Whether the one-shot Alt modifier is armed after the press.</param>
public sealed record VirtualKeyboardKeyEventArgs(
    VirtualKeyboardKeyKind Kind,
    string Label,
    string? Text,
    string? Value,
    int Caret,
    bool Shift,
    bool CapsLock,
    bool Control,
    bool Alt);

/// <summary>
/// The caret-aware insertion result returned by <c>dp-virtual-keyboard.js</c> when a target input
/// is attached. The browser is the source of truth for the selection, so the component adopts the
/// value and caret the module reports instead of re-deriving them from a stale model.
/// </summary>
public sealed class VirtualKeyboardInsertionResult
{
    /// <summary>The full value of the target after the edit.</summary>
    public string? Value { get; set; }

    /// <summary>The caret offset after the edit.</summary>
    public int Caret { get; set; }
}
