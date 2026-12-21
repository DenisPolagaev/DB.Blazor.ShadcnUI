using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>ResizablePanelGroup</c> (react-resizable-panels <c>Group</c>): owns the panels, the
/// effective percentages and the pointer-drag coordination with <c>dp-resizable.js</c>.
/// </summary>
/// <remarks>
/// <para>
/// The layout mirrors the React library: the group is a flex container and every panel is
/// <c>flex-grow: &lt;percent&gt;; flex-basis: 0</c>, so nothing is measured in pixels and the group
/// stays responsive. A panel without a <see cref="ResizablePanel.DefaultSize"/> takes an equal
/// share of whatever the explicitly sized panels leave over.
/// </para>
/// <para>
/// The drag itself lives in JS (no .NET round-trip per frame); the final percentages come back
/// once, on pointerup, through <see cref="OnResize"/>. Keyboard resizing, double-click reset and
/// the collapse toggle stay in .NET because they are low-frequency.
/// </para>
/// </remarks>
public partial class ResizablePanelGroup : ShadcnPart, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-resizable.js";

    private readonly List<ResizablePanel> _panels = [];
    private readonly List<ResizableHandle> _handles = [];
    private readonly Dictionary<ResizablePanel, double> _restoreSizes = [];
    private double[] _sizes = [];
    private string? _appliedSignature;
    private string? _boundSignature;
    private IJSObjectReference? _module;
    private DotNetObjectReference<ResizablePanelGroup>? _self;
    private ElementReference _element;
    private bool _bound;
    private bool _disposed;
    private bool _defaultLayoutApplied;
    private bool _loadLayoutApplied;
    private bool _suppressLayoutEvents;
    private IReadOnlyDictionary<string, double>? _layoutSnapshot;
    private IReadOnlyDictionary<string, double>? _loadedLayout;

    /// <summary>Injected JS runtime.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>Resize axis; <c>horizontal</c> (the default) puts the panels side by side.</summary>
    [Parameter]
    public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    /// <summary>Optional accessible name of the panel group. When <c>null</c> (the default) no <c>aria-label</c> is rendered.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>ARIA role of the panel group, <c>group</c> by default.</summary>
    [Parameter]
    public string Role { get; set; } = "group";

    /// <summary>
    /// Controlled layout: panel id to percentage. When set it overrides the panels' default sizes
    /// and the internal distribution; the consumer updates it from <see cref="LayoutChanged"/>.
    /// </summary>
    [Parameter]
    public IReadOnlyDictionary<string, double>? Layout { get; set; }

    /// <summary>
    /// Initial layout used once by an uncontrolled group instead of the panels' default sizes.
    /// </summary>
    [Parameter]
    public IReadOnlyDictionary<string, double>? DefaultLayout { get; set; }

    /// <summary>
    /// Loads a persisted layout once after the first render (for example from local storage or a
    /// preference API). Ignored when <see cref="Layout"/> is supplied.
    /// </summary>
    [Parameter]
    public Func<Task<IReadOnlyDictionary<string, double>?>>? LoadLayout { get; set; }

    /// <summary>Persists the effective layout after every user resize, keyboard resize or reset.</summary>
    [Parameter]
    public Func<IReadOnlyDictionary<string, double>, Task>? SaveLayout { get; set; }

    /// <summary>The effective percentages, one per panel, in visual order.</summary>
    public IReadOnlyList<double> Sizes => _sizes;

    /// <summary>
    /// Raised after every layout change with the percentages keyed by panel id — react-resizable-panels'
    /// <c>onLayoutChange</c>. Panels without an explicit <see cref="ResizablePanel.Id"/> use their
    /// generated id.
    /// </summary>
    [Parameter]
    public EventCallback<IReadOnlyDictionary<string, double>> LayoutChanged { get; set; }

    /// <summary>The id the JS module reports drag results with.</summary>
    internal string GroupId => ElementId;

    /// <summary>True for the default, side-by-side layout.</summary>
    internal bool IsHorizontal => Orientation != ShadcnOrientation.Vertical;

    /// <summary>True once the panel percentages cover every registered panel.</summary>
    internal bool HasSizes => _panels.Count > 0 && _sizes.Length == _panels.Count;

    /// <inheritdoc />
    protected override string SlotName => "resizable-panel-group";

    internal void Register(ResizablePanel panel)
    {
        if (!_panels.Contains(panel))
        {
            _panels.Add(panel);
        }
    }

    internal void Unregister(ResizablePanel panel)
    {
        if (_panels.Remove(panel))
        {
            _restoreSizes.Remove(panel);
        }
    }

    internal void Register(ResizableHandle handle)
    {
        if (!_handles.Contains(handle))
        {
            _handles.Add(handle);
        }
    }

    internal void Unregister(ResizableHandle handle) => _handles.Remove(handle);

    internal int HandleIndex(ResizableHandle handle) => _handles.IndexOf(handle);

    internal ResizablePanel? PanelAt(int index) => index >= 0 && index < _panels.Count ? _panels[index] : null;

    /// <summary>The panel before a handle, i.e. the one its <c>aria-valuenow</c> describes.</summary>
    internal ResizablePanel? PanelBefore(int handleIndex) => PanelAt(handleIndex);

    /// <summary>The panel after a handle.</summary>
    internal ResizablePanel? PanelAfter(int handleIndex) => PanelAt(handleIndex + 1);

    internal double GetSize(ResizablePanel panel)
    {
        var index = _panels.IndexOf(panel);
        return index >= 0 && index < _sizes.Length ? _sizes[index] : panel.FallbackSize;
    }

    internal double GetSizeAt(int index) => index >= 0 && index < _sizes.Length ? _sizes[index] : 0d;

    /// <summary>
    /// Called by <c>dp-resizable.js</c> when a pointer drag ends: the new percentages, one per
    /// panel. Each panel's <see cref="ResizablePanel.SizeChanged"/> is raised from here.
    /// </summary>
    /// <param name="groupId">The group id the module was bound with (informational: the .NET reference is per group).</param>
    /// <param name="sizes">The new percentages in visual order.</param>
    [JSInvokable]
    public async Task OnResize(string? groupId, double[]? sizes)
    {
        if (_disposed || sizes is null || _panels.Count == 0 || sizes.Length != _panels.Count)
        {
            return;
        }

        if (sizes.Any(value => !double.IsFinite(value) || value < 0d || value > 100d) || sizes.Sum() <= 0d)
        {
            return;
        }

        await ApplySizesAsync(sizes);
    }

    /// <summary>Resizes the pair around a handle by a percentage delta (keyboard: 1 %, with Shift 10 %).</summary>
    internal async Task ResizeByAsync(int handleIndex, double delta)
    {
        if (handleIndex < 0 || handleIndex + 1 >= _panels.Count || !double.IsFinite(delta) || delta == 0d)
        {
            return;
        }

        var sizes = CurrentSizes();
        var first = _panels[handleIndex];
        var second = _panels[handleIndex + 1];
        var total = sizes[handleIndex] + sizes[handleIndex + 1];
        if (total <= 0d)
        {
            return;
        }

        var firstSize = ClampForResize(first, sizes[handleIndex] + delta, total);
        var secondSize = ClampForResize(second, total - firstSize, total);
        firstSize = ClampForResize(first, total - secondSize, total);
        secondSize = total - firstSize;

        sizes[handleIndex] = firstSize;
        sizes[handleIndex + 1] = Math.Max(0d, secondSize);
        await ApplySizesAsync(sizes);
    }

    /// <summary>Moves the pair around a handle to the first panel's minimum or maximum (Home / End).</summary>
    internal async Task ResizeToEdgeAsync(int handleIndex, bool toMinimum)
    {
        if (handleIndex < 0 || handleIndex + 1 >= _panels.Count)
        {
            return;
        }

        var sizes = CurrentSizes();
        var total = sizes[handleIndex] + sizes[handleIndex + 1];
        if (total <= 0d)
        {
            return;
        }

        var floor = LowerBound(_panels[handleIndex]);
        var ceiling = total - LowerBound(_panels[handleIndex + 1]);
        var target = toMinimum || ceiling < floor ? floor : ceiling;
        if (ceiling >= floor)
        {
            target = Math.Clamp(target, floor, ceiling);
        }

        sizes[handleIndex] = target;
        sizes[handleIndex + 1] = Math.Max(0d, total - target);
        await ApplySizesAsync(sizes);
    }

    /// <summary>
    /// Collapses or restores the collapsible panel next to a handle (Enter / Space). The panel
    /// before the handle wins; the one after is the fallback.
    /// </summary>
    internal async Task ToggleCollapseAsync(int handleIndex)
    {
        var panel = PanelBefore(handleIndex) is { Collapsible: true } before
            ? before
            : PanelAfter(handleIndex) is { Collapsible: true } after
                ? after
                : null;

        if (panel is null)
        {
            return;
        }

        var index = _panels.IndexOf(panel);
        if (index < 0)
        {
            return;
        }

        var sizes = CurrentSizes();
        var collapsed = Math.Clamp(panel.CollapsedSize, 0d, Math.Max(0d, panel.MinSize));
        if (sizes[index] <= collapsed + 0.0001d)
        {
            var restore = _restoreSizes.TryGetValue(panel, out var remembered)
                ? remembered
                : panel.DefaultSize ?? Math.Max(Math.Max(0d, panel.MinSize), 100d / _panels.Count);
            sizes[index] = ClampToBounds(panel, restore);
        }
        else
        {
            _restoreSizes[panel] = sizes[index];
            sizes[index] = collapsed;
        }

        await ApplySizesAsync(sizes);
    }

    /// <summary>Returns the group to its default distribution (double-clicking a handle).</summary>
    internal async Task ResetAsync()
    {
        if (_disposed)
        {
            return;
        }

        RecomputeSizes();
        await ApplySizesAsync((double[])_sizes.Clone());
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (!ReferenceEquals(_layoutSnapshot, Layout))
        {
            _layoutSnapshot = Layout;
            if (Layout is not null)
            {
                _appliedSignature = null;
            }
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (firstRender && !_loadLayoutApplied && Layout is null && LoadLayout is not null && _panels.Count > 0)
        {
            _loadLayoutApplied = true;
            try
            {
                var saved = await LoadLayout();
                if (saved is not null && TryLayoutValues(saved, out var loaded))
                {
                    _loadedLayout = saved;
                    _suppressLayoutEvents = true;
                    try
                    {
                        await ApplySizesAsync(loaded);
                    }
                    finally
                    {
                        _suppressLayoutEvents = false;
                    }

                    return;
                }
            }
            finally
            {
                _loadLayoutApplied = true;
            }
        }

        var signature = BuildSignature();
        if (!string.Equals(signature, _appliedSignature, StringComparison.Ordinal))
        {
            // The panel set, their bounds or the axis changed: recompute the distribution, then
            // let this render pass land before binding.
            _appliedSignature = signature;
            RecomputeSizes();
            StateHasChanged();
            return;
        }

        if (_bound && string.Equals(signature, _boundSignature, StringComparison.Ordinal))
        {
            return;
        }

        await BindAsync(signature);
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
                await ShadcnJs.InvokeVoidAsync(_module, "unbindResizableGroup", _element);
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

    private async Task BindAsync(string signature)
    {
        if (_panels.Count == 0)
        {
            return;
        }

        try
        {
            // The shared per-runtime module cache (ShadcnJs): importing per component instance is a
            // separate interop round trip on Blazor Server, exactly like the overlays.
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // bUnit loose mode without a module setup: the markup is still correct.
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            _bound = true;
            _boundSignature = signature;
            await ShadcnJs.InvokeVoidAsync(_module, "bindResizableGroup", _element, _self, new
            {
                groupId = GroupId,
                orientation = Orientation.ToDataValue(),
                panels = _panels
                    .Select(panel => new
                    {
                        id = panel.PanelId,
                        min = panel.MinSize,
                        max = panel.MaxSize,
                        collapsible = panel.Collapsible,
                        collapsedSize = panel.CollapsedSize,
                    })
                    .ToArray(),
                defaultSizes = _sizes,
            });
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    /// <summary>Applies a layout dictionary programmatically (keyed by panel id).</summary>
    /// <param name="layout">The percentages to apply; panels missing from the dictionary divide the remainder.</param>
    public async Task SetLayoutAsync(IReadOnlyDictionary<string, double> layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (TryLayoutValues(layout, out var values))
        {
            await ApplySizesAsync(values);
        }
    }

    private async Task ApplySizesAsync(double[] sizes)
    {
        if (_panels.Count == 0 || sizes.Length != _panels.Count)
        {
            return;
        }

        _sizes = Normalize(sizes);
        await InvokeAsync(StateHasChanged);

        for (var index = 0; index < _panels.Count; index++)
        {
            await _panels[index].NotifySizeAsync(_sizes[index]);
        }

        var layout = new Dictionary<string, double>(_panels.Count, StringComparer.Ordinal);
        for (var index = 0; index < _panels.Count; index++)
        {
            layout[_panels[index].PanelId] = _sizes[index];
        }

        if (_suppressLayoutEvents)
        {
            return;
        }

        await LayoutChanged.InvokeAsync(layout);
        if (SaveLayout is { } save)
        {
            await save(layout);
        }
    }

    private bool TryLayoutValues(IReadOnlyDictionary<string, double> layout, out double[] values)
    {
        var count = _panels.Count;
        values = new double[count];
        if (count == 0)
        {
            return false;
        }

        var specified = 0d;
        var missing = 0;
        var found = false;
        for (var index = 0; index < count; index++)
        {
            if (layout.TryGetValue(_panels[index].PanelId, out var value) && double.IsFinite(value))
            {
                values[index] = Math.Max(0d, value);
                specified += values[index];
                found = true;
            }
            else
            {
                missing++;
            }
        }

        if (!found)
        {
            return false;
        }

        var remainder = missing == 0 ? 0d : Math.Max(0d, 100d - specified) / missing;
        for (var index = 0; index < count; index++)
        {
            if (!layout.ContainsKey(_panels[index].PanelId) || !double.IsFinite(values[index]))
            {
                values[index] = remainder;
            }

            values[index] = ClampToBounds(_panels[index], values[index]);
        }

        if (values.Sum() <= 0d)
        {
            return false;
        }

        values = Normalize(values);
        return true;
    }

    private double[] CurrentSizes()
    {
        if (_sizes.Length != _panels.Count)
        {
            RecomputeSizes();
        }

        return (double[])_sizes.Clone();
    }

    /// <summary>
    /// Distributes 100 % over the panels: explicit sizes win, the remaining share is split equally
    /// by the panels that omitted <see cref="ResizablePanel.DefaultSize"/>, then the result is
    /// clamped to every panel's bounds and scaled back to 100 %.
    /// </summary>
    private void RecomputeSizes()
    {
        var count = _panels.Count;
        if (count == 0)
        {
            _sizes = [];
            return;
        }

        if (Layout is { } controlled && TryLayoutValues(controlled, out var controlledValues))
        {
            _sizes = controlledValues;
            return;
        }

        if (_loadedLayout is { } loadedLayout && TryLayoutValues(loadedLayout, out var loadedValues))
        {
            _sizes = loadedValues;
            return;
        }

        if (!_defaultLayoutApplied && DefaultLayout is { } defaults && TryLayoutValues(defaults, out var defaultValues))
        {
            _defaultLayoutApplied = true;
            _sizes = defaultValues;
            return;
        }

        _defaultLayoutApplied = true;
        var values = new double[count];
        var specified = 0d;
        var missing = 0;
        for (var index = 0; index < count; index++)
        {
            var panel = _panels[index];
            var candidate = panel.Size ?? panel.DefaultSize;
            if (candidate is { } value)
            {
                values[index] = value;
                specified += value;
            }
            else
            {
                missing++;
            }
        }

        var remainder = missing == 0 ? 0d : Math.Max(0d, 100d - specified) / missing;
        for (var index = 0; index < count; index++)
        {
            var panel = _panels[index];
            if (panel.Size is null && panel.DefaultSize is null)
            {
                values[index] = remainder;
            }

            values[index] = ClampToBounds(panel, values[index]);
        }

        _sizes = Normalize(values);
    }

    /// <summary>Clamps a percentage to a panel's own bounds, tolerating an inverted min/max pair.</summary>
    private static double ClampToBounds(ResizablePanel panel, double value)
    {
        var min = Math.Max(0d, panel.MinSize);
        var max = Math.Max(min, panel.MaxSize);
        return Math.Clamp(value, min, max);
    }

    private static double[] Normalize(double[] values)
    {
        var result = new double[values.Length];
        if (result.Length == 0)
        {
            return result;
        }

        var total = 0d;
        for (var index = 0; index < values.Length; index++)
        {
            result[index] = double.IsFinite(values[index]) ? Math.Clamp(values[index], 0d, 100d) : 0d;
            total += result[index];
        }

        if (total <= 0d)
        {
            Array.Fill(result, 100d / result.Length);
            return result;
        }

        if (Math.Abs(total - 100d) > 0.0001d)
        {
            for (var index = 0; index < result.Length; index++)
            {
                result[index] = result[index] * 100d / total;
            }
        }

        return result;
    }

    private static double ClampForResize(ResizablePanel panel, double value, double total)
    {
        var min = Math.Max(0d, panel.MinSize);
        var max = Math.Max(min, Math.Min(total <= 0d ? panel.MaxSize : total, panel.MaxSize));
        if (panel.Collapsible)
        {
            var collapsed = Math.Clamp(panel.CollapsedSize, 0d, min);
            if (value < min && collapsed < min)
            {
                return collapsed;
            }
        }

        return Math.Clamp(value, min, max);
    }

    private static double LowerBound(ResizablePanel panel)
    {
        var min = Math.Max(0d, panel.MinSize);
        return panel.Collapsible ? Math.Min(min, Math.Clamp(panel.CollapsedSize, 0d, min)) : min;
    }

    private string BuildSignature()
    {
        var builder = new StringBuilder(Orientation.ToDataValue());
        foreach (var panel in _panels)
        {
            builder.Append('|').Append(panel.PanelId)
                .Append(':').Append(panel.MinSize.ToString(CultureInfo.InvariantCulture))
                .Append(':').Append(panel.MaxSize.ToString(CultureInfo.InvariantCulture))
                .Append(':').Append(panel.Collapsible ? '1' : '0')
                .Append(':').Append(panel.CollapsedSize.ToString(CultureInfo.InvariantCulture))
                .Append(':').Append(panel.DefaultSize?.ToString(CultureInfo.InvariantCulture) ?? "-");
        }

        return builder.Append("|h").Append(_handles.Count).ToString();
    }


    private string? Classes => MergeClass("cn-resizable-panel-group flex h-full w-full data-[orientation=vertical]:flex-col");

}
