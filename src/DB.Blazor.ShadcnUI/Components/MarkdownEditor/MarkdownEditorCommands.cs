namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The command names accepted by <see cref="MarkdownEditor.ExecuteCommandAsync"/> and the
/// <see cref="MarkdownTextEditing"/> engine. The names match Radzen's <c>MarkdownEditorCommands</c>
/// so an existing consumer can swap the component without renaming a command.
/// </summary>
public static class MarkdownEditorCommands
{
    /// <summary>Wraps the selection in <c>**</c>.</summary>
    public const string Bold = "bold";

    /// <summary>Wraps the selection in <c>*</c>.</summary>
    public const string Italic = "italic";

    /// <summary>Wraps the selection in <c>~~</c>.</summary>
    public const string Strikethrough = "strikethrough";

    /// <summary>Makes the selected lines a first-level heading.</summary>
    public const string Heading1 = "heading1";

    /// <summary>Makes the selected lines a second-level heading.</summary>
    public const string Heading2 = "heading2";

    /// <summary>Makes the selected lines a third-level heading.</summary>
    public const string Heading3 = "heading3";

    /// <summary>Prefixes the selected lines with <c>&gt; </c>.</summary>
    public const string Quote = "quote";

    /// <summary>Wraps the selection in single backticks.</summary>
    public const string Code = "code";

    /// <summary>Wraps the selection in a fenced code block.</summary>
    public const string CodeBlock = "codeBlock";

    /// <summary>Prefixes the selected lines with <c>- </c>.</summary>
    public const string UnorderedList = "unorderedList";

    /// <summary>Prefixes the selected lines with <c>1. </c>, <c>2. </c>, …</summary>
    public const string OrderedList = "orderedList";

    /// <summary>Prefixes the selected lines with <c>- [ ] </c>.</summary>
    public const string TaskList = "taskList";

    /// <summary>Wraps the selection in a Markdown link; the command value is the URL.</summary>
    public const string Link = "link";

    /// <summary>Wraps the selection in a Markdown image; the command value is the image URL.</summary>
    public const string Image = "image";

    /// <summary>Inserts a Markdown table with a header row.</summary>
    public const string InsertTable = "insertTable";

    /// <summary>Inserts a horizontal rule (<c>---</c>) on its own line.</summary>
    public const string HorizontalRule = "horizontalRule";

    /// <summary>Strips the Markdown markers from the selection.</summary>
    public const string RemoveFormat = "removeFormat";

    /// <summary>Restores the previous value from the browser's undo stack.</summary>
    public const string Undo = "undo";

    /// <summary>Restores the next value from the browser's redo stack.</summary>
    public const string Redo = "redo";
}
