namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>Tree operations on <see cref="PageSection"/> nodes: find, locate, move.</summary>
/// <remarks>
/// The document is a tree, so every structural edit needs the same three questions: where is the
/// node, what list holds it, and what does its subtree look like. Keeping them here means the state
/// never has to re-implement the walk (and the drag and drop cycle guard has one implementation).
/// </remarks>
internal static class PageTree
{
    /// <summary>Walks the tree depth-first, parents before children.</summary>
    /// <param name="nodes">The roots.</param>
    public static IEnumerable<PageSection> Flatten(IEnumerable<PageSection> nodes)
    {
        foreach (var node in nodes)
        {
            yield return node;

            foreach (var child in Flatten(node.Children))
            {
                yield return child;
            }
        }
    }

    /// <summary>Finds a node by id.</summary>
    /// <param name="nodes">The roots.</param>
    /// <param name="id">The node id, possibly <c>null</c>.</param>
    public static PageSection? Find(IReadOnlyList<PageSection> nodes, string? id) =>
        string.IsNullOrEmpty(id)
            ? null
            : Flatten(nodes).FirstOrDefault(node => string.Equals(node.Id, id, StringComparison.Ordinal));

    /// <summary>Finds the list that holds <paramref name="id"/> and the node's index in it.</summary>
    /// <param name="nodes">The roots.</param>
    /// <param name="id">The node id.</param>
    /// <param name="container">The list holding the node.</param>
    /// <param name="index">The node's index in that list.</param>
    public static bool TryLocate(
        IReadOnlyList<PageSection> nodes,
        string? id,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out List<PageSection>? container,
        out int index)
    {
        container = null;
        index = -1;

        if (string.IsNullOrEmpty(id) || nodes is not List<PageSection> list)
        {
            return false;
        }

        index = list.FindIndex(node => string.Equals(node.Id, id, StringComparison.Ordinal));

        if (index >= 0)
        {
            container = list;
            return true;
        }

        foreach (var node in list)
        {
            if (TryLocate(node.Children, id, out container, out index))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The chain from a root to <paramref name="id"/>, the node included.</summary>
    /// <param name="nodes">The roots.</param>
    /// <param name="id">The node id.</param>
    public static IReadOnlyList<PageSection> Path(IReadOnlyList<PageSection> nodes, string? id)
    {
        var path = new List<PageSection>();
        return Descend(nodes, id, path) ? path : [];
    }

    /// <summary>True when <paramref name="candidate"/> is <paramref name="ancestor"/> or sits inside it.</summary>
    /// <param name="ancestor">The node that would receive the drop.</param>
    /// <param name="candidate">The node being dragged.</param>
    public static bool IsSelfOrDescendant(PageSection? ancestor, string? candidate) =>
        ancestor is not null &&
        !string.IsNullOrEmpty(candidate) &&
        Flatten([ancestor]).Any(node => string.Equals(node.Id, candidate, StringComparison.Ordinal));

    /// <summary>Deep-copies a subtree, giving every node a fresh id.</summary>
    /// <param name="node">The subtree to copy.</param>
    public static PageSection Clone(PageSection node) => new()
    {
        Block = node.Block,
        Props = System.Text.Json.Nodes.JsonNode.Parse(node.Props.ToJsonString())?.AsObject() ?? [],
        Children = node.Children.Select(Clone).ToList(),
    };

    private static bool Descend(IReadOnlyList<PageSection> nodes, string? id, List<PageSection> path)
    {
        if (string.IsNullOrEmpty(id))
        {
            return false;
        }

        foreach (var node in nodes)
        {
            path.Add(node);

            if (string.Equals(node.Id, id, StringComparison.Ordinal) ||
                Descend(node.Children, id, path))
            {
                return true;
            }

            path.RemoveAt(path.Count - 1);
        }

        return false;
    }
}
