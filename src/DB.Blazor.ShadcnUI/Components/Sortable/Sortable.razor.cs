using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Sortable</c> (ReUI): a pointer- and keyboard-driven reorderable list.
/// </summary>
/// <remarks>
/// <para>
/// The drag itself lives in <c>dp-sortable.js</c>; it moves the real DOM nodes (including the
/// placeholder gap and the auto-scroll near the viewport edges) and reports the final old/new
/// indices once, on drop, through <see cref="OnReorderAsync"/>. There is no .NET round-trip per
/// frame.
/// </para>
/// <para>
/// Keyboard reordering follows the dnd-kit model: Space lifts an item, the arrow keys move it,
/// Space or Enter drops it and Escape cancels. The module announces every step through the live
/// region rendered by the component, so the list is usable with a screen reader.
/// </para>
/// <para>
/// <see cref="Items"/> is the source order. A reorder is reported through <see cref="Reorder"/> and
/// the component keeps the new order locally until the parent supplies a different
/// <see cref="Items"/> reference (or mutates the same list), so an uncontrolled parent still sees a
/// stable list.
/// </para>
/// </remarks>
public partial class Sortable : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-sortable.js";

    private readonly List<SortableItem> _order = [];
    private IReadOnlyList<SortableItem>? _itemsReference;
    private List<string> _itemIdsSnapshot = [];
    private IReadOnlyList<SortableItemContext>? _contexts;
    private IJSObjectReference? _module;
    private DotNetObjectReference<Sortable>? _self;
    private string? _boundSignature;
    private ElementReference _root;
    private bool _bound;
    private bool _disposed;

    /// <summary>Injected JS runtime used by <c>dp-sortable.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The items in their initial order. Ids must be unique and non-empty.</summary>
    [Parameter]
    public IReadOnlyList<SortableItem>? Items { get; set; }

    /// <summary>Raised after a pointer or keyboard drop with the old and new indices.</summary>
    [Parameter]
    public EventCallback<SortableReorderEventArgs> Reorder { get; set; }

    /// <summary>Disables dragging and keyboard reordering.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The flow of the list; drives which pointer/keyboard axis moves an item.</summary>
    [Parameter]
    public SortableAxis Axis { get; set; } = SortableAxis.Vertical;

    /// <summary>Only the rendered handle starts a drag, not the whole item.</summary>
    [Parameter]
    public bool HandleOnly { get; set; }

    /// <summary>Renders a handle button in every item.</summary>
    [Parameter]
    public bool ShowHandle { get; set; }

    /// <summary>Enables the CSS transition the module applies while items make room for a drag.</summary>
    [Parameter]
    public bool Animated { get; set; } = true;

    /// <summary>Replaces the default item content. The handle stays in place.</summary>
    [Parameter]
    public RenderFragment<SortableItemContext>? ItemTemplate { get; set; }

    /// <summary>Content rendered after the sortable items (for example a footer).</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Accessible name of the list; localizes to "Sortable list" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The order the component currently renders.</summary>
    public IReadOnlyList<SortableItem> CurrentItems => _order;

    /// <inheritdoc />
    protected override string SlotName => "sortable";

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("SortableList");

    private string InstructionsId => $"{ElementId}-instructions";

    private string? Classes => MergeClass(
        Axis == SortableAxis.Vertical
            ? "cn-sortable flex w-full flex-col gap-2"
            : Axis == SortableAxis.Horizontal
                ? "cn-sortable flex w-full flex-row flex-wrap gap-2"
                : "cn-sortable grid w-full grid-cols-2 gap-2 sm:grid-cols-3");

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(_itemsReference, Items))
        {
            _itemsReference = Items;
            _order.Clear();
            if (Items is not null)
            {
                _order.AddRange(Items);
            }

            _itemIdsSnapshot = IdsOf(Items);
            _contexts = null;
            return;
        }

        // The same list instance can be reordered in place by the consumer; a different id order
        // is the signal that the new order won.
        var ids = IdsOf(Items);
        if (!ids.SequenceEqual(_itemIdsSnapshot, StringComparer.Ordinal))
        {
            _order.Clear();
            if (Items is not null)
            {
                _order.AddRange(Items);
            }

            _itemIdsSnapshot = ids;
        }

        _contexts = null;
    }

    /// <summary>
    /// Moves an item and raises <see cref="Reorder"/>. The JS module calls this after a drop; it is
    /// public so a host can drive the same behaviour from a keyboard shortcut or a button.
    /// </summary>
    /// <param name="oldIndex">The current zero-based index.</param>
    /// <param name="newIndex">The destination zero-based index.</param>
    public async Task MoveAsync(int oldIndex, int newIndex)
    {
        if (_disposed
            || Disabled
            || oldIndex < 0
            || oldIndex >= _order.Count
            || newIndex < 0
            || newIndex >= _order.Count
            || oldIndex == newIndex)
        {
            return;
        }

        var item = _order[oldIndex];
        if (item.Disabled)
        {
            return;
        }

        _order.RemoveAt(oldIndex);
        _order.Insert(newIndex, item);
        _contexts = null;

        await Reorder.InvokeAsync(new SortableReorderEventArgs(item, oldIndex, newIndex));
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Alias of <see cref="MoveAsync"/> for hosts that prefer the event's name.</summary>
    /// <param name="oldIndex">The current zero-based index.</param>
    /// <param name="newIndex">The destination zero-based index.</param>
    public Task ReorderAsync(int oldIndex, int newIndex) => MoveAsync(oldIndex, newIndex);

    /// <summary>The JS entry point: <c>DotNet.invokeMethodAsync("OnReorderAsync", oldIndex, newIndex)</c>.</summary>
    /// <param name="oldIndex">The index the item had before the drag.</param>
    /// <param name="newIndex">The index the item has after the drag.</param>
    [JSInvokable]
    public Task OnReorderAsync(int oldIndex, int newIndex) => MoveAsync(oldIndex, newIndex);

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
            await ShadcnJs.InvokeVoidAsync(_module, "bindSortable", _root, _self, new
            {
                axis = Axis.ToDataValue(),
                disabled = Disabled,
                handleOnly = HandleOnly,
                showHandle = ShowHandle,
                animated = Animated,
                itemIds = _order.Select(item => item.Id).ToArray(),
                labels = new
                {
                    grabbed = ShadcnLocalizer.Get("SortableGrabbed"),
                    moved = ShadcnLocalizer.Get("SortableMoved"),
                    dropped = ShadcnLocalizer.Get("SortableDropped"),
                    cancelled = ShadcnLocalizer.Get("SortableCancelled"),
                    instructions = ShadcnLocalizer.Get("SortableInstructions"),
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
                await ShadcnJs.InvokeVoidAsync(_module, "unbindSortable", _root);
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

    private static List<string> IdsOf(IReadOnlyList<SortableItem>? items) =>
        items is null ? [] : items.Select(item => item.Id).ToList();

    private string BuildSignature()
    {
        var builder = new StringBuilder(Axis.ToDataValue());
        builder.Append('|').Append(Disabled ? '1' : '0')
            .Append(HandleOnly ? '1' : '0')
            .Append(ShowHandle ? '1' : '0')
            .Append(Animated ? '1' : '0');
        foreach (var item in _order)
        {
            builder.Append('|').Append(item.Id).Append(item.Disabled ? ":1" : ":0");
        }

        return builder.ToString();
    }

    private string ItemLabel(SortableItem item) =>
        item.Label ?? item.Value?.ToString() ?? item.Id;

    private string HandleLabel(SortableItem item) =>
        ShadcnLocalizer.Format("Move {0}", ItemLabel(item));

    private string ItemId(int index) => $"{ElementId}-item-{index}";

    private IReadOnlyList<SortableItemContext> Contexts() =>
        _contexts ??= _order.Select((item, index) => new SortableItemContext { Item = item, Index = index }).ToList();

    private string ItemClasses(SortableItemContext context)
    {
        var classes = "cn-sortable-item group/sortable-item flex items-center gap-2 rounded-md border border-border bg-background p-2 text-sm outline-none";
        classes += Axis == SortableAxis.Vertical
            ? " w-full"
            : " min-w-40";
        if (context.Disabled || Disabled)
        {
            classes += " pointer-events-none opacity-50";
        }

        return classes;
    }
}
