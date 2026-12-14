using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The files the agent changed, as folders you can open. A folder is a
/// <see cref="Collapsible"/> around a ghost <see cref="Button"/>, a file is a ghost
/// <see cref="Button"/>; clicking a file reports its path through <see cref="OnSelect"/>.
/// </summary>
public partial class AiFileTree : ShadcnPart
{
    /// <summary>The root nodes of the tree; a node with children renders as a folder.</summary>
    [Parameter]
    public IReadOnlyList<AiFileTreeNode>? Items { get; set; }

    /// <summary>
    /// Controlled selected path. Assign it with <see cref="SelectedPathChanged"/> for controlled
    /// use; leave it <see langword="null"/> for uncontrolled use.
    /// </summary>
    [Parameter]
    public string? SelectedPath { get; set; }

    /// <summary>Raised with the selected path.</summary>
    [Parameter]
    public EventCallback<string> SelectedPathChanged { get; set; }

    /// <summary>Raised with the path of the clicked file (in addition to <see cref="SelectedPathChanged"/>).</summary>
    [Parameter]
    public EventCallback<string> OnSelect { get; set; }

    /// <summary>
    /// Accessible name of the tree. When <see langword="null"/> the localized "File tree" string is
    /// used.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    private string _internalSelectedPath = string.Empty;

    private string EffectiveLabel => AriaLabel ?? ShadcnLocalizer.Get("File tree");

    private string? Classes => MergeClass("flex w-full min-w-0 flex-col text-sm");

    private string EffectiveSelectedPath => SelectedPath ?? _internalSelectedPath;

    /// <summary>True when <paramref name="node"/> is the selected file.</summary>
    private bool IsSelected(AiFileTreeNode node) =>
        string.Equals(EffectiveSelectedPath, node.Path ?? node.Name, StringComparison.Ordinal);

    /// <summary>The classes of a file button: the selected file keeps the accent background.</summary>
    private string FileClasses(AiFileTreeNode node) => IsSelected(node)
        ? "w-full justify-start font-normal bg-accent text-accent-foreground"
        : "w-full justify-start font-normal";

    private async Task SelectAsync(AiFileTreeNode node)
    {
        var path = node.Path ?? node.Name;
        _internalSelectedPath = path;
        await SelectedPathChanged.InvokeAsync(path);
        await OnSelect.InvokeAsync(path);
    }
}
