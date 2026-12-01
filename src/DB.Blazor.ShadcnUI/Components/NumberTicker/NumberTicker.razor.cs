using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Magic UI <c>NumberTicker</c>: a number that counts from a start value to its target the first
/// time it scrolls into view, with fixed fraction digits and culture-aware grouping.
/// </summary>
/// <remarks>
/// <para>
/// Upstream animates a Motion spring (damping 60, stiffness 100). Without a physics runtime the
/// port exposes the observable contract instead: <see cref="Duration"/>, <see cref="Delay"/> and
/// <see cref="Easing"/> control a requestAnimationFrame interpolation, and
/// <see cref="AnimateOnView"/> keeps the "animate once, when visible" behaviour. The default
/// duration (1.6 s) approximates the spring's settle time.
/// </para>
/// <para>
/// The animated digits are <c>aria-hidden</c>; the root carries an <c>aria-label</c> with the final
/// formatted value (prefix and suffix included), so a screen reader announces the result rather
/// than every intermediate frame. With <c>prefers-reduced-motion: reduce</c> the browser module
/// writes the final value immediately.
/// </para>
/// </remarks>
public partial class NumberTicker : ShadcnComponent, IAsyncDisposable
{
    /// <summary>Razor-class-library asset path of the ticker module; resolved against the host's base href.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-number-ticker.js";

    private ElementReference _root;
    private IJSObjectReference? _module;
    private bool _bound;
    private bool _disposed;
    private bool _hasRendered;
    private string? _boundSignature;
    private string _displayText = "0";
    private double _lastTarget;

    /// <summary>Injected JS runtime.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The target value (the upstream <c>value</c> prop).</summary>
    [Parameter]
    public double Value { get; set; }

    /// <summary>The value the animation starts from; <c>0</c> by default.</summary>
    [Parameter]
    public double StartValue { get; set; }

    /// <summary><c>Up</c> counts from <see cref="StartValue"/> to <see cref="Value"/>; <c>Down</c> reverses them.</summary>
    [Parameter]
    public NumberTickerDirection Direction { get; set; } = NumberTickerDirection.Up;

    /// <summary>How long the count takes; <c>1.6</c> seconds by default.</summary>
    [Parameter]
    public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(1.6);

    /// <summary>Delay before the animation starts, after the ticker becomes visible.</summary>
    [Parameter]
    public TimeSpan Delay { get; set; } = TimeSpan.Zero;

    /// <summary>Fixed fraction digits; clamped to 0..15. Upstream calls this <c>decimalPlaces</c>.</summary>
    [Parameter]
    public int DecimalPlaces { get; set; }

    /// <summary>An alias of <see cref="DecimalPlaces"/>; when set it wins, so either spelling works.</summary>
    [Parameter]
    public int? Places { get; set; }

    /// <summary>Rendered before the number (for example a currency symbol).</summary>
    [Parameter]
    public string? Prefix { get; set; }

    /// <summary>Rendered after the number (for example a percent sign).</summary>
    [Parameter]
    public string? Suffix { get; set; }

    /// <summary>The culture of the grouping and decimal separators; the localizer culture by default.</summary>
    [Parameter]
    public CultureInfo? Culture { get; set; }

    /// <summary>The interpolation curve; <c>EaseOut</c> by default (a close match for the spring).</summary>
    [Parameter]
    public NumberTickerEasing Easing { get; set; } = NumberTickerEasing.EaseOut;

    /// <summary>Animates the value; <see langword="false"/> renders the final value immediately.</summary>
    [Parameter]
    public bool Animate { get; set; } = true;

    /// <summary>Starts the animation when the ticker enters the viewport, once (upstream <c>useInView</c>).</summary>
    [Parameter]
    public bool AnimateOnView { get; set; } = true;

    /// <summary>Overrides the accessible name; the final formatted value is used by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The effective culture: the parameter or the library localizer culture.</summary>
    public CultureInfo EffectiveCulture => Culture ?? ShadcnLocalizer.CurrentCulture;

    /// <summary>The effective fraction digits, clamped to the <c>Intl.NumberFormat</c> and <see cref="Math.Round(double, int)"/> range.</summary>
    public int EffectiveDecimalPlaces => Math.Clamp(Places ?? DecimalPlaces, 0, 15);

    /// <summary>The value the animation ends on; non-finite values fall back to zero.</summary>
    public double EffectiveTarget => Finite(
        Direction == NumberTickerDirection.Down ? StartValue : Value);

    /// <summary>The value the animation starts from; non-finite values fall back to zero.</summary>
    public double EffectiveStart => Finite(
        Direction == NumberTickerDirection.Down ? Value : StartValue);

    /// <summary><c>idle</c> before the browser module starts, then <c>animating</c>/<c>done</c> on the element.</summary>
    public string State => Animate ? "idle" : "done";

    /// <summary>The final value as an invariant string, used by tests and CSS hooks.</summary>
    public string ValueData => EffectiveTarget.ToString("0.###############", CultureInfo.InvariantCulture);

    /// <summary>The suffix-prefixed final value announced by assistive technology.</summary>
    public string AccessibleLabel =>
        AriaLabel ?? $"{Prefix}{Format(EffectiveTarget)}{Suffix}";

    private string? Classes => MergeClass("cn-number-ticker inline-block tracking-wider text-foreground tabular-nums");

    /// <summary>Formats a value with the effective culture and fraction digits, like the browser module.</summary>
    /// <param name="value">The value to format.</param>
    public string Format(double value)
    {
        var digits = EffectiveDecimalPlaces;
        var rounded = Math.Round(value, digits, MidpointRounding.AwayFromZero);
        if (Math.Abs(rounded) < 0.5 / Math.Pow(10, digits))
        {
            rounded = 0;
        }

        return rounded.ToString($"N{digits}", EffectiveCulture);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var target = EffectiveTarget;
        var current = _hasRendered && double.IsFinite(_lastTarget) ? _lastTarget : EffectiveStart;
        _displayText = Animate ? Format(current) : Format(target);
        _lastTarget = target;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        _hasRendered = true;

        if (_disposed || !Animate)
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
            // The module is cached per IJSRuntime (ShadcnJs), so a page with many tickers imports once.
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // bUnit loose mode or a hand-written runtime: the server-rendered value still stands.
                return;
            }

            await ShadcnJs.InvokeVoidAsync(_module, "bindNumberTicker", _root, new
            {
                target = EffectiveTarget,
                start = EffectiveStart,
                decimals = EffectiveDecimalPlaces,
                locale = EffectiveCulture.Name,
                duration = (int)Math.Clamp(Duration.TotalMilliseconds, 0, 600_000),
                delay = (int)Math.Clamp(Delay.TotalMilliseconds, 0, 600_000),
                easing = Easing.ToDataValue(),
                animate = Animate,
                animateOnView = AnimateOnView,
            });

            _bound = true;
            _boundSignature = signature;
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
                await ShadcnJs.InvokeVoidAsync(_module, "unbindNumberTicker", _root);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        GC.SuppressFinalize(this);
    }

    private string BuildSignature()
    {
        var culture = EffectiveCulture.Name;
        var duration = Math.Clamp(Duration.TotalMilliseconds, 0, 600_000);
        var delay = Math.Clamp(Delay.TotalMilliseconds, 0, 600_000);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{EffectiveTarget}|{EffectiveStart}|{EffectiveDecimalPlaces}|{culture}|{duration}|{delay}|{Easing}|{AnimateOnView}");
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;

    private static double Finite(double value) => double.IsFinite(value) ? value : 0;
}
