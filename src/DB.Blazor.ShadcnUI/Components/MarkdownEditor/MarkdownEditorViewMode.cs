namespace DB.Blazor.ShadcnUI.Components;

/// <summary>How <see cref="MarkdownEditor"/> arranges its source textarea and rendered preview.</summary>
public enum MarkdownEditorViewMode
{
    /// <summary>Only the Markdown source is shown.</summary>
    Edit,

    /// <summary>The source and the rendered preview are shown side by side.</summary>
    Split,

    /// <summary>Only the rendered preview is shown.</summary>
    Preview,
}
