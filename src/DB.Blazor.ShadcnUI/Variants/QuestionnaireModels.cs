using System.Collections;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Questionnaire.Shortcuts</c>: the keyboard shortcut style. <c>null</c> means no
/// shortcuts, which is why the component parameter is nullable.
/// </summary>
public enum QuestionnaireShortcutMode
{
    /// <summary><c>a</c>, <c>b</c>, <c>c</c>, … (letters mode normalizes the typed key to uppercase).</summary>
    Letters,
    /// <summary><c>1</c>, <c>2</c>, <c>3</c>, …</summary>
    Numbers,
}

/// <summary>shadcn/ui <c>Questionnaire.Item</c> <c>status</c> render state.</summary>
public enum QuestionnaireItemStatus
{
    /// <summary><c>unanswered</c></summary>
    Unanswered,
    /// <summary><c>answered</c></summary>
    Answered,
    /// <summary><c>skipped</c></summary>
    Skipped,
}

/// <summary>
/// shadcn/ui <c>Questionnaire.ChoiceDefinition</c>: one fixed answer of a declarative
/// <see cref="QuestionnaireItemDefinition"/>. It mirrors the primitive's
/// <c>QuestionnaireChoiceDefinition</c> (<c>value</c> plus <c>disabled</c>); the visible label and
/// description stay in the rendered <see cref="QuestionnaireChoice"/> children, exactly like the
/// upstream docs example maps its own objects into the parts.
/// </summary>
public sealed class QuestionnaireChoiceDefinition
{
    /// <summary>The submitted value of the choice (<c>value</c>).</summary>
    public required string Value { get; init; }

    /// <summary>
    /// Excludes the choice from the logical collection. Unlike the rendered choice's
    /// <see cref="QuestionnaireChoice.Disabled"/> it also takes the choice out of shortcut
    /// assignment, which is how the primitive derives its shortcut map from <c>Root.items</c>.
    /// </summary>
    public bool Disabled { get; init; }
}

/// <summary>
/// shadcn/ui <c>Questionnaire.ItemDefinition</c>: one question of the declarative <c>items</c>
/// collection. When <see cref="Questionnaire.Items"/> is set, these definitions own the item order,
/// the enabled set, <c>required</c>/<c>disabled</c>, validation order and shortcut assignment; the
/// rendered <see cref="QuestionnaireItem"/> children only contribute their answers.
/// </summary>
/// <remarks>
/// This is the primitive's <c>QuestionnaireItemDefinition</c>, not the richer object the docs
/// example declares around it. Prompt, description, choice labels and the freeform input label are
/// page data that upstream also keeps outside <c>items</c> and maps into the parts:
/// <code>
/// @foreach (var question in Items)
/// {
///     &lt;QuestionnaireItem Name="@question.Name" Required="@question.Required"&gt;
///         &lt;QuestionnaireTitle&gt;@question.Prompt&lt;/QuestionnaireTitle&gt;
///         ...
///     &lt;/QuestionnaireItem&gt;
/// }
/// </code>
/// </remarks>
public sealed class QuestionnaireItemDefinition
{
    /// <summary>The answer-store key of the item; unique within the collection.</summary>
    public required string Name { get; init; }

    /// <summary>Marks the question as required, like <see cref="QuestionnaireItem.Required"/>.</summary>
    public bool Required { get; init; }

    /// <summary>Removes the item from progress, navigation and validation, like a disabled item.</summary>
    public bool Disabled { get; init; }

    /// <summary>The fixed answers of the question, in the order shortcuts are assigned.</summary>
    public IReadOnlyList<QuestionnaireChoiceDefinition>? Choices { get; init; }

    /// <summary>Optional condition over the current answers; the item is skipped by navigation and validation when it returns <see langword="false"/>.</summary>
    public Func<QuestionnaireAnswers, bool>? VisibleWhen { get; init; }

    /// <summary>Optional asynchronous validator returning an error message, or <see langword="null"/> when the answer is valid.</summary>
    public Func<QuestionnaireAnswers, CancellationToken, Task<string?>>? ValidateAsync { get; init; }
}

/// <summary>Maps the Questionnaire enums onto the exact strings shadcn/ui renders into <c>data-*</c> attributes.</summary>
public static class QuestionnaireNames
{
    /// <summary><c>QuestionnaireShortcutMode</c> → <c>data-shortcuts</c>.</summary>
    public static string ToDataValue(this QuestionnaireShortcutMode value) =>
        value == QuestionnaireShortcutMode.Numbers ? "numbers" : "letters";

    /// <summary><c>QuestionnaireItemStatus</c> → <c>data-status</c>.</summary>
    public static string ToDataValue(this QuestionnaireItemStatus value) => value switch
    {
        QuestionnaireItemStatus.Answered => "answered",
        QuestionnaireItemStatus.Skipped => "skipped",
        _ => "unanswered",
    };
}

/// <summary>
/// The answers collected by a <see cref="Questionnaire"/>, keyed by item name. Each entry holds the
/// submitted values in document order: the selected choice values followed by a freeform input
/// value when one is filled. Values are strings, mirroring the primitive's <c>FormData</c> contract.
/// </summary>
public sealed class QuestionnaireAnswers : IReadOnlyDictionary<string, IReadOnlyList<string>>
{
    private readonly Dictionary<string, IReadOnlyList<string>> _values;

    /// <summary>Creates an empty set of answers.</summary>
    public QuestionnaireAnswers()
        : this(null)
    {
    }

    /// <summary>Creates answers from name/value pairs. An empty or missing entry means "not answered".</summary>
    public QuestionnaireAnswers(IEnumerable<KeyValuePair<string, IReadOnlyList<string>>>? values)
    {
        _values = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        if (values is null)
        {
            return;
        }

        foreach (var pair in values)
        {
            _values[pair.Key] = pair.Value ?? Array.Empty<string>();
        }
    }

    /// <summary>The values recorded for <paramref name="name"/>, or an empty list.</summary>
    public IReadOnlyList<string> Selected(string name) =>
        _values.TryGetValue(name, out var values) ? values : Array.Empty<string>();

    /// <summary>True when <paramref name="name"/> has at least one non-blank value.</summary>
    public bool IsAnswered(string name) =>
        Selected(name).Any(value => !string.IsNullOrWhiteSpace(value));

    /// <inheritdoc />
    public IReadOnlyList<string> this[string key] => _values[key];

    /// <inheritdoc />
    public IEnumerable<string> Keys => _values.Keys;

    /// <inheritdoc />
    public IEnumerable<IReadOnlyList<string>> Values => _values.Values;

    /// <inheritdoc />
    public int Count => _values.Count;

    /// <inheritdoc />
    public bool ContainsKey(string key) => _values.ContainsKey(key);

    /// <inheritdoc />
    public bool TryGetValue(string key, out IReadOnlyList<string> value)
    {
        if (_values.TryGetValue(key, out var result))
        {
            value = result;
            return true;
        }

        value = Array.Empty<string>();
        return false;
    }

    /// <inheritdoc />
    public IEnumerator<KeyValuePair<string, IReadOnlyList<string>>> GetEnumerator() => _values.GetEnumerator();

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>The shortcut keys the primitive assigns, in answer order.</summary>
internal static class QuestionnaireShortcutKeys
{
    private static readonly string[] LetterKeys =
        Enumerable.Range(0, 26).Select(index => ((char)('A' + index)).ToString()).ToArray();

    private static readonly string[] NumberKeys = ["1", "2", "3", "4", "5", "6", "7", "8", "9"];

    public static IReadOnlyList<string> Keys(QuestionnaireShortcutMode mode) =>
        mode == QuestionnaireShortcutMode.Numbers ? NumberKeys : LetterKeys;

    /// <summary>Normalizes a keyboard key to the shortcut it represents, or <c>null</c>.</summary>
    public static string? FromKey(string key, QuestionnaireShortcutMode mode)
    {
        if (string.IsNullOrEmpty(key) || key.Length != 1)
        {
            return null;
        }

        if (mode == QuestionnaireShortcutMode.Numbers)
        {
            return key[0] is >= '1' and <= '9' ? key : null;
        }

        var upper = char.ToUpperInvariant(key[0]);
        return upper is >= 'A' and <= 'Z' ? upper.ToString() : null;
    }
}
