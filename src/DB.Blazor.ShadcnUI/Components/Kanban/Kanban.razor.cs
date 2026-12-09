using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A data-driven Kanban board with pointer and keyboard drag-and-drop between and inside columns.
/// </summary>
/// <remarks>
/// <para>
/// The port follows the ReUI <c>kanban</c> contract (columns of cards, a cross-column move event
/// carrying the old and new container/index) but renders the shadcn/ui markup of this library and
/// replaces dnd-kit with <c>dp-kanban.js</c>: a pointer gesture, a placeholder and an auto-scroll
/// drive the DOM, and only the final drop is reported to .NET.
/// </para>
/// <para>
/// <see cref="Columns"/> is the source of truth. A move is applied locally so an uncontrolled
/// board stays stable, and <see cref="CardMoved"/> tells the host what changed; a new
/// <see cref="Columns"/> reference (or a new id order) wins on the next render.
/// </para>
/// </remarks>
public partial class Kanban : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-kanban.js";

    private readonly List<KanbanColumn> _columns = [];
    private IReadOnlyList<KanbanColumn>? _columnsReference;
    private List<string> _snapshot = [];
    private IJSObjectReference? _module;
    private DotNetObjectReference<Kanban>? _self;
    private ElementReference _root;
    private string? _boundSignature;
    private bool _bound;
    private bool _disposed;

    /// <summary>The JS runtime used by <c>dp-kanban.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The board columns and their cards, in display order.</summary>
    [Parameter]
    public IReadOnlyList<KanbanColumn> Columns { get; set; } = [];

    /// <summary>Raised after a pointer or keyboard drop with the old/new column and indices.</summary>
    [Parameter]
    public EventCallback<KanbanMove> CardMoved { get; set; }

    /// <summary>Disables dragging, keyboard movement and the add-card buttons.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Enables dragging and keyboard reordering; <c>true</c> by default.</summary>
    [Parameter]
    public bool Sortable { get; set; } = true;

    /// <summary>Renders the add-card button of every column.</summary>
    [Parameter]
    public bool AddCard { get; set; } = true;

    /// <summary>
    /// Also renders the add-card button. It composes with <see cref="AddCard"/>: the button only
    /// appears when both are <c>true</c>. Defaults to <c>true</c>.
    /// </summary>
    [Parameter]
    public bool ShowAddCard { get; set; } = true;

    /// <summary>Text of the add-card button; defaults to "Add card".</summary>
    [Parameter]
    public string? AddCardText { get; set; }

    /// <summary>Invoked when the add-card button of a column is clicked.</summary>
    [Parameter]
    public Func<KanbanColumn, Task>? AddCardAsync { get; set; }

    /// <summary>Raised with the card after a click on a card (the drag gesture is unaffected).</summary>
    [Parameter]
    public EventCallback<KanbanCard> CardClicked { get; set; }

    /// <summary>
    /// Replaces the whole built-in content of a column (its header, cards and add-card button)
    /// with custom markup. The column <c>section</c> and its data attributes stay in place.
    /// </summary>
    [Parameter]
    public RenderFragment<KanbanColumn>? ColumnTemplate { get; set; }

    /// <summary>Accessible name of the board; <c>Kanban board</c> by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Replaces the built-in card body; the outer card element and its data attributes stay.</summary>
    [Parameter]
    public RenderFragment<KanbanCard>? CardTemplate { get; set; }

    /// <summary>Side-by-side (default) or stacked columns.</summary>
    [Parameter]
    public KanbanOrientation Orientation { get; set; }

    /// <summary>The columns the component currently renders.</summary>
    public IReadOnlyList<KanbanColumn> CurrentColumns => _columns;

    /// <inheritdoc />
    protected override string SlotName => "kanban";

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Kanban board");

    private string EffectiveAddCardText => AddCardText ?? ShadcnLocalizer.Get("Add card");

    private bool ShowAddCardButton => AddCard && ShowAddCard;

    private string? Classes => MergeClass(Cx(
        "cn-kanban flex w-full gap-2 overflow-x-auto",
        Orientation == KanbanOrientation.Vertical ? "flex-col overflow-visible" : "flex-row items-start"));

    private string ColumnClasses => Cx(
        "cn-kanban-column flex w-72 shrink-0 flex-col gap-2 rounded-md border border-border bg-muted p-2",
        Orientation == KanbanOrientation.Vertical ? "w-full" : null)!;

    private string ContentClasses => "cn-kanban-column-content flex min-h-24 flex-col gap-2";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(Columns, _columnsReference))
        {
            _columnsReference = Columns;
            Adopt(Columns);
            return;
        }

        var snapshot = Snapshot(Columns);
        if (!snapshot.SequenceEqual(_snapshot, StringComparer.Ordinal))
        {
            Adopt(Columns);
        }
    }

    /// <summary>Moves a card and raises <see cref="CardMoved"/>.</summary>
    /// <param name="cardId">The card identifier.</param>
    /// <param name="fromColumnId">The column the card currently belongs to.</param>
    /// <param name="fromIndex">Its zero-based index in that column.</param>
    /// <param name="toColumnId">The destination column.</param>
    /// <param name="toIndex">The final zero-based index in the destination column.</param>
    public async Task MoveAsync(
        string cardId,
        string fromColumnId,
        int fromIndex,
        string toColumnId,
        int toIndex)
    {
        if (_disposed || Disabled || !Sortable)
        {
            return;
        }

        var source = FindColumn(fromColumnId);
        var target = FindColumn(toColumnId);
        if (source is null || target is null)
        {
            return;
        }

        var card = source.Cards.FirstOrDefault(
            item => string.Equals(item.Id, cardId, StringComparison.Ordinal));
        if (card is null)
        {
            return;
        }

        var actualFrom = IndexOf(source.Cards, cardId);
        var limit = ReferenceEquals(source, target)
            ? Math.Max(0, target.Cards.Count - 1)
            : target.Cards.Count;
        var actualTo = Math.Clamp(toIndex, 0, limit);
        var targetCount = target.Cards.Count;
        if (ReferenceEquals(source, target))
        {
            if (actualFrom == actualTo)
            {
                return;
            }

            var reordered = source.Cards.ToList();
            reordered.RemoveAt(actualFrom);
            reordered.Insert(Math.Clamp(actualTo, 0, reordered.Count), card);
            ReplaceColumn(source, source with { Cards = reordered });
        }
        else
        {
            var fromCards = source.Cards.Where(item => !ReferenceEquals(item, card)).ToArray();
            var toCards = target.Cards.ToList();
            toCards.Insert(Math.Clamp(actualTo, 0, toCards.Count), card);
            ReplaceColumn(source, source with { Cards = fromCards });
            ReplaceColumn(target, target with { Cards = toCards });
        }

        await CardMoved.InvokeAsync(new KanbanMove(
            card,
            cardId,
            fromColumnId,
            actualFrom,
            toColumnId,
            Math.Clamp(actualTo, 0, targetCount)));
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Alias of <see cref="MoveAsync"/> for callers that name the event.</summary>
    /// <param name="cardId">The card identifier.</param>
    /// <param name="fromColumnId">The source column.</param>
    /// <param name="fromIndex">The source index.</param>
    /// <param name="toColumnId">The destination column.</param>
    /// <param name="toIndex">The final destination index.</param>
    public Task MoveCardAsync(
        string cardId,
        string fromColumnId,
        int fromIndex,
        string toColumnId,
        int toIndex) =>
        MoveAsync(cardId, fromColumnId, fromIndex, toColumnId, toIndex);

    /// <summary>The JS entry point: <c>invokeMethodAsync("OnMoveAsync", cardId, from, fromIndex, to, toIndex)</c>.</summary>
    /// <param name="cardId">The card identifier.</param>
    /// <param name="fromColumnId">The source column.</param>
    /// <param name="fromIndex">The source index.</param>
    /// <param name="toColumnId">The destination column.</param>
    /// <param name="toIndex">The final destination index.</param>
    [JSInvokable]
    public Task OnMoveAsync(
        string cardId,
        string fromColumnId,
        int fromIndex,
        string toColumnId,
        int toIndex) =>
        MoveAsync(cardId, fromColumnId, fromIndex, toColumnId, toIndex);

    /// <summary>Requests a new card for <paramref name="column"/> through <see cref="AddCardAsync"/>.</summary>
    /// <param name="column">The column whose add-card button was clicked.</param>
    public async Task RequestAddCardAsync(KanbanColumn column)
    {
        if (_disposed || Disabled || AddCardAsync is null)
        {
            return;
        }

        await AddCardAsync(column);
    }

    /// <summary>Raises <see cref="CardClicked"/> for a card.</summary>
    /// <param name="card">The clicked card.</param>
    public async Task ClickCardAsync(KanbanCard card)
    {
        await CardClicked.InvokeAsync(card);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        var signature = BuildSignature();
        if (_bound && string.Equals(signature, _boundSignature, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            _bound = true;
            _boundSignature = signature;
            await ShadcnJs.InvokeVoidAsync(_module, "bindKanban", _root, _self, new
            {
                disabled = Disabled,
                sortable = Sortable,
                orientation = Orientation.ToDataValue(),
                columns = _columns.Select(column => new
                {
                    id = column.Id,
                    cards = column.Cards.Select(card => card.Id).ToArray(),
                }).ToArray(),
                labels = new
                {
                    grabbed = "Picked up {0}",
                    moved = "Moved {0} to {1}",
                    dropped = "Dropped {0} in {1}",
                    cancelled = "Move cancelled",
                    instructions =
                        "Press Space to pick up a card, use the arrow keys to move it, " +
                        "Space or Enter to drop it and Escape to cancel.",
                },
            });
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "unbindKanban", _root);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        _self?.Dispose();
        GC.SuppressFinalize(this);
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;

    private void Adopt(IReadOnlyList<KanbanColumn>? columns)
    {
        _columns.Clear();
        if (columns is not null)
        {
            _columns.AddRange(columns);
        }

        _snapshot = Snapshot(columns);
    }

    private static List<string> Snapshot(IReadOnlyList<KanbanColumn>? columns)
    {
        var snapshot = new List<string>(columns?.Count ?? 0);
        if (columns is null)
        {
            return snapshot;
        }

        foreach (var column in columns)
        {
            snapshot.Add(column.Id);
            snapshot.Add(column.Title);
            snapshot.Add(column.Cards.Count.ToString(CultureInfo.InvariantCulture));
            foreach (var card in column.Cards)
            {
                snapshot.Add(card.Id);
            }
        }

        return snapshot;
    }

    private KanbanColumn? FindColumn(string id)
    {
        foreach (var column in _columns)
        {
            if (string.Equals(column.Id, id, StringComparison.Ordinal))
            {
                return column;
            }
        }

        return null;
    }

    private static int IndexOf(IReadOnlyList<KanbanCard> cards, string cardId)
    {
        for (var index = 0; index < cards.Count; index++)
        {
            if (string.Equals(cards[index].Id, cardId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private void ReplaceColumn(KanbanColumn original, KanbanColumn updated)
    {
        var index = _columns.IndexOf(original);
        if (index >= 0)
        {
            _columns[index] = updated;
        }
    }

    private string BuildSignature()
    {
        var builder = new StringBuilder(64);
        builder.Append(Orientation.ToDataValue())
            .Append(Disabled ? "|1" : "|0")
            .Append(Sortable ? "1" : "0")
            .Append(AddCard ? "1" : "0");
        foreach (var column in _columns)
        {
            builder.Append('|').Append(column.Id).Append(':').Append(column.Cards.Count);
            foreach (var card in column.Cards)
            {
                builder.Append(',').Append(card.Id);
            }
        }

        return builder.ToString();
    }

    private string ColumnId(KanbanColumn column) => $"{ElementId}-column-{column.Id}";

    private string ColumnHeaderId(KanbanColumn column) => $"{ColumnId(column)}-header";

    private string CardClasses(bool disabled) => Cx(
        "cn-kanban-card flex flex-col gap-1 rounded-md border border-border bg-background p-2 text-sm",
        disabled ? "opacity-60" : null)!;

    private string CardTabIndex(bool disabled) => disabled || Disabled || !Sortable ? "-1" : "0";

    private string DueText(KanbanCard card) =>
        card.Due is { } due ? due.ToString("d MMM", ShadcnLocalizer.CurrentCulture) : string.Empty;

    private bool WipExceeded(KanbanColumn column) =>
        column.WipLimit is { } limit && column.Cards.Count > limit;
}
