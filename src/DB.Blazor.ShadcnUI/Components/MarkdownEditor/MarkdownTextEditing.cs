using System.Text;
using System.Text.RegularExpressions;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The result of <see cref="MarkdownTextEditing.Apply"/>: the new Markdown text and the selection a
/// host should restore after the edit.
/// </summary>
/// <param name="Text">The complete new Markdown source.</param>
/// <param name="SelectionStart">The caret/anchor start in <paramref name="Text"/>.</param>
/// <param name="SelectionEnd">The caret/anchor end in <paramref name="Text"/>.</param>
public readonly record struct MarkdownEditResult(string Text, int SelectionStart, int SelectionEnd);

/// <summary>
/// The pure, browser-free Markdown editing engine behind <see cref="MarkdownEditor"/>.
/// </summary>
/// <remarks>
/// <para>
/// Every toolbar command is a string transformation over the Markdown source and a selection range,
/// so the behaviour is deterministic and testable without JavaScript. The component feeds the
/// current selection in and writes the resulting text back to the textarea; the browser only has to
/// keep its native undo stack, which is why the component never rewrites the textarea value after a
/// user edit.
/// </para>
/// <para>
/// Inline commands wrap the selection (and unwrap it again when the selection already carries the
/// markers); block commands prefix or remove a prefix on every selected line; table, image, link and
/// rule commands insert a snippet. When a command needs a placeholder, the inserted placeholder is
/// selected so typing replaces it immediately.
/// </para>
/// </remarks>
public static class MarkdownTextEditing
{
    private static readonly Regex LinkPattern = new(@"!?\[([^\]]*)\]\(([^)]*)\)", RegexOptions.Compiled);

    private static readonly Regex OrderedPrefixPattern = new(@"^\d+\.\s+", RegexOptions.Compiled);

    /// <summary>
    /// Applies a <see cref="MarkdownEditorCommands"/> command to a text and selection.
    /// </summary>
    /// <param name="text">The Markdown source; <see langword="null"/> is treated as empty.</param>
    /// <param name="selectionStart">The selection start; values outside the text are clamped.</param>
    /// <param name="selectionEnd">The selection end; values outside the text are clamped.</param>
    /// <param name="command">A command name from <see cref="MarkdownEditorCommands"/>.</param>
    /// <param name="value">The command argument: the URL for a link or image.</param>
    /// <param name="label">The visible text for a link or the alt text for an image.</param>
    /// <returns>The new text and selection; an unknown command or an undo/redo name is a no-op.</returns>
    public static MarkdownEditResult Apply(
        string? text,
        int selectionStart,
        int selectionEnd,
        string command,
        string? value = null,
        string? label = null)
    {
        var source = text ?? string.Empty;
        var (start, end) = NormalizeSelection(source, selectionStart, selectionEnd);
        var selected = source[start..end];
        var url = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        var textLabel = string.IsNullOrWhiteSpace(label) ? null : label.Trim();

        return (command ?? string.Empty).ToLowerInvariant() switch
        {
            "bold" => Wrap(source, start, end, "**", "**", "bold"),
            "italic" => Wrap(source, start, end, "*", "*", "italic"),
            "strikethrough" => Wrap(source, start, end, "~~", "~~", "strike"),
            "code" => Wrap(source, start, end, "`", "`", "code"),
            "heading1" => PrefixLines(source, start, end, _ => "# "),
            "heading2" => PrefixLines(source, start, end, _ => "## "),
            "heading3" => PrefixLines(source, start, end, _ => "### "),
            "quote" => PrefixLines(source, start, end, _ => "> "),
            "unorderedlist" => PrefixLines(source, start, end, _ => "- "),
            "orderedlist" => PrefixLines(source, start, end, index => $"{index + 1}. "),
            "tasklist" => PrefixLines(source, start, end, _ => "- [ ] "),
            "codeblock" => CodeBlock(source, start, end, selected),
            "link" => Link(source, start, end, selected, url, textLabel),
            "image" => Image(source, start, end, selected, url, textLabel),
            "inserttable" => InsertTable(source, start, end),
            "horizontalrule" => InsertRule(source, start, end),
            "removeformat" => RemoveFormat(source, start, end, selected),
            _ => new MarkdownEditResult(source, start, end),
        };
    }

    /// <summary>Builds a GitHub-flavoured Markdown table with a header row.</summary>
    /// <param name="rows">Body rows; clamped to 1–20, <c>3</c> by default.</param>
    /// <param name="columns">Columns; clamped to 1–20, <c>3</c> by default.</param>
    /// <returns>The table Markdown, without a trailing blank line.</returns>
    public static string Table(int rows = 3, int columns = 3)
    {
        var safeRows = Math.Clamp(rows, 1, 20);
        var safeColumns = Math.Clamp(columns, 1, 20);

        var header = new StringBuilder("|");
        var separator = new StringBuilder("|");
        for (var column = 1; column <= safeColumns; column++)
        {
            header.Append($" Column {column} |");
            separator.Append(" --- |");
        }

        var builder = new StringBuilder();
        builder.AppendLine(header.ToString());
        builder.AppendLine(separator.ToString());

        var emptyRow = new StringBuilder("|");
        for (var column = 0; column < safeColumns; column++)
        {
            emptyRow.Append("  |");
        }

        for (var row = 0; row < safeRows; row++)
        {
            builder.AppendLine(emptyRow.ToString());
        }

        return builder.ToString().TrimEnd();
    }

    private static MarkdownEditResult Wrap(string text, int start, int end, string open, string close, string placeholder)
    {
        var selected = text[start..end];

        if (selected.Length >= open.Length + close.Length &&
            selected.StartsWith(open, StringComparison.Ordinal) &&
            selected.EndsWith(close, StringComparison.Ordinal) &&
            !(open == "*" && (selected.StartsWith("**", StringComparison.Ordinal) || selected.EndsWith("**", StringComparison.Ordinal))))
        {
            var inner = selected[open.Length..^close.Length];
            return new MarkdownEditResult(
                string.Concat(text[..start], inner, text[end..]),
                start,
                start + inner.Length);
        }

        var content = selected.Length == 0 ? placeholder : selected;
        var replacement = string.Concat(open, content, close);
        return new MarkdownEditResult(
            string.Concat(text[..start], replacement, text[end..]),
            start + open.Length,
            start + open.Length + content.Length);
    }

    private static MarkdownEditResult PrefixLines(string text, int start, int end, Func<int, string> prefix)
    {
        var (blockStart, blockEnd) = LineBounds(text, start, end);
        var block = text[blockStart..blockEnd];
        var lines = block.Split('\n');

        var matches = new bool[lines.Length];
        for (var index = 0; index < lines.Length; index++)
        {
            var marker = prefix(index);
            var line = lines[index];
            matches[index] = IsOrdered(marker)
                ? OrderedPrefixPattern.IsMatch(line)
                : line.StartsWith(marker, StringComparison.Ordinal);
        }

        var contentLines = 0;
        var allPrefixed = true;
        for (var index = 0; index < lines.Length; index++)
        {
            if (lines[index].Length == 0)
            {
                continue;
            }

            contentLines++;
            allPrefixed &= matches[index];
        }

        var builder = new StringBuilder(block.Length + lines.Length * 3);
        var lineNumber = 0;
        for (var index = 0; index < lines.Length; index++)
        {
            if (index > 0)
            {
                builder.Append('\n');
            }

            var line = lines[index];
            if (line.Length == 0)
            {
                continue;
            }

            if (allPrefixed && contentLines > 0)
            {
                builder.Append(IsOrdered(prefix(index))
                    ? OrderedPrefixPattern.Replace(line, string.Empty, 1)
                    : line[prefix(index).Length..]);
            }
            else
            {
                var marker = prefix(lineNumber);
                builder.Append(marker).Append(StripAnyLineMarker(line));
                lineNumber++;
            }
        }

        var rebuilt = builder.ToString();
        return new MarkdownEditResult(
            string.Concat(text[..blockStart], rebuilt, text[blockEnd..]),
            blockStart,
            blockStart + rebuilt.Length);
    }

    private static MarkdownEditResult CodeBlock(string text, int start, int end, string selected)
    {
        if (selected.Length == 0)
        {
            const string snippet = "```\n\n```";
            return new MarkdownEditResult(
                string.Concat(text[..start], snippet, text[end..]),
                start + 4,
                start + 4);
        }

        var block = $"```\n{selected}\n```";
        return new MarkdownEditResult(
            string.Concat(text[..start], block, text[end..]),
            start + 4,
            start + 4 + selected.Length);
    }

    private static MarkdownEditResult Link(string text, int start, int end, string selected, string? url, string? label)
    {
        var textValue = selected.Length == 0 ? label ?? "link text" : selected;
        var target = url ?? "https://";
        var replacement = $"[{textValue}]({target})";
        return new MarkdownEditResult(
            string.Concat(text[..start], replacement, text[end..]),
            start + 1,
            start + 1 + textValue.Length);
    }

    private static MarkdownEditResult Image(string text, int start, int end, string selected, string? url, string? label)
    {
        var alt = selected.Length == 0 ? label ?? "alt text" : selected;
        var target = url ?? "https://";
        var replacement = $"![{alt}]({target})";
        var altStart = start + 2;
        return new MarkdownEditResult(
            string.Concat(text[..start], replacement, text[end..]),
            altStart,
            altStart + alt.Length);
    }

    private static MarkdownEditResult InsertTable(string text, int start, int end, int rows = 3, int columns = 3)
    {
        var table = Table(rows, columns);
        var prefix = NeedsBlankLineBefore(text, start) ? "\n\n" : string.Empty;
        var replacement = prefix + table + "\n\n";
        var tableStart = start + prefix.Length;
        return new MarkdownEditResult(
            string.Concat(text[..start], replacement, text[end..]),
            tableStart + table.Length + 2,
            tableStart + table.Length + 2);
    }

    private static MarkdownEditResult InsertRule(string text, int start, int end)
    {
        var prefix = NeedsBlankLineBefore(text, start) ? "\n\n" : string.Empty;
        var replacement = prefix + "---\n\n";
        return new MarkdownEditResult(
            string.Concat(text[..start], replacement, text[end..]),
            start + replacement.Length,
            start + replacement.Length);
    }

    private static MarkdownEditResult RemoveFormat(string text, int start, int end, string selected)
    {
        if (selected.Length == 0)
        {
            return new MarkdownEditResult(text, start, end);
        }

        var cleaned = LinkPattern.Replace(selected, "$1");
        foreach (var marker in new[] { "**", "__", "~~", "`" })
        {
            cleaned = cleaned.Replace(marker, string.Empty, StringComparison.Ordinal);
        }

        cleaned = cleaned.Replace("*", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal);

        var builder = new StringBuilder(cleaned.Length);
        var lines = cleaned.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            if (index > 0)
            {
                builder.Append('\n');
            }

            var line = lines[index];
            var body = line.TrimStart();
            var indent = line.Length - body.Length;

            body = StripAnyLineMarker(body);

            builder.Append(line[..indent]).Append(body);
        }

        var result = builder.ToString();
        return new MarkdownEditResult(
            string.Concat(text[..start], result, text[end..]),
            start,
            start + result.Length);
    }

    private static (int Start, int End) NormalizeSelection(string text, int selectionStart, int selectionEnd)
    {
        var start = Math.Clamp(selectionStart, 0, text.Length);
        var end = Math.Clamp(selectionEnd, 0, text.Length);
        return start <= end ? (start, end) : (end, start);
    }

    private static (int Start, int End) LineBounds(string text, int start, int end)
    {
        var lineStart = start <= 0 ? 0 : text.LastIndexOf('\n', start - 1) + 1;
        var lineEnd = end >= text.Length ? text.Length : text.IndexOf('\n', end);
        if (lineEnd < 0)
        {
            lineEnd = text.Length;
        }

        return (lineStart, lineEnd);
    }

    private static bool NeedsBlankLineBefore(string text, int start) =>
        start > 0 && text[start - 1] != '\n';

    private static bool IsOrdered(string marker) =>
        marker.Length > 2 && char.IsAsciiDigit(marker[0]) && marker.Contains(". ", StringComparison.Ordinal);

    private static string StripAnyLineMarker(string line)
    {
        var prefixes = new[] { "- [ ] ", "- [x] ", "- [X] ", "### ", "## ", "# ", "> ", "- " };
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var prefix in prefixes)
            {
                if (!line.StartsWith(prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                line = line[prefix.Length..];
                changed = true;
                break;
            }

            if (!changed && OrderedPrefixPattern.IsMatch(line))
            {
                line = OrderedPrefixPattern.Replace(line, string.Empty, 1);
                changed = true;
            }
        }

        return line;
    }
}
