using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Magic UI <c>Dock</c>: a floating bar of icons that grow toward the pointer. The pointer math and
/// the spring run in <c>dp-dock.js</c>, so a pointer move never crosses the .NET boundary; Blazor
/// only renders the items and hands the module one option snapshot.
/// </summary>
/// <remarks>
/// <para>
/// The spring constants are Magic UI's own (<c>mass 0.1</c>, <c>stiffness 150</c>,
/// <c>damping 12</c>) and the default sizes match the registry defaults: a 40 px icon growing to
/// 1.5× within a 140 px radius. <see cref="Magnetic"/> additionally translates the icon toward the
/// pointer; Magic UI itself only scales.
/// </para>
/// <para>
/// Magnification is disabled for coarse pointers and viewports narrower than 640 px, where the row
/// becomes a plain scrollable toolbar. Reduced-motion users also get the flat row.
/// </para>
/// </remarks>
public partial class Dock : ShadcnComponent, IAsyncDisposable
{
    /// <summary>Razor-class-library asset path of the pointer engine.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-dock.js";

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DockContext _context = new(false);
    private string? _boundSignature;
    private bool _disposed;

    /// <summary>Injected JS runtime used only to bind <c>dp-dock.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The data-driven items. When empty, <see cref="ChildContent"/> is rendered instead.</summary>
    [Parameter]
    public IReadOnlyList<DockItem>? Items { get; set; }

    /// <summary>Free-form dock content, typically <see cref="DockIcon"/> children.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The edge the bar is aligned to and the axis the icons magnify along.</summary>
    [Parameter]
    public DockPosition Position { get; set; } = DockPosition.Bottom;

    /// <summary>
    /// The maximum size an icon reaches under the pointer. Values up to <c>4</c> are a scale
    /// (<c>1.5</c> by default, Magic UI's 40 px icon growing to 60 px); larger values are read as
    /// the target pixel size of Magic UI's <c>iconMagnification</c> and divided by
    /// <see cref="IconSize"/>.
    /// </summary>
    [Parameter]
    public double Magnification { get; set; } = 1.5;

    /// <summary>Overrides <see cref="Magnification"/> when set; kept for hosts that name the scale.</summary>
    [Parameter]
    public double? MaxScale { get; set; }

    /// <summary>The pointer radius that magnifies an icon, in CSS pixels; <c>140</c> by default.</summary>
    [Parameter]
    public double Distance { get; set; } = 140;

    /// <summary>
    /// Translates the icon toward the pointer in addition to scaling it. Off by default so the
    /// default behaviour matches Magic UI.
    /// </summary>
    [Parameter]
    public bool Magnetic { get; set; }

    /// <summary>The resting icon box in CSS pixels; <c>40</c> by default.</summary>
    [Parameter]
    public double IconSize { get; set; } = 40;

    /// <summary>Renders a persistent text label next to every icon and suppresses the tooltip.</summary>
    [Parameter]
    public bool ShowLabels { get; set; }

    /// <summary>The accessible name of the dock; localizes to "Application dock" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The dock being rendered, cascaded to <see cref="DockItemView"/>.</summary>
    internal DockContext Context => _context;

    private string PositionName => Position.ToDataValue();

    private string OrientationName => Position.IsVertical() ? "vertical" : "horizontal";

    private string AccessibleLabel =>
        string.IsNullOrWhiteSpace(AriaLabel) ? ShadcnLocalizer.Get("Application dock") : AriaLabel;

    private double EffectiveMaxScale
    {
        get
        {
            var iconSize = EffectiveIconSize;
            var value = MaxScale ?? Magnification;
            if (!double.IsFinite(value))
            {
                return 1.5;
            }

            if (MaxScale is null && value > 4)
            {
                value /= iconSize;
            }

            return Math.Max(1, value);
        }
    }

    private double EffectiveIconSize => double.IsFinite(IconSize) && IconSize > 0 ? IconSize : 40;

    private double EffectiveDistance => double.IsFinite(Distance) && Distance > 0 ? Distance : 140;

    private string? Classes => MergeClass("cn-dock");

    private string? RootStyle => StyleWith(
        $"--cn-dock-size: {EffectiveIconSize.ToString("0.###", CultureInfo.InvariantCulture)}px",
        $"--cn-dock-max-scale: {EffectiveMaxScale.ToString("0.###", CultureInfo.InvariantCulture)}");

    private string Signature =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{PositionName}|{EffectiveIconSize}|{EffectiveMaxScale}|{EffectiveDistance}|{Magnetic}|{Items?.Count ?? -1}");

    /// <inheritdoc />
    protected override void OnParametersSet() => _context = new DockContext(ShowLabels);

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed || Signature == _boundSignature)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // A hand-written JS runtime mock may answer the import with null; the row still renders.
                return;
            }

            await ShadcnJs.InvokeVoidAsync(
                _module,
                "bindDock",
                _root,
                new
                {
                    iconSize = EffectiveIconSize,
                    maxScale = EffectiveMaxScale,
                    distance = EffectiveDistance,
                    magnetic = Magnetic,
                    orientation = OrientationName,
                });

            _boundSignature = Signature;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // Prerender or a disconnected circuit: the flat row remains usable.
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

        if (_module is not null && _boundSignature is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "unbindDock", _root);
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>The stylesheet the dock needs; emitted beside the root element, prefixed <c>cn-dock</c>.</summary>
    private const string DockStyles = """
        .cn-dock{--cn-dock-size:40px;--cn-dock-max-scale:1.5;position:relative;display:inline-flex;max-width:100%;align-items:center;justify-content:center;padding:.5rem;border:1px solid var(--border);border-radius:1rem;background:var(--background);background:color-mix(in oklab,var(--background) 78%,transparent);color:var(--foreground);box-shadow:0 10px 30px -12px rgb(0 0 0/.35);backdrop-filter:blur(12px);font-family:inherit}
        .cn-dock[data-position=bottom]{align-self:flex-end;margin-top:2rem;border-radius:1rem 1rem .75rem .75rem}
        .cn-dock[data-position=top]{align-self:flex-start;margin-bottom:2rem}
        .cn-dock[data-position=left]{align-self:flex-start;margin-right:2rem}
        .cn-dock[data-position=right]{align-self:flex-end;margin-left:2rem}
        .cn-dock-items{display:flex;align-items:flex-end;justify-content:center;gap:.5rem;max-width:100%}
        .cn-dock[data-position=top] .cn-dock-items{align-items:flex-start}
        .cn-dock[data-position=right] .cn-dock-items{align-items:flex-end}
        .cn-dock[data-orientation=vertical] .cn-dock-items{flex-direction:column;align-items:center}
        .cn-dock-item{position:relative;display:flex;flex:none;align-items:center;justify-content:center;width:var(--cn-dock-size);height:var(--cn-dock-size)}
        .cn-dock[data-labels=true] .cn-dock-item{width:auto;height:auto;min-height:var(--cn-dock-size);gap:.5rem;padding-inline:.5rem;border-radius:9999px}
        .cn-dock-trigger{display:flex;align-items:center;justify-content:center;width:100%;height:100%;min-width:var(--cn-dock-size);min-height:var(--cn-dock-size);padding:0;border:0;border-radius:9999px;background:transparent;color:inherit;font:inherit;text-decoration:none;cursor:pointer;transform:translate3d(var(--cn-dock-x,0px),var(--cn-dock-y,0px),0) scale(var(--cn-dock-scale,1));transform-origin:bottom center;transition:background-color .15s ease,color .15s ease;will-change:transform}
        .cn-dock[data-position=top] .cn-dock-trigger{transform-origin:top center}
        .cn-dock[data-orientation=vertical] .cn-dock-trigger{transform-origin:center left}
        .cn-dock[data-position=right] .cn-dock-trigger{transform-origin:center right}
        .cn-dock-trigger:hover{background:var(--muted)}
        .cn-dock-trigger:focus-visible{outline:2px solid var(--ring);outline-offset:2px}
        .cn-dock-item[data-active=true] .cn-dock-trigger{background:var(--accent);color:var(--accent-foreground)}
        .cn-dock-trigger svg{width:calc(var(--cn-dock-size) * .5);height:calc(var(--cn-dock-size) * .5);pointer-events:none}
        .cn-dock-glyph{font-size:calc(var(--cn-dock-size) * .45);line-height:1}
        .cn-dock-label{font-size:.75rem;line-height:1;white-space:nowrap}
        .cn-dock-badge{position:absolute;top:-2px;right:-2px;display:inline-flex;align-items:center;justify-content:center;min-width:1rem;height:1rem;padding-inline:.25rem;border-radius:9999px;background:var(--primary);color:var(--primary-foreground);font-size:.625rem;font-weight:600;line-height:1}
        .cn-dock-active{position:absolute;bottom:-1px;left:50%;width:4px;height:4px;border-radius:9999px;background:currentColor;transform:translateX(-50%)}
        .cn-dock[data-orientation=vertical] .cn-dock-active{top:50%;left:-1px;bottom:auto;transform:translateY(-50%)}
        .cn-dock[data-position=right] .cn-dock-active{right:-1px;left:auto}
        .cn-dock-tooltip{position:absolute;left:50%;bottom:calc(100% + 10px);z-index:40;padding:.25rem .5rem;border:1px solid var(--border);border-radius:.375rem;background:var(--popover);color:var(--popover-foreground);font-size:.75rem;line-height:1.25;white-space:nowrap;opacity:0;visibility:hidden;pointer-events:none;transform:translate(-50%,4px);transition:opacity .15s ease,transform .15s ease,visibility .15s}
        .cn-dock-item:hover .cn-dock-tooltip,.cn-dock-item:focus-within .cn-dock-tooltip{opacity:1;visibility:visible;transform:translate(-50%,0)}
        .cn-dock[data-position=top] .cn-dock-tooltip{top:calc(100% + 10px);bottom:auto;transform:translate(-50%,-4px)}
        .cn-dock[data-position=top] .cn-dock-item:hover .cn-dock-tooltip,.cn-dock[data-position=top] .cn-dock-item:focus-within .cn-dock-tooltip{transform:translate(-50%,0)}
        .cn-dock[data-position=left] .cn-dock-tooltip{top:50%;left:calc(100% + 10px);bottom:auto;transform:translate(-4px,-50%)}
        .cn-dock[data-position=left] .cn-dock-item:hover .cn-dock-tooltip,.cn-dock[data-position=left] .cn-dock-item:focus-within .cn-dock-tooltip{transform:translate(0,-50%)}
        .cn-dock[data-position=right] .cn-dock-tooltip{top:50%;right:calc(100% + 10px);left:auto;bottom:auto;transform:translate(4px,-50%)}
        .cn-dock[data-position=right] .cn-dock-item:hover .cn-dock-tooltip,.cn-dock[data-position=right] .cn-dock-item:focus-within .cn-dock-tooltip{transform:translate(0,-50%)}
        @media (max-width:640px),(pointer:coarse){.cn-dock-items{justify-content:flex-start;overflow-x:auto;overflow-y:visible;scrollbar-width:none}.cn-dock[data-orientation=vertical] .cn-dock-items{overflow-x:visible;overflow-y:auto}.cn-dock-trigger{transform:none!important}.cn-dock-tooltip{display:none}}
        @media (prefers-reduced-motion:reduce){.cn-dock-trigger{transition:none}.cn-dock-tooltip{transition:none}}
        """;
}

/// <summary>The dock options cascaded to <see cref="DockItemView"/> (shared labels toggle).</summary>
/// <param name="ShowLabels">Whether the persistent labels replace the tooltips.</param>
internal sealed record DockContext(bool ShowLabels);
