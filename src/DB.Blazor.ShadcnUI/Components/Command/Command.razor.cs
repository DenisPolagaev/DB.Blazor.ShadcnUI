using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Command : ShadcnPart
{
    private ElementReference _root;
    private IJSObjectReference? _module;
    private IReadOnlyList<CommandEntry>? _groupedSource;
    private IReadOnlyList<(string? Key, IReadOnlyList<CommandEntry> Items)>? _groupedItems;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>The accessible name of the listbox.</summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>Filters the items by the input value (cmdk's <c>shouldFilter</c>, on by default).</summary>
    [Parameter] public bool ShouldFilter { get; set; } = true;

    /// <summary>Wraps the selection at the ends (cmdk's <c>loop</c>).</summary>
    [Parameter] public bool Loop { get; set; }

    /// <summary>Data-driven items rendered instead of <see cref="ShadcnPart.ChildContent"/>: the root generates the input, list, empty state, groups and items.</summary>
    [Parameter] public IReadOnlyList<CommandEntry>? Items { get; set; }

    /// <summary>Replaces the default label/shortcut content of each <see cref="Items"/> entry.</summary>
    [Parameter] public RenderFragment<CommandEntry>? ItemTemplate { get; set; }

    /// <summary>Raised with the selected entry before the entry's own <see cref="CommandEntry.OnSelect"/> callback runs.</summary>
    [Parameter] public EventCallback<CommandEntry> OnSelect { get; set; }

    /// <summary>Renders the search input in the data-driven mode; <see langword="true"/> by default.</summary>
    [Parameter] public bool ShowInput { get; set; } = true;

    /// <summary>Placeholder of the generated search input.</summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>Text of the empty state in the data-driven mode; localizes to "No results found" by default.</summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>The generated entries grouped by <see cref="CommandEntry.Group"/>, preserving declaration order.</summary>
    internal IReadOnlyList<(string? Key, IReadOnlyList<CommandEntry> Items)> GroupedItems
    {
        get
        {
            if (ReferenceEquals(_groupedSource, Items) && _groupedItems is not null)
            {
                return _groupedItems;
            }

            _groupedSource = Items;
            _groupedItems = Items?.GroupBy(entry => entry.Group)
                .Select(group => (group.Key, (IReadOnlyList<CommandEntry>)group.ToList()))
                .ToList() ?? [];
            return _groupedItems;
        }
    }

    /// <summary>The id of the list, used by the input's <c>aria-controls</c>.</summary>
    public string ListId => $"{ElementId}-list";

    /// <summary>Runs the root and entry callbacks of a generated item.</summary>
    /// <param name="entry">The selected entry.</param>
    public async Task HandleItemSelectedAsync(CommandEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await OnSelect.InvokeAsync(entry);
        if (entry.OnSelect is { } callback)
        {
            await callback(entry);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            await ShadcnJs.InvokeVoidAsync(_module, "bindCommand", _root);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {

        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    private string? Classes => MergeClass("cn-command flex size-full flex-col overflow-hidden");
}
