using System.Text.Json.Nodes;

namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>The editing state of one page: the tree, the selection and the undo stack.</summary>
/// <remarks>
/// <para>
/// The state is a plain class, not a component: the canvas, the palette and the inspector all hold
/// the same instance and re-render from <see cref="Changed"/>. Property fields mutate their
/// <see cref="JsonNode"/> in place and call <see cref="Notify"/> - the canvas picks the change up on
/// the next render, so the preview updates while typing.
/// </para>
/// <para>
/// Structural edits work on the tree: a node is added into a container, moved between containers or
/// cloned with its whole subtree. The only rule the move enforces is the one every visual editor
/// has to enforce - a node cannot be dropped into itself.
/// </para>
/// <para>
/// A structural edit and a committed field edit push a snapshot; typing does not, so undo steps
/// back a finished sentence, not a character.
/// </para>
/// </remarks>
public sealed class PageBuilderState
{
    private readonly BuilderHistory _history = new();

    /// <summary>Creates the state for <paramref name="document"/>.</summary>
    /// <param name="document">The page to edit; a starter page when omitted.</param>
    /// <param name="catalog">The block catalog; the shipped one when omitted.</param>
    public PageBuilderState(PageDocument? document = null, BlockCatalog? catalog = null)
    {
        Catalog = catalog ?? BlockCatalog.Default;
        Document = document ?? PageDocumentTemplate.Create(Catalog);
        SelectedId = Document.Sections.FirstOrDefault()?.Id;
        _history.Reset(ToJson());
    }

    /// <summary>Raised after every edit the page should re-render for.</summary>
    public event Action? Changed;

    /// <summary>The catalog the palette and the renderer work from.</summary>
    public BlockCatalog Catalog { get; }

    /// <summary>The page being edited.</summary>
    public PageDocument Document { get; private set; }

    /// <summary>The selected node, or <c>null</c>.</summary>
    public string? SelectedId { get; private set; }

    /// <summary>Bumped whenever the document object is replaced (load, undo, redo).</summary>
    public int DocumentVersion { get; private set; }

    /// <summary>True when there is an older snapshot.</summary>
    public bool CanUndo => _history.CanUndo;

    /// <summary>True when there is a newer snapshot.</summary>
    public bool CanRedo => _history.CanRedo;

    /// <summary>The selected node, or <c>null</c>.</summary>
    public PageSection? SelectedSection => PageTree.Find(Document.Sections, SelectedId);

    /// <summary>The descriptor of the selected node, or <c>null</c>.</summary>
    public BlockDescriptor? SelectedDescriptor =>
        SelectedSection is { } section ? Catalog.Find(section.Block) : null;

    /// <summary>The selected node's ancestors, the node itself last; empty when nothing is selected.</summary>
    public IReadOnlyList<PageSection> SelectedPath =>
        SelectedId is null ? [] : PageTree.Path(Document.Sections, SelectedId);

    /// <summary>True when the selected node can hold children.</summary>
    public bool SelectedAcceptsChildren => SelectedDescriptor?.AcceptsChildren == true;

    /// <summary>Serializes the current document.</summary>
    public string ToJson() => PageDocumentJson.Serialize(Document);

    /// <summary>Replaces the document and clears the undo stack.</summary>
    /// <param name="document">The document to edit from now on.</param>
    public void Load(PageDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        Document = document;
        SelectedId = document.Sections.FirstOrDefault()?.Id;
        DocumentVersion++;
        _history.Reset(ToJson());
        Changed?.Invoke();
    }

    /// <summary>Selects a node; <c>null</c> clears the selection.</summary>
    /// <param name="id">The node id.</param>
    public void Select(string? id)
    {
        if (string.Equals(SelectedId, id, StringComparison.Ordinal))
        {
            return;
        }

        SelectedId = PageTree.Find(Document.Sections, id) is not null ? id : null;
        Changed?.Invoke();
    }

    /// <summary>Renames the page.</summary>
    /// <param name="title">The new title.</param>
    public void SetTitle(string? title)
    {
        var value = string.IsNullOrWhiteSpace(title) ? "Untitled page" : title.Trim();

        if (string.Equals(Document.Title, value, StringComparison.Ordinal))
        {
            return;
        }

        Document.Title = value;
        Notify(commit: true);
    }

    /// <summary>
    /// Adds a node: into <paramref name="parentId"/> when it is a container, otherwise at the root
    /// after the selection.
    /// </summary>
    /// <param name="slug">The catalog slug.</param>
    /// <param name="parentId">The container to add into; the root when <c>null</c>.</param>
    /// <param name="index">The position inside the container; the end when omitted.</param>
    /// <returns>The new node, or <c>null</c> when the catalog has no such entry.</returns>
    public PageSection? Add(string slug, string? parentId = null, int? index = null)
    {
        if (Catalog.Find(slug) is not { } descriptor)
        {
            return null;
        }

        var section = descriptor.CreateSection(Catalog);
        var target = ResolveParent(parentId, out var parent);

        if (ReferenceEquals(target, Document.Sections) && parentId is not null)
        {
            // The requested container does not take children: put the node where the user can see it.
            index = null;
        }

        target.Insert(index is null ? target.Count : Math.Clamp(index.Value, 0, target.Count), section);
        SelectedId = section.Id;
        Notify(commit: true);
        return section;
    }

    /// <summary>Removes a node with its whole subtree.</summary>
    /// <param name="id">The node id.</param>
    public void Remove(string id)
    {
        if (!PageTree.TryLocate(Document.Sections, id, out var container, out var index))
        {
            return;
        }

        var path = PageTree.Path(Document.Sections, id);
        var parent = path.Count > 1 ? path[^2] : null;
        var selecting = string.Equals(SelectedId, id, StringComparison.Ordinal);

        container.RemoveAt(index);

        if (selecting)
        {
            SelectedId = parent?.Id
                ?? container.ElementAtOrDefault(index)?.Id
                ?? container.ElementAtOrDefault(index - 1)?.Id;
        }

        Notify(commit: true);
    }

    /// <summary>Copies a node and its subtree right after the original.</summary>
    /// <param name="id">The node id.</param>
    /// <returns>The copy, or <c>null</c> when nothing matched.</returns>
    public PageSection? Duplicate(string id)
    {
        if (!PageTree.TryLocate(Document.Sections, id, out var container, out var index))
        {
            return null;
        }

        var copy = PageTree.Clone(container[index]);
        container.Insert(index + 1, copy);
        SelectedId = copy.Id;
        Notify(commit: true);
        return copy;
    }

    /// <summary>
    /// Moves a node into <paramref name="parentId"/> at <paramref name="index"/>.
    /// </summary>
    /// <param name="id">The node to move.</param>
    /// <param name="parentId">The target container; the root when <c>null</c>.</param>
    /// <param name="index">The target position inside the container.</param>
    /// <returns>True when the tree changed.</returns>
    public bool Move(string id, string? parentId, int index)
    {
        if (!PageTree.TryLocate(Document.Sections, id, out var source, out var sourceIndex))
        {
            return false;
        }

        var node = source[sourceIndex];
        List<PageSection> target;

        if (parentId is null)
        {
            target = Document.Sections;
        }
        else
        {
            var parent = PageTree.Find(Document.Sections, parentId);

            if (parent is null ||
                !AcceptsChildren(parent) ||
                PageTree.IsSelfOrDescendant(node, parentId))
            {
                return false;
            }

            target = parent.Children;
        }

        if (ReferenceEquals(source, target) && (index == sourceIndex || index == sourceIndex + 1))
        {
            return false;
        }

        // `index` is an insertion point in the list *before* the node is taken out, so the clamp
        // uses the pre-removal count and the removal shifts every later position down by one.
        var insert = Math.Clamp(index, 0, target.Count);
        var sameList = ReferenceEquals(source, target);
        source.RemoveAt(sourceIndex);

        if (sameList && sourceIndex < insert)
        {
            insert--;
        }

        target.Insert(insert, node);
        SelectedId = node.Id;
        Notify(commit: true);
        return true;
    }

    /// <summary>Moves a node one position up inside its container.</summary>
    /// <param name="id">The node id.</param>
    public bool MoveUp(string id) => MoveBy(id, -1);

    /// <summary>Moves a node one position down inside its container.</summary>
    /// <param name="id">The node id.</param>
    public bool MoveDown(string id) => MoveBy(id, 1);

    /// <summary>True when <paramref name="id"/> resolves to a container.</summary>
    /// <param name="id">The node id, possibly <c>null</c>.</param>
    public bool AcceptsChildren(string? id) =>
        PageTree.Find(Document.Sections, id) is { } node && AcceptsChildren(node);

    /// <summary>True when <paramref name="node"/> resolves to a container.</summary>
    /// <param name="node">The node.</param>
    public bool AcceptsChildren(PageSection node) => Catalog.Find(node.Block)?.AcceptsChildren == true;

    /// <summary>The node's index and its sibling count, for the move buttons.</summary>
    /// <param name="id">The node id.</param>
    public (int Index, int Count) Position(string id) =>
        PageTree.TryLocate(Document.Sections, id, out var container, out var index)
            ? (index, container.Count)
            : (-1, 0);

    /// <summary>Removes every node.</summary>
    public void Clear()
    {
        if (Document.Sections.Count == 0)
        {
            return;
        }

        Document.Sections.Clear();
        SelectedId = null;
        Notify(commit: true);
    }

    /// <summary>Raises <see cref="Changed"/>, optionally recording an undo step.</summary>
    /// <param name="commit">True pushes the current document onto the undo stack.</param>
    public void Notify(bool commit)
    {
        if (commit)
        {
            _history.Push(ToJson());
        }

        Changed?.Invoke();
    }

    /// <summary>Restores the previous snapshot.</summary>
    /// <returns>True when the document changed.</returns>
    public bool Undo() => Restore(_history.Undo());

    /// <summary>Restores the next snapshot.</summary>
    /// <returns>True when the document changed.</returns>
    public bool Redo() => Restore(_history.Redo());

    private List<PageSection> ResolveParent(string? parentId, out PageSection? parent)
    {
        parent = PageTree.Find(Document.Sections, parentId);

        return parent is not null && AcceptsChildren(parent) ? parent.Children : Document.Sections;
    }

    private bool Restore(string? json)
    {
        if (json is null || !PageDocumentJson.TryDeserialize(json, out var document))
        {
            return false;
        }

        Document = document;
        DocumentVersion++;
        SelectedId = PageTree.Find(Document.Sections, SelectedId)?.Id
            ?? Document.Sections.FirstOrDefault()?.Id;

        Changed?.Invoke();
        return true;
    }

    private bool MoveBy(string id, int delta)
    {
        if (!PageTree.TryLocate(Document.Sections, id, out var container, out var index))
        {
            return false;
        }

        var target = index + delta;

        if (target < 0 || target >= container.Count)
        {
            return false;
        }

        var node = container[index];
        container.RemoveAt(index);
        container.Insert(target, node);
        SelectedId = node.Id;
        Notify(commit: true);
        return true;
    }
}
