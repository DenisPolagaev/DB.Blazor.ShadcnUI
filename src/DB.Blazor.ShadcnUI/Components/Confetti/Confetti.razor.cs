using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A canvas confetti burst with a declarative trigger (<see cref="Fire"/>/<see cref="Trigger"/>),
/// an imperative <see cref="FireAsync"/> and an <see cref="OnCompleted"/> callback.
/// </summary>
/// <remarks>
/// <para>
/// The engine is <c>dp-confetti.js</c>, a small seeded particle simulation that mirrors the
/// canvas-confetti options Magic UI exposes: particle count, spread (degrees), start velocity,
/// gravity, drift, scalar, origin, colors, shapes (square/circle/star) and duration. The canvas is
/// decorative (<c>aria-hidden</c>) and the burst is skipped when the user prefers reduced motion;
/// the completion callback still fires.
/// </para>
/// <para>
/// The canvas fills the nearest positioned ancestor by default. Override <see cref="ShadcnComponent.Class"/>
/// with <c>fixed inset-0</c> for a page-wide effect, or place it inside a <c>relative</c> card.
/// </para>
/// </remarks>
public partial class Confetti : ShadcnComponent, IAsyncDisposable
{
    /// <summary>Razor-class-library asset path of the particle module; resolved against the host's base href.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-confetti.js";

    private ElementReference _canvas;
    private IJSObjectReference? _module;
    private DotNetObjectReference<Confetti>? _self;
    private bool _initialized;
    private bool _bound;
    private bool _disposed;
    private bool _pendingFire;
    private bool _lastFire;
    private int _lastTrigger;
    private int _completedRuns;

    /// <summary>Injected JS runtime.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>Fires once after the component is bound; upstream auto-starts unless <c>manualstart</c> is set.</summary>
    [Parameter]
    public bool AutoStart { get; set; } = true;

    /// <summary>Set to <see langword="true"/> to fire a burst; a later <see langword="false"/> re-arms it.</summary>
    [Parameter]
    public bool Fire { get; set; }

    /// <summary>Any change of this value fires a burst; the idiomatic <c>@onclick="() => _trigger++"</c> hook.</summary>
    [Parameter]
    public int Trigger { get; set; }

    /// <summary>The number of particles per burst, clamped to 1..1000; 50 by default.</summary>
    [Parameter]
    public int ParticleCount { get; set; } = 50;

    /// <summary>The cone width in degrees; 45 by default, like canvas-confetti.</summary>
    [Parameter]
    public double Spread { get; set; } = 45;

    /// <summary>The initial speed of a particle; 45 by default.</summary>
    [Parameter]
    public double StartVelocity { get; set; } = 45;

    /// <summary>The downward acceleration multiplier; 1 by default.</summary>
    [Parameter]
    public double Gravity { get; set; } = 1;

    /// <summary>Horizontal acceleration; 0 by default.</summary>
    [Parameter]
    public double Drift { get; set; }

    /// <summary>Scales the particle size; 1 by default.</summary>
    [Parameter]
    public double Scalar { get; set; } = 1;

    /// <summary>The burst origin as a canvas fraction; <c>null</c> uses <see cref="OriginX"/>/<see cref="OriginY"/>.</summary>
    [Parameter]
    public ConfettiOrigin? Origin { get; set; }

    /// <summary>Horizontal origin fraction (0..1) when <see cref="Origin"/> is not set.</summary>
    [Parameter]
    public double OriginX { get; set; } = 0.5;

    /// <summary>Vertical origin fraction (0..1) when <see cref="Origin"/> is not set.</summary>
    [Parameter]
    public double OriginY { get; set; } = 0.5;

    /// <summary>The palette; <c>null</c> uses the canvas-confetti five-colour default.</summary>
    [Parameter]
    public IReadOnlyList<string>? Colors { get; set; }

    /// <summary>The shapes to draw; <c>null</c> mixes square, circle and star.</summary>
    [Parameter]
    public IReadOnlyList<ConfettiShape>? Shapes { get; set; }

    /// <summary>Maximum burst lifetime; 3 seconds by default.</summary>
    [Parameter]
    public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>The seed of the particle generator, so the same burst can be reproduced; 1337 by default.</summary>
    [Parameter]
    public int Seed { get; set; } = 1337;

    /// <summary>Raised on the renderer when the burst has finished or was skipped for reduced motion.</summary>
    [Parameter]
    public EventCallback OnCompleted { get; set; }

    /// <summary>Optional content rendered above the canvas (a trigger button, a caption, ...).</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The clamped particle count.</summary>
    public int EffectiveParticleCount => Math.Clamp(ParticleCount, 1, 1000);

    /// <summary>The effective horizontal origin, clamped to 0..1.</summary>
    public double EffectiveOriginX => Clamp(Origin?.X ?? OriginX);

    /// <summary>The effective vertical origin, clamped to 0..1.</summary>
    public double EffectiveOriginY => Clamp(Origin?.Y ?? OriginY);

    /// <summary>The number of completed bursts, exposed for tests and the <c>data-completed-runs</c> hook.</summary>
    public int CompletedRuns => _completedRuns;

    /// <summary>
    /// Fires a burst now. Before the module is bound (for example from a very early lifecycle
    /// callback) the request is queued and executed after the first render.
    /// </summary>
    public async Task FireAsync()
    {
        if (_disposed)
        {
            return;
        }

        if (!_bound || _module is null)
        {
            _pendingFire = true;
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "fireConfetti", _canvas, BuildOptions());
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    /// <summary>Called by <c>dp-confetti.js</c> when a burst ends (or reduced motion skipped it).</summary>
    /// <param name="run">The run id the module completed.</param>
    [JSInvokable]
    public async Task OnConfettiCompleted(int run)
    {
        if (_disposed)
        {
            return;
        }

        _completedRuns++;
        await InvokeAsync(StateHasChanged);
        await OnCompleted.InvokeAsync();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!_initialized)
        {
            _initialized = true;
            _lastTrigger = Trigger;
            _lastFire = Fire;
            _pendingFire = Fire;
            return;
        }

        if (Trigger != _lastTrigger)
        {
            _lastTrigger = Trigger;
            _pendingFire = true;
        }

        if (Fire && !_lastFire)
        {
            _pendingFire = true;
        }

        _lastFire = Fire;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (!_bound && !await BindAsync())
        {
            return;
        }

        if (_pendingFire || (firstRender && AutoStart))
        {
            _pendingFire = false;
            await FireAsync();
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

        if (_module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "disposeConfetti", _canvas);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        _self?.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task<bool> BindAsync()
    {
        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // bUnit loose mode or a hand-written runtime: the canvas still renders.
                return false;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindConfetti", _canvas, _self);
            _bound = true;
            return true;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
            return false;
        }
    }

    private object BuildOptions() => new
    {
        particleCount = EffectiveParticleCount,
        spread = Clamp(Spread, 0, 360),
        startVelocity = double.IsFinite(StartVelocity) ? StartVelocity : 45,
        gravity = double.IsFinite(Gravity) ? Gravity : 1,
        drift = double.IsFinite(Drift) ? Drift : 0,
        scalar = double.IsFinite(Scalar) ? Scalar : 1,
        originX = EffectiveOriginX,
        originY = EffectiveOriginY,
        colors = Colors?.ToArray(),
        shapes = Shapes?.Select(shape => shape.ToDataValue()).ToArray(),
        duration = Math.Clamp(Duration.TotalSeconds, 0.2, 30),
        seed = Seed,
    };

    private static double Clamp(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0.5;

    private static double Clamp(double value, double min, double max) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : min;

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;


    private string AutoStartValue => AutoStart ? "true" : "false";

    private string? Classes => MergeClass("cn-confetti pointer-events-none absolute inset-0 overflow-hidden");

}
