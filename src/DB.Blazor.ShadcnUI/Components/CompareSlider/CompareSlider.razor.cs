using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CompareSlider : ShadcnComponent
{
    private const string Easing = "cubic-bezier(0.4, 0, 0.2, 1)";

    private double _value = 50d;
    private double? _lastValueParameter;
    private bool _dragging;

    /// <summary>The comparison position in the range 0–100.</summary>
    [Parameter]
    public double Value { get; set; } = 50d;

    /// <summary>Raised while the value changes through a drag or a key press.</summary>
    [Parameter]
    public EventCallback<double> ValueChanged { get; set; }

    /// <summary>The content shown on the before side; ignored when <see cref="SrcBefore"/> is set.</summary>
    [Parameter]
    public RenderFragment? Before { get; set; }

    /// <summary>The content shown on the after side; ignored when <see cref="SrcAfter"/> is set.</summary>
    [Parameter]
    public RenderFragment? After { get; set; }

    /// <summary>An image URL for the before side, used when <see cref="Before"/> is not set.</summary>
    [Parameter]
    public string? SrcBefore { get; set; }

    /// <summary>An image URL for the after side, used when <see cref="After"/> is not set.</summary>
    [Parameter]
    public string? SrcAfter { get; set; }

    /// <summary>The alternate text of <see cref="SrcBefore"/>; <c>Before</c> by default.</summary>
    [Parameter]
    public string? BeforeAlt { get; set; }

    /// <summary>The alternate text of <see cref="SrcAfter"/>; <c>After</c> by default.</summary>
    [Parameter]
    public string? AfterAlt { get; set; }

    /// <summary>An optional badge pinned to the before side.</summary>
    [Parameter]
    public string? BeforeLabel { get; set; }

    /// <summary>An optional badge pinned to the after side.</summary>
    [Parameter]
    public string? AfterLabel { get; set; }

    /// <summary>Horizontal or vertical split; horizontal by default.</summary>
    [Parameter]
    public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    /// <summary>Keyboard increment in percentage points; 1 by default.</summary>
    [Parameter]
    public double Step { get; set; } = 1d;

    /// <summary>Makes the root focusable and handles the arrow/Page/Home/End keys; <c>true</c> by default.</summary>
    [Parameter]
    public bool Keyboard { get; set; } = true;

    /// <summary>Renders the split handle; <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowHandle { get; set; } = true;

    /// <summary>Animates the clip position and the handle when they are not being dragged; <c>true</c> by default.</summary>
    [Parameter]
    public bool Animated { get; set; } = true;

    /// <summary>Accessible name of the comparison; <c>Image comparison</c> by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    private string EffectiveAriaLabel => AriaLabel ?? "Image comparison";

    private string ValueText => _value.ToString("0.##", CultureInfo.InvariantCulture);

    private string StepText => Math.Max(0.01d, Step).ToString("0.###", CultureInfo.InvariantCulture);

    private string InputValueText => (Orientation == ShadcnOrientation.Vertical ? 100d - _value : _value)
        .ToString("0.##", CultureInfo.InvariantCulture);

    private string? Classes => MergeClass("cn-compare-slider relative block w-full overflow-hidden rounded-md border border-border bg-muted select-none");

    private string? RootStyle => StyleWith(
        "position: relative",
        "min-height: 12rem",
        "touch-action: none",
        Orientation == ShadcnOrientation.Vertical ? "cursor: ns-resize" : "cursor: ew-resize");

    private string Transition => Animated && !_dragging
        ? $"clip-path 240ms {Easing}, left 240ms {Easing}, top 240ms {Easing}"
        : "none";

    // The before layer is the part on the side of its label (left/top), the after layer the rest:
    // dragging the handle to the right reveals more of the after image.
    private string BeforeClip => Orientation == ShadcnOrientation.Vertical
        ? $"inset(0 0 {(100d - _value).ToString("0.##", CultureInfo.InvariantCulture)}% 0)"
        : $"inset(0 {(100d - _value).ToString("0.##", CultureInfo.InvariantCulture)}% 0 0)";

    private string AfterClip => Orientation == ShadcnOrientation.Vertical
        ? $"inset({ValueText}% 0 0 0)"
        : $"inset(0 0 0 {ValueText}%)";

    private string BeforeStyle =>
        $"position: absolute; inset: 0; z-index: 1; clip-path: {BeforeClip}; transition: {Transition}; will-change: clip-path";

    private string AfterStyle =>
        $"position: absolute; inset: 0; z-index: 0; clip-path: {AfterClip}; transition: {Transition}; will-change: clip-path";

    private string HandleStyle => Orientation == ShadcnOrientation.Vertical
        ? $"position: absolute; z-index: 10; left: 0; right: 0; top: {ValueText}%; height: 2.5rem; transform: translateY(-50%); display: flex; align-items: center; justify-content: center; pointer-events: none; transition: top 240ms {Easing}"
        : $"position: absolute; z-index: 10; top: 0; bottom: 0; left: {ValueText}%; width: 2.5rem; transform: translateX(-50%); display: flex; align-items: center; justify-content: center; pointer-events: none; transition: left 240ms {Easing}";

    private string HandleLineStyle => Orientation == ShadcnOrientation.Vertical
        ? "position: absolute; left: 0; right: 0; top: 50%; height: 2px; transform: translateY(-50%); background-color: var(--background); box-shadow: 0 0 0 1px var(--border)"
        : "position: absolute; top: 0; bottom: 0; left: 50%; width: 2px; transform: translateX(-50%); background-color: var(--background); box-shadow: 0 0 0 1px var(--border)";

    private string InputStyle
    {
        get
        {
            var orientation = Orientation == ShadcnOrientation.Vertical
                ? "writing-mode: vertical-lr; direction: rtl; cursor: ns-resize"
                : "cursor: ew-resize";
            return $"position: absolute; inset: 0; z-index: 20; width: 100%; height: 100%; margin: 0; padding: 0; opacity: 0; {orientation}";
        }
    }

    private string LabelStyle(bool before)
    {
        var vertical = Orientation == ShadcnOrientation.Vertical;
        var placement = vertical
            ? before
                ? "top: 0.5rem; left: 0.5rem"
                : "bottom: 0.5rem; left: 0.5rem"
            : before
                ? "top: 0.5rem; left: 0.5rem"
                : "top: 0.5rem; right: 0.5rem";
        return $"position: absolute; z-index: 5; {placement}; pointer-events: none; border: 1px solid var(--border); border-radius: calc(var(--radius) - 4px); background-color: color-mix(in oklab, var(--background) 85%, transparent); padding: 0.125rem 0.5rem; font-size: 0.75rem; color: var(--foreground); backdrop-filter: blur(4px)";
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _value = Clamp(Value);
        _lastValueParameter = Value;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (_lastValueParameter is null || !Value.Equals(_lastValueParameter.Value))
        {
            _lastValueParameter = Value;
            _value = Clamp(Value);
        }
    }

    /// <summary>Sets the comparison position, clamps it to 0–100 and raises <see cref="ValueChanged"/>.</summary>
    /// <param name="value">The new position in percentage points.</param>
    public async Task SetValueAsync(double value)
    {
        var next = Clamp(value);
        if (Math.Abs(next - _value) < 0.000_1d)
        {
            return;
        }

        _value = next;
        await ValueChanged.InvokeAsync(next);
    }

    private static double Clamp(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, 0d, 100d) : 0d;

    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        if (double.TryParse(
            args.Value?.ToString(),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var parsed))
        {
            var next = Orientation == ShadcnOrientation.Vertical ? 100d - parsed : parsed;
            await SetValueAsync(next);
        }
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (!Keyboard)
        {
            return;
        }

        if (args.Key == "Home")
        {
            await SetValueAsync(0d);
            return;
        }

        if (args.Key == "End")
        {
            await SetValueAsync(100d);
            return;
        }

        var vertical = Orientation == ShadcnOrientation.Vertical;
        var direction = args.Key switch
        {
            "PageUp" => -1,
            "PageDown" => 1,
            "ArrowLeft" => -1,
            "ArrowRight" => 1,
            "ArrowUp" => vertical ? -1 : 1,
            "ArrowDown" => vertical ? 1 : -1,
            _ => 0,
        };
        if (direction == 0)
        {
            return;
        }

        var page = args.Key is "PageUp" or "PageDown" || args.ShiftKey;
        var multiplier = page ? 10d : 1d;
        await SetValueAsync(_value + (Math.Max(0.01d, Step) * multiplier * direction));
    }

    private void BeginDrag()
    {
        if (_dragging)
        {
            return;
        }

        _dragging = true;
        StateHasChanged();
    }

    private void EndDrag()
    {
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        StateHasChanged();
    }
}
