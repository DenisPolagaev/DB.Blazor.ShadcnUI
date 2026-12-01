using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The decorative backgrounds of Magic UI in one component: grid, dots, interactive grid, retro grid,
/// meteors and a linear gradient.
/// </summary>
/// <remarks>
/// <para>
/// The pattern layer is absolutely positioned and <c>aria-hidden</c>; <see cref="Children"/> render
/// above it. Grid, dots, retro grid and meteors animate with CSS only; the interactive grid binds
/// <c>dp-background-pattern.js</c>, which hit-tests the pointer against the SVG and toggles a
/// <c>data-active</c> square, so 576 rectangles need no per-element handlers.
/// </para>
/// <para>
/// Unlike the current Magic UI <c>RetroGrid</c>, no WebGL shader is used: the port keeps the CSS
/// fallback that upstream renders when WebGL is unavailable (perspective, a rotated scrolling grid
/// and a bottom-up background fade). The meteor positions, delays and durations are derived from
/// the index instead of <c>Math.random</c>, so server prerendering and WebAssembly hydration agree.
/// </para>
/// </remarks>
public partial class BackgroundPattern : ShadcnComponent, IAsyncDisposable
{
    /// <summary>Razor-class-library asset path of the pointer module; resolved against the host's base href.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-background-pattern.js";

    private ElementReference _root;
    private ElementReference _interactive;
    private IJSObjectReference? _module;
    private bool _bound;
    private bool _disposed;

    /// <summary>Injected JS runtime, used only by the interactive grid.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The pattern to draw; <c>Grid</c> by default.</summary>
    [Parameter]
    public BackgroundPatternKind PatternKind { get; set; } = BackgroundPatternKind.Grid;

    /// <summary>The cell size in CSS pixels; <c>null</c> uses the kind's upstream default (40/16/60).</summary>
    [Parameter]
    public double? Size { get; set; }

    /// <summary>The line/dot/star colour; <c>null</c> uses the upstream gray/neutral tone.</summary>
    [Parameter]
    public string? Color { get; set; }

    /// <summary>A raw CSS mask-image value (for example a radial or linear gradient) applied to the pattern layer.</summary>
    [Parameter]
    public string? Mask { get; set; }

    /// <summary>Animates the pattern; <see langword="false"/> renders a static background.</summary>
    [Parameter]
    public bool Animate { get; set; } = true;

    /// <summary>One animation cycle in seconds; 15 by default, matching the retro grid.</summary>
    [Parameter]
    public double Speed { get; set; } = 15;

    /// <summary>Content rendered above the pattern.</summary>
    [Parameter]
    public RenderFragment? Children { get; set; }

    /// <summary>The implicit child content (Razor binds nested markup here); <see cref="Children"/> wins when set.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The number of meteor streaks; 20 by default (Magic UI <c>Meteors.number</c>).</summary>
    [Parameter]
    public int MeteorCount { get; set; } = 20;

    /// <summary>The meteor rotation in degrees; 215 by default.</summary>
    [Parameter]
    public double MeteorAngle { get; set; } = 215;

    /// <summary>The shortest meteor delay in seconds; 0.2 by default.</summary>
    [Parameter]
    public double MeteorMinDelay { get; set; } = 0.2;

    /// <summary>The longest meteor delay in seconds; 1.2 by default.</summary>
    [Parameter]
    public double MeteorMaxDelay { get; set; } = 1.2;

    /// <summary>The shortest meteor duration in seconds; 2 by default.</summary>
    [Parameter]
    public double MeteorMinDuration { get; set; } = 2;

    /// <summary>The longest meteor duration in seconds; 10 by default.</summary>
    [Parameter]
    public double MeteorMaxDuration { get; set; } = 10;

    /// <summary>The retro grid rotation in degrees, clamped to 1..89; 65 by default.</summary>
    [Parameter]
    public double Angle { get; set; } = 65;

    /// <summary>The horizontal square count of the interactive grid; 24 by default.</summary>
    [Parameter]
    public int Columns { get; set; } = 24;

    /// <summary>The vertical square count of the interactive grid; 24 by default.</summary>
    [Parameter]
    public int Rows { get; set; } = 24;

    /// <summary>The fill of a hovered interactive square; a translucent gray by default.</summary>
    [Parameter]
    public string? HoverColor { get; set; }

    /// <summary>The end colour of the linear gradient; transparent by default.</summary>
    [Parameter]
    public string? GradientTo { get; set; }

    /// <summary>The angle of the linear gradient in degrees; 135 by default.</summary>
    [Parameter]
    public double GradientAngle { get; set; } = 135;

    private string AnimateValue => Animate ? "true" : "false";

    /// <summary>The content rendered above the pattern: <see cref="Children"/> or the implicit child content.</summary>
    public RenderFragment? Content => Children ?? ChildContent;

    /// <summary>The resolved cell size for the current kind.</summary>
    public double EffectiveSize => Size is > 0 ? Size.Value : PatternKind switch
        {
            BackgroundPatternKind.Dots => 16,
            BackgroundPatternKind.RetroGrid => 60,
            _ => 40,
        };

    /// <summary>The resolved pattern colour for the current kind.</summary>
    public string EffectiveColor => Color ?? PatternKind switch
    {
        BackgroundPatternKind.Dots => "rgb(163 163 163 / 0.8)",
        BackgroundPatternKind.Meteors => "rgb(113 113 122)",
        BackgroundPatternKind.RetroGrid => "rgb(156 163 175 / 0.5)",
        _ => "rgb(156 163 175 / 0.3)",
    };

    /// <summary>The interactive square hover fill.</summary>
    public string EffectiveHoverColor => HoverColor ?? "rgb(212 212 212 / 0.3)";

    /// <summary>The clamped horizontal square count.</summary>
    public int EffectiveColumns => Math.Clamp(Columns, 1, 64);

    /// <summary>The clamped vertical square count.</summary>
    public int EffectiveRows => Math.Clamp(Rows, 1, 64);

    /// <summary>The clamped meteor count.</summary>
    public int EffectiveMeteorCount => Math.Clamp(MeteorCount, 0, 200);

    /// <summary>The retro grid tilt, clamped to the shader's 1..89 degree range.</summary>
    public double EffectiveAngle => double.IsFinite(Angle) ? Math.Clamp(Angle, 1, 89) : 65;

    /// <summary>The SVG user-space box of the interactive grid.</summary>
    public string InteractiveViewBox => string.Create(
        CultureInfo.InvariantCulture,
        $"0 0 {EffectiveColumns * EffectiveSize:0.###} {EffectiveRows * EffectiveSize:0.###}");

    private string? Classes => MergeClass("cn-background-pattern h-full w-full");

    private string RootStyle => StyleWith(
        $"--dp-bg-color: {EffectiveColor}",
        $"--dp-bg-size: {EffectiveSize.ToString("0.###", CultureInfo.InvariantCulture)}px",
        $"--dp-bg-speed: {EffectiveSpeed.ToString("0.###", CultureInfo.InvariantCulture)}s",
        $"--dp-bg-hover: {EffectiveHoverColor}",
        $"--dp-bg-tilt: {EffectiveAngle.ToString("0.###", CultureInfo.InvariantCulture)}deg",
        $"--dp-bg-from: {EffectiveColor}",
        $"--dp-bg-gradient-angle: {(double.IsFinite(GradientAngle) ? GradientAngle : 135).ToString("0.###", CultureInfo.InvariantCulture)}deg",
        string.IsNullOrWhiteSpace(GradientTo) ? null : $"--dp-bg-to: {GradientTo}") ?? string.Empty;

    private double EffectiveSpeed => double.IsFinite(Speed) && Speed > 0 ? Speed : 15;

    private string? MaskStyle => string.IsNullOrWhiteSpace(Mask)
        ? null
        : $"-webkit-mask-image: {Mask}; mask-image: {Mask}";

    private string RetroTiltStyle => string.Create(
        CultureInfo.InvariantCulture,
        $"--dp-bg-tilt: {EffectiveAngle:0.###}deg");

    /// <summary>A deterministic 0..1 value for the meteor at <paramref name="index"/>.</summary>
    /// <param name="index">The meteor index.</param>
    /// <param name="salt">A channel discriminator so left/delay/duration differ.</param>
    public static double Fraction(int index, int salt)
    {
        unchecked
        {
            var hash = (uint)(((index + 1) * 374761393) + (salt * 668265263));
            hash = (hash ^ (hash >> 13)) * 1274126177u;
            hash ^= hash >> 16;
            return (hash & 0xFFFFFF) / (double)0xFFFFFF;
        }
    }

    /// <summary>The inline style of the meteor at <paramref name="index"/>, including its seeded timings.</summary>
    /// <param name="index">The meteor index.</param>
    public string MeteorStyle(int index)
    {
        var left = Math.Round(Fraction(index, 1) * 100, 2);
        var minDelay = double.IsFinite(MeteorMinDelay) ? Math.Max(0, MeteorMinDelay) : 0.2;
        var maxDelay = double.IsFinite(MeteorMaxDelay) ? Math.Max(minDelay, MeteorMaxDelay) : 1.2;
        var minDuration = double.IsFinite(MeteorMinDuration) ? Math.Max(1, MeteorMinDuration) : 2;
        var maxDuration = double.IsFinite(MeteorMaxDuration) ? Math.Max(minDuration, MeteorMaxDuration) : 10;
        var delay = minDelay + (Fraction(index, 2) * (maxDelay - minDelay));
        var duration = Math.Max(1, Math.Floor(minDuration + (Fraction(index, 3) * (maxDuration - minDuration))));
        var angle = double.IsFinite(MeteorAngle) ? MeteorAngle : 215;

        return string.Create(
            CultureInfo.InvariantCulture,
            $"left: {left:0.##}%; top: -5%; --angle: -{angle:0.###}deg; animation-delay: {delay:0.###}s; animation-duration: {duration:0.###}s;");
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (PatternKind != BackgroundPatternKind.InteractiveGrid)
        {
            await UnbindAsync();
            return;
        }

        if (_bound)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // bUnit loose mode: the grid still renders, only the pointer highlight is missing.
                return;
            }

            await ShadcnJs.InvokeVoidAsync(_module, "bindInteractiveGrid", _interactive);
            _bound = true;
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
        await UnbindAsync();
        GC.SuppressFinalize(this);
    }

    private async Task UnbindAsync()
    {
        if (!_bound || _module is null)
        {
            _bound = false;
            return;
        }

        _bound = false;

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "unbindInteractiveGrid", _interactive);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;
}
