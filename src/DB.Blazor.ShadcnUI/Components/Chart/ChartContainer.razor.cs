using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ChartContainer : ShadcnComponent
{
    /// <summary>
    /// The full class list of <c>ChartContainer</c> from the shadcn/ui <c>chart.tsx</c>, verbatim.
    /// </summary>
    /// <remarks>
    /// The <c>.recharts-*</c> selector utilities only match Recharts' own DOM; the port draws its
    /// charts with plain SVG, so those selectors never apply here. They stay in the list anyway:
    /// the class attribute is part of the preset contract, and a consumer may nest real Recharts
    /// markup or style against the same selector.
    /// </remarks>
    private const string ContainerClasses =
        "cn-chart flex aspect-video justify-center text-xs " +
        "[&_.recharts-cartesian-axis-tick_text]:fill-muted-foreground " +
        "[&_.recharts-cartesian-grid_line[stroke='#ccc']]:stroke-border/50 " +
        "[&_.recharts-curve.recharts-tooltip-cursor]:stroke-border " +
        "[&_.recharts-dot[stroke='#fff']]:stroke-transparent " +
        "[&_.recharts-layer]:outline-hidden " +
        "[&_.recharts-polar-grid_[stroke='#ccc']]:stroke-border " +
        "[&_.recharts-radial-bar-background-sector]:fill-muted " +
        "[&_.recharts-rectangle.recharts-tooltip-cursor]:fill-muted " +
        "[&_.recharts-reference-line_[stroke='#ccc']]:stroke-border " +
        "[&_.recharts-sector]:outline-hidden " +
        "[&_.recharts-sector[stroke='#fff']]:stroke-transparent " +
        "[&_.recharts-surface]:outline-hidden";

    /// <summary>Razor-class-library asset path of the resize reporter; resolved against the host's base href.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-chart.js";

    private string? _chartId;
    private ChartContext _context = new(new ChartConfig(), "chart");
    private string _styleSheet = string.Empty;
    private ElementReference _root;
    private ChartSize? _measured;
    private IJSObjectReference? _module;
    private DotNetObjectReference<ChartContainer>? _self;
    private bool _observing;
    private bool _disposed;

    /// <inheritdoc />
    protected override string SlotName => "chart";

    /// <summary>Injected JS runtime, used only for the resize observer.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>
    /// The config of every series and slice in this chart: labels, colors (or a light/dark
    /// <see cref="ChartTheme"/>) and optional icons. Required.
    /// </summary>
    [Parameter, EditorRequired]
    public ChartConfig Config { get; set; } = new();

    /// <summary>
    /// The optional <c>id</c> prop of the TypeScript component. It becomes
    /// <c>data-chart="chart-&lt;id&gt;"</c> and is also rendered as the plain HTML <c>id</c>, so
    /// several containers on one page can keep stable, CSS-selectable chart ids.
    /// </summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>The chart or pie rendered inside the container.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Recharts' <c>ResponsiveContainer</c>: when <see langword="true"/> (the default) the
    /// container measures itself with a <c>ResizeObserver</c> and the chart redraws in the measured
    /// box. <see langword="false"/> keeps the chart's own <see cref="Chart.Width"/> /
    /// <see cref="Chart.Height"/> coordinate system.
    /// </summary>
    [Parameter]
    public bool Responsive { get; set; } = true;

    /// <summary>
    /// The drawing width before the browser reports the first measurement (Recharts'
    /// <c>initialDimension.width</c>, <c>320</c> by default).
    /// </summary>
    [Parameter]
    public double InitialWidth { get; set; } = 320;

    /// <summary>
    /// The drawing height before the browser reports the first measurement (Recharts'
    /// <c>initialDimension.height</c>, <c>200</c> by default).
    /// </summary>
    [Parameter]
    public double InitialHeight { get; set; } = 200;

    /// <summary>
    /// Recharts' <c>ResponsiveContainer.aspect</c>: when set, the drawing height is
    /// <c>measured width / aspect</c> and the measured height is ignored.
    /// </summary>
    [Parameter]
    public double? AspectRatio { get; set; }

    /// <summary>The value of <c>data-chart</c>: <c>chart-&lt;Id&gt;</c> or a generated suffix.</summary>
    public string ChartId => _chartId ??= BuildChartId();

    /// <summary>The config-plus-id context cascaded to the chart primitives.</summary>
    public ChartContext Context => _context;

    private string? Classes => MergeClass(ContainerClasses);

    private string StyleSheet => _styleSheet;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var config = Config ?? new ChartConfig();
        _chartId = BuildChartId();
        _context = new ChartContext(config, ChartId)
        {
            Size = EffectiveSize,
        };
        _styleSheet = BuildStyleSheet(config);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || !Responsive || _disposed)
        {
            return;
        }

        await ObserveAsync();
    }

    /// <summary>
    /// Called by <c>dp-chart.js</c> whenever the container's content box changes. A
    /// <see cref="AspectRatio"/> overrides the reported height, exactly like Recharts'
    /// <c>ResponsiveContainer</c>.
    /// </summary>
    /// <param name="width">The measured width in CSS pixels.</param>
    /// <param name="height">The measured height in CSS pixels.</param>
    [JSInvokable]
    public Task OnChartResize(double width, double height)
    {
        if (_disposed
            || !Responsive
            || !double.IsFinite(width)
            || !double.IsFinite(height)
            || width <= 0
            || height <= 0)
        {
            return Task.CompletedTask;
        }

        var measured = new ChartSize(width, height);
        if (_measured == measured)
        {
            return Task.CompletedTask;
        }

        _measured = measured;
        _context.Size = EffectiveSize;
        return InvokeAsync(StateHasChanged);
    }

    /// <summary>The size handed to the chart: measured, initial, or aspect-derived.</summary>
    private ChartSize? EffectiveSize
    {
        get
        {
            if (!Responsive)
            {
                return null;
            }

            var width = _measured is { Width: > 0 } measured ? measured.Width : InitialWidth;
            var height = _measured is { Height: > 0 } measuredHeight ? measuredHeight.Height : InitialHeight;
            if (!double.IsFinite(width) || width <= 0)
            {
                width = 320;
            }

            if (AspectRatio is { } aspect && double.IsFinite(aspect) && aspect > 0)
            {
                height = width / aspect;
            }
            else if (!double.IsFinite(height) || height <= 0)
            {
                height = 200;
            }

            return new ChartSize(width, height);
        }
    }

    private async Task ObserveAsync()
    {
        if (_observing)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // A hand-written JS runtime mock can answer the import with null: the initial
                // dimension still renders, only the resize reporting is missing.
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "observeChartResize", _root, _self);
            _observing = true;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // Prerender or a disconnected circuit: the initial dimension remains in effect.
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
        if (_observing && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "unobserveChartResize", _root);
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        _self?.Dispose();

        GC.SuppressFinalize(this);
    }

    private string BuildChartId()
    {
        if (!string.IsNullOrWhiteSpace(Id))
        {
            return $"chart-{Id}";
        }

        // The generated element id is `dp-chart-1a`; only the counter is kept so data-chart stays
        // readable (`chart-1a`) and cannot collide with the ids of other component families.
        var elementId = ElementId;
        var separator = elementId.LastIndexOf('-');
        var suffix = separator >= 0 ? elementId[(separator + 1)..] : elementId;
        return $"chart-{suffix}";
    }

    /// <summary>
    /// The port of <c>ChartStyle</c>: one <c>--color-&lt;key&gt;</c> declaration per config item
    /// for the light theme and again under <c>.dark</c>, scoped to this container's
    /// <c>[data-chart]</c>.
    /// </summary>
    private string BuildStyleSheet(ChartConfig config)
    {
        var items = config
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Value.Color) || pair.Value.Theme is not null)
            .ToArray();

        if (items.Length == 0)
        {
            return string.Empty;
        }

        var light = new StringBuilder();
        var dark = new StringBuilder();
        foreach (var (key, item) in items)
        {
            AppendColor(light, key, item.Theme?.Light ?? item.Color);
            AppendColor(dark, key, item.Theme?.Dark ?? item.Color);
        }

        if (light.Length == 0 && dark.Length == 0)
        {
            return string.Empty;
        }

        return $"[data-chart={ChartId}] {{\n{light}}}\n.dark [data-chart={ChartId}] {{\n{dark}}}";
    }

    private static void AppendColor(StringBuilder builder, string key, string? color)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            return;
        }

        builder.Append("  --color-").Append(key).Append(": ").Append(color).Append(";\n");
    }
}
