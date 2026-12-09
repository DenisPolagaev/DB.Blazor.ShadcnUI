using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class GraphTree : GraphComponentBase
{
    private sealed record Row(string Branch, string Label, string? Meta, bool Accent);

    private readonly List<Row> _rows = [];
    private bool _hasAccent;

    /// <summary>The root nodes.</summary>
    [Parameter] public IReadOnlyList<GraphTreeNode> Nodes { get; set; } = [];

    protected override void OnParametersSet()
    {
        _rows.Clear();
        Flatten(Nodes, string.Empty, isRoot: true);
        _hasAccent = _rows.Any(row => row.Accent);
    }

    private void Flatten(IReadOnlyList<GraphTreeNode> nodes, string prefix, bool isRoot)
    {
        var singleRoot = isRoot && nodes.Count == 1;
        for (var index = 0; index < nodes.Count; index++)
        {
            var node = nodes[index];
            var last = index == nodes.Count - 1;
            var branch = singleRoot ? string.Empty : prefix + (last ? "└─ " : "├─ ");
            var childPrefix = singleRoot ? string.Empty : prefix + (last ? "   " : "│  ");
            _rows.Add(new Row(branch, node.Label, node.Meta, node.Accent));
            if (node.Children is { Count: > 0 })
            {
                Flatten(node.Children, childPrefix, isRoot: false);
            }
        }
    }
}
