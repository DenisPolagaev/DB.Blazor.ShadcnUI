using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Master-detail half of <see cref="DataTable{TItem}"/>: the side-by-side split panel with a
/// resizable divider, the asynchronous detail loader with loading/error states and the active-row
/// behaviour of the split mode.
/// </summary>
public partial class DataTable<TItem>
{
    private readonly Dictionary<string, RenderFragment<TItem>> _detailContent = new(StringComparer.Ordinal);
    private readonly HashSet<string> _detailLoading = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _detailErrors = new(StringComparer.Ordinal);
    private IReadOnlyList<TItem>? _detailItemsSnapshot;
    private double? _detailPanelWidth;
    private double _detailPanelWidthParameter;
    private bool _detailResizeBound;
    private string? _boundDetailResizeSignature;

    /// <summary>
    /// Asynchronous detail loader for <see cref="DataTableRowDetailMode.Inline"/>,
    /// <see cref="DataTableRowDetailMode.Sheet"/> and <see cref="DataTableRowDetailMode.Split"/>.
    /// The fragment is loaded once per expansion key and cached until
    /// <see cref="ClearRowDetailCache"/> or an <see cref="Items"/> replacement.
    /// </summary>
    [Parameter]
    public Func<TItem, Task<RenderFragment<TItem>>>? LoadRowDetail { get; set; }

    /// <summary>Content shown while <see cref="LoadRowDetail"/> is in flight.</summary>
    [Parameter]
    public RenderFragment<TItem>? RowDetailLoadingTemplate { get; set; }

    /// <summary>Content shown when <see cref="LoadRowDetail"/> throws.</summary>
    [Parameter]
    public RenderFragment<TItem>? RowDetailErrorTemplate { get; set; }

    /// <summary>Error text of the default error template. Defaults to "Could not load row details.".</summary>
    [Parameter]
    public string? RowDetailErrorText { get; set; }

    /// <summary>
    /// Initial width in pixels of the <see cref="DataTableRowDetailMode.Split"/> detail panel.
    /// Defaults to <c>360</c>.
    /// </summary>
    [Parameter]
    public double DetailPanelWidth { get; set; } = 360;

    /// <summary>Minimum width in pixels of the split detail panel. Defaults to <c>240</c>.</summary>
    [Parameter]
    public double DetailPanelMinWidth { get; set; } = 240;

    /// <summary>Maximum width in pixels of the split detail panel. Defaults to <c>720</c>.</summary>
    [Parameter]
    public double DetailPanelMaxWidth { get; set; } = 720;

    /// <summary>Whether the split detail panel renders a draggable resize divider. Defaults to <c>true</c>.</summary>
    [Parameter]
    public bool DetailPanelResizable { get; set; } = true;

    /// <summary>Raised when the user resizes the split detail panel.</summary>
    [Parameter]
    public EventCallback<double> DetailPanelWidthChanged { get; set; }

    /// <summary>Heading of the split detail panel. Defaults to the localized "Details".</summary>
    [Parameter]
    public string? DetailPanelTitle { get; set; }

    private bool HasRowDetail => RowDetail is not null || LoadRowDetail is not null;

    private bool HasSplitDetail => HasRowDetail && RowDetailMode == DataTableRowDetailMode.Split;

    private string EffectiveDetailPanelTitle => DetailPanelTitle ?? ShadcnLocalizer.Get("Details");

    private string EffectiveDetailErrorText => RowDetailErrorText ?? "Could not load row details.";

    private double EffectiveDetailPanelWidth => _detailPanelWidth ?? DetailPanelWidth;

    private string? DetailPanelStyle => HasSplitDetail
        ? "width: " +
          ClampDetailPanelWidth(EffectiveDetailPanelWidth).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
          "px; max-width: 100%;"
        : null;

    private double ClampDetailPanelWidth(double width)
    {
        if (!double.IsFinite(width))
        {
            width = DetailPanelWidth;
        }

        var min = Math.Max(80d, DetailPanelMinWidth);
        var max = Math.Max(min, DetailPanelMaxWidth);
        return Math.Clamp(width, min, max);
    }

    private void SyncDetailPanelWidth()
    {
        if (_detailPanelWidth is null ||
            Math.Abs(_detailPanelWidthParameter - DetailPanelWidth) > 0.01d)
        {
            _detailPanelWidthParameter = DetailPanelWidth;
            _detailPanelWidth = ClampDetailPanelWidth(DetailPanelWidth);
        }
    }

    /// <summary>Forgets every cached <see cref="LoadRowDetail"/> result and error so the next expansion reloads.</summary>
    public void ClearRowDetailCache()
    {
        _detailContent.Clear();
        _detailErrors.Clear();
        _detailLoading.Clear();
        Invalidate();
    }

    /// <summary>Drops the detail cache when the row source is replaced.</summary>
    private void TrackDetailDataSource()
    {
        if (ReferenceEquals(_detailItemsSnapshot, Items))
        {
            return;
        }

        _detailItemsSnapshot = Items;
        _detailContent.Clear();
        _detailErrors.Clear();
        _detailLoading.Clear();
    }

    /// <summary>The item row whose detail is currently active in the split panel.</summary>
    private DataTableLeaf? ActiveDetailLeaf
    {
        get
        {
            if (!HasSplitDetail)
            {
                return null;
            }

            foreach (var row in View.DisplayRows)
            {
                if (row is DataTableItemRow itemRow && _expandedRows.Contains(ExpansionKey(itemRow.Leaf)))
                {
                    return itemRow.Leaf;
                }
            }

            foreach (var row in View.PinnedTopRows)
            {
                if (_expandedRows.Contains(ExpansionKey(row.Leaf)))
                {
                    return row.Leaf;
                }
            }

            foreach (var row in View.PinnedBottomRows)
            {
                if (_expandedRows.Contains(ExpansionKey(row.Leaf)))
                {
                    return row.Leaf;
                }
            }

            return null;
        }
    }

    /// <summary>Starts the async detail load after a render, when the row is expanded and not cached yet.</summary>
    private void AfterRenderDetails()
    {
        if (_disposed || LoadRowDetail is null)
        {
            return;
        }

        foreach (var row in View.DisplayRows)
        {
            if (row is DataTableItemRow itemRow && IsRowExpanded(itemRow.Leaf))
            {
                EnsureDetailLoaded(itemRow.Leaf);
            }
        }

        foreach (var row in View.PinnedTopRows)
        {
            if (IsRowExpanded(row.Leaf))
            {
                EnsureDetailLoaded(row.Leaf);
            }
        }

        foreach (var row in View.PinnedBottomRows)
        {
            if (IsRowExpanded(row.Leaf))
            {
                EnsureDetailLoaded(row.Leaf);
            }
        }
    }

    private void EnsureDetailLoaded(DataTableLeaf leaf)
    {
        if (LoadRowDetail is null)
        {
            return;
        }

        var key = ExpansionKey(leaf);
        if (_detailContent.ContainsKey(key) || _detailLoading.Contains(key) || _detailErrors.ContainsKey(key))
        {
            return;
        }

        _ = LoadRowDetailCoreAsync(key, leaf.Item);
    }

    private async Task LoadRowDetailCoreAsync(string key, TItem item)
    {
        var load = LoadRowDetail;
        if (load is null)
        {
            return;
        }

        _detailLoading.Add(key);
        Invalidate();
        StateHasChanged();
        try
        {
            var fragment = await load(item);
            if (_disposed)
            {
                return;
            }

            _detailContent[key] = fragment ?? (_ => _ => { });
        }
        catch (Exception)
        {
            _detailErrors[key] = EffectiveDetailErrorText;
        }
        finally
        {
            _detailLoading.Remove(key);
            if (!_disposed)
            {
                Invalidate();
                StateHasChanged();
            }
        }
    }

    /// <summary>Collapses the active split/sheet detail.</summary>
    public async Task CollapseDetailAsync()
    {
        if (_expandedRows.Count == 0)
        {
            return;
        }

        _expandedRows.Clear();
        _detailSheetOpen = false;
        Invalidate();
        StateHasChanged();
        await ExpandedRowIdsChanged.InvokeAsync(SnapshotExpandedRows());
        await RaiseStateChangedAsync();
    }

    /// <summary>
    /// Makes <paramref name="leaf"/> the single active detail row (the split-panel behaviour). The
    /// row id (or generated key when <see cref="RowId"/> is unset) is used as its expansion key.
    /// </summary>
    private async Task SetSplitDetailAsync(DataTableLeaf leaf)
    {
        if (!HasSplitDetail)
        {
            return;
        }

        var key = ExpansionKey(leaf);
        if (_expandedRows.Count == 1 && _expandedRows.Contains(key))
        {
            return;
        }

        _expandedRows.Clear();
        _expandedRows.Add(key);
        EnsureDetailLoaded(leaf);
        Invalidate();
        StateHasChanged();
        await ExpandedRowIdsChanged.InvokeAsync(SnapshotExpandedRows());
        await RaiseStateChangedAsync();
    }

    /// <summary>The DOM id of the detail target a row's expander controls.</summary>
    private string DetailTargetId(DataTableLeaf leaf) =>
        RowDetailMode switch
        {
            DataTableRowDetailMode.Split => DetailPanelElementId,
            DataTableRowDetailMode.Sheet => DetailSheetElementId,
            _ => DetailRowElementId(leaf),
        };

    private string DetailRowElementId(DataTableLeaf leaf) =>
        ElementId + "-detail-" + SafeId(ExpansionKey(leaf));

    private string DetailSheetElementId => ElementId + "-detail-sheet";

    private string DetailPanelElementId => ElementId + "-detail-panel";

    private static string SafeId(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length);
        foreach (var character in value)
        {
            builder.Append(char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '_');
        }

        return builder.Length == 0 ? "row" : builder.ToString();
    }

    private string DetailResizeSignature() =>
        HasSplitDetail && DetailPanelResizable ? "1" : "0";

    private async Task SyncDetailResizeAsync()
    {
        var signature = DetailResizeSignature();
        if (string.Equals(signature, _boundDetailResizeSignature, StringComparison.Ordinal))
        {
            return;
        }

        if (!HasSplitDetail || !DetailPanelResizable)
        {
            await UnbindDetailResizeAsync();
            _boundDetailResizeSignature = signature;
            return;
        }

        try
        {
            _resizeModule ??= await ShadcnJs.ImportAsync(Js, ResizeModulePath);
            if (_resizeModule is null)
            {
                return;
            }

            _resizeReference ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_resizeModule, "bindDetailResize", _rootElement, _resizeReference);
            _detailResizeBound = true;
            _boundDetailResizeSignature = signature;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _detailResizeBound = false;
        }
    }

    private async Task UnbindDetailResizeAsync()
    {
        if (!_detailResizeBound || _resizeModule is null)
        {
            _detailResizeBound = false;
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_resizeModule, "unbindDetailResize", _rootElement);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            // A circuit that is already gone must not break disposal.
        }

        _detailResizeBound = false;
    }

    /// <summary>Called by <c>dp-datatable.js</c> when a detail-panel resize drag ends.</summary>
    [JSInvokable]
    public async Task OnDetailResize(double width)
    {
        var clamped = ClampDetailPanelWidth(width);
        _detailPanelWidth = clamped;
        StateHasChanged();
        await DetailPanelWidthChanged.InvokeAsync(clamped);
    }
}
