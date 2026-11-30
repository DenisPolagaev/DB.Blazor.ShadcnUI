namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The terminal configuration a <see cref="CodeBlock"/> shares with its parts.
/// </summary>
/// <remarks>
/// It cascades, so a <see cref="CodeBlockContent"/> or a <see cref="CodeBlockLine"/> nested in a
/// terminal block inherits the prompt, the caret and the typing flag without repeating them in the
/// consumer markup. The prompt stays <see langword="null"/> for a non-terminal block.
/// </remarks>
public sealed class CodeBlockContext
{
    /// <summary>The root <c>data-variant</c>.</summary>
    public CodeBlockVariant Variant { get; init; }

    /// <summary>The glyph prefixed to every terminal line; <see langword="null"/> hides it.</summary>
    public string? Prompt { get; init; }

    /// <summary>Whether the last terminal line ends with the blinking caret.</summary>
    public bool ShowCaret { get; init; }

    /// <summary>Whether the terminal lines fade in one after another.</summary>
    public bool Typing { get; init; }
}
