using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using System.Globalization;
using System.Linq.Expressions;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Slider : ShadcnComponent
{
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private readonly EditContextValidationWatcher _validationWatcher;
    private ElementReference _root;
    private DotNetObjectReference<Slider>? _self;
    private IJSObjectReference? _module;
    private List<double>? _internalValues;
    private SliderBindOptions? _boundOptions;
    private IReadOnlyList<double>? _reportedValues;

    /// <summary>Creates the slider and its validation-state watcher.</summary>
    public Slider()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter] private EditContext? CurrentEditContext { get; set; }

    /// <summary>
    /// The options the module snapshots on <c>bindSlider</c>. The thumb values are deliberately not
    /// part of it: the drag reports and paints them from JS, so a rebind is only needed when an
    /// option actually changed (or the parent passed a new <see cref="Values"/> array).
    /// </summary>
    private readonly record struct SliderBindOptions(
        double Min,
        double Max,
        double Step,
        ShadcnOrientation Orientation,
        bool Disabled);

    /// <summary>Current value of the single-value slider.</summary>
    [Parameter] public double Value { get; set; }

    /// <summary>Value change callback of the single-value slider.</summary>
    [Parameter] public EventCallback<double> ValueChanged { get; set; }

    /// <summary>Expression for the single bound value when the slider is used inside an <c>EditForm</c>.</summary>
    [Parameter] public Expression<Func<double>>? ValueExpression { get; set; }

    /// <summary>The values of the multi-thumb slider (Radix's array form), one thumb per value.</summary>
    [Parameter] public IReadOnlyList<double>? Values { get; set; }

    /// <summary>Multi-thumb value change callback.</summary>
    [Parameter] public EventCallback<IReadOnlyList<double>> ValuesChanged { get; set; }

    /// <summary>Expression for the multiple bound values; see <see cref="ValueExpression"/>.</summary>
    [Parameter] public Expression<Func<IReadOnlyList<double>>>? ValuesExpression { get; set; }

    /// <summary>Lower bound, 0 by default.</summary>
    [Parameter] public double Min { get; set; }

    /// <summary>Upper bound, 100 by default.</summary>
    [Parameter] public double Max { get; set; } = 100;

    /// <summary>Step, 1 by default.</summary>
    [Parameter] public double Step { get; set; } = 1;

    /// <summary>Layout direction.</summary>
    [Parameter] public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    /// <summary>Disables the slider.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Accessible label for the range input (single value) or for every thumb (multiple values).</summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>Native form field name posted by the single-value range (and by the hidden multiple input).</summary>
    [Parameter] public string? Name { get; set; }

    /// <summary>Marks the single-value range (or the multiple group) as required.</summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>
    /// Typed DOM <c>id</c> of the range input (single value) or of the root group (multiple values),
    /// for <c>Label.For</c> and ARIA wiring. A splatted <c>id</c> keeps working when this is left
    /// <c>null</c>.
    /// </summary>
    [Parameter] public string? Id { get; set; }

    [CascadingParameter] private ShadcnDirection? Direction { get; set; }

    /// <summary>True when the slider renders one thumb per value (Radix's array form).</summary>
    public bool IsMultiple => Values is not null || ValuesChanged.HasDelegate;

    /// <summary>True when the bound field currently has validation messages.</summary>
    public bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, BoundExpression);

    /// <summary>The expression the value notification uses, matching the single/multiple mode.</summary>
    private Expression? BoundExpression => IsMultiple
        ? (Expression?)ValuesExpression ?? ValueExpression
        : (Expression?)ValueExpression ?? ValuesExpression;

    /// <summary>The values rendered as thumbs.</summary>
    public IReadOnlyList<double> CurrentValues => IsMultiple
        ? ValuesChanged.HasDelegate && Values is not null
            ? Values
            : _internalValues ?? Values ?? EmptyValues
        : [Value];

    /// <summary>
    /// Shared empty list: `CurrentValues` is compared by reference on every render to decide whether
    /// the module already has the values, and a fresh `[]` would read as a change every time.
    /// </summary>
    private static readonly double[] EmptyValues = [];

    /// <inheritdoc />
    protected override void OnInitialized() => _internalValues = Values?.ToList();

    /// <inheritdoc />
    protected override void OnParametersSet() => _validationWatcher.Attach(CurrentEditContext);

    /// <summary>
    /// The lower bound actually applied. An inverted <see cref="Min"/>/<see cref="Max"/> pair is
    /// swapped, so the native range and the percentage math never see an empty range.
    /// </summary>
    private double EffectiveMin => Min > Max ? Max : Min;

    /// <summary>The upper bound actually applied; see <see cref="EffectiveMin"/>.</summary>
    private double EffectiveMax => Min > Max ? Min : Max;

    /// <summary>The step actually applied; a non-positive <see cref="Step"/> falls back to <c>1</c>.</summary>
    private double EffectiveStep => Step > 0d ? Step : 1d;

    private double Percent(double value) => EffectiveMax <= EffectiveMin
        ? 0
        : Math.Clamp((value - EffectiveMin) / (EffectiveMax - EffectiveMin) * 100d, 0d, 100d);

    private string MinText => EffectiveMin.ToString(CultureInfo.InvariantCulture);

    private string MaxText => EffectiveMax.ToString(CultureInfo.InvariantCulture);

    private string StepText => EffectiveStep.ToString(CultureInfo.InvariantCulture);

    private static string ValueText(double value) => value.ToString(CultureInfo.InvariantCulture);

    private string? InputStyle => Orientation == ShadcnOrientation.Vertical
        ? "writing-mode: vertical-lr; direction: rtl"
        : null;

    private string? RangeStyle
    {
        get
        {
            if (!IsMultiple)
            {
                var percent = Percent(Value).ToString("0.###", CultureInfo.InvariantCulture);
                // The root element already carries Style; repeating it here would size the fill.
                return Orientation == ShadcnOrientation.Vertical
                    ? $"height: {percent}%"
                    : $"width: {percent}%";
            }

            var percentages = CurrentValues.Select(Percent).ToArray();
            var start = percentages.Length == 0 ? 0 : percentages.Min();
            var end = percentages.Length == 0 ? 100 : 100 - percentages.Max();
            var startText = start.ToString("0.###", CultureInfo.InvariantCulture);
            var endText = end.ToString("0.###", CultureInfo.InvariantCulture);
            // Radix's SliderRange: the bar spans from the lowest to the highest thumb.
            return Orientation == ShadcnOrientation.Vertical
                ? $"bottom: {startText}%; top: {endText}%"
                : $"left: {startText}%; right: {endText}%";
        }
    }

    private string ThumbStyleFor(double value)
    {
        var percent = Percent(value).ToString("0.###", CultureInfo.InvariantCulture);
        return Orientation == ShadcnOrientation.Vertical
            ? $"position: absolute; bottom: calc({percent}% - 0.375rem); left: 50%; transform: translateX(-50%)"
            : $"position: absolute; left: calc({percent}% - 0.375rem); top: 50%; transform: translateY(-50%)";
    }

    /// <summary>Radix's thumb label: Minimum/Maximum for two thumbs, "Value n of m" above two.</summary>
    private string? DefaultThumbLabel(int index) => CurrentValues.Count switch
    {
        > 2 => $"Value {index + 1} of {CurrentValues.Count}",
        2 => index == 0 ? "Minimum" : "Maximum",
        _ => null,
    };

    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        if (IsMultiple)
        {
            return;
        }

        if (double.TryParse(args.Value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var next))
        {
            Value = next;
            await ValueChanged.InvokeAsync(next);
            EditContextBridge.NotifyFieldChanged(CurrentEditContext, (Expression?)ValueExpression ?? ValuesExpression);
        }
    }

    private async Task HandleThumbKeyDownAsync(int index, KeyboardEventArgs args)
    {
        if (Disabled || !IsMultiple)
        {
            return;
        }

        var values = CurrentValues.ToList();
        if (index < 0 || index >= values.Count)
        {
            return;
        }

        if (args.Key == "Home")
        {
            await SetThumbValueAsync(index, EffectiveMin);
            return;
        }

        if (args.Key == "End")
        {
            await SetThumbValueAsync(index, EffectiveMax);
            return;
        }

        var step = args.Key is "PageUp" or "PageDown" || args.ShiftKey ? 10 : 1;
        var direction = args.Key switch
        {
            "ArrowRight" or "ArrowUp" or "PageUp" => 1,
            "ArrowLeft" or "ArrowDown" or "PageDown" => -1,
            _ => 0,
        };
        if (direction == 0)
        {
            return;
        }

        if (Direction == ShadcnDirection.Rtl && Orientation == ShadcnOrientation.Horizontal)
        {
            direction = -direction;
        }

        await SetThumbValueAsync(index, values[index] + (EffectiveStep * step * direction));
    }

    /// <summary>Sets one thumb (pointer drag or keyboard) and keeps the values sorted like Radix.</summary>
    public async Task SetThumbValueAsync(int index, double value)
    {
        var current = CurrentValues.ToList();
        if (index < 0 || index >= current.Count)
        {
            return;
        }

        var next = current.ToList();
        next[index] = Snap(value);
        next.Sort();
        _internalValues = next;
        if (ValuesChanged.HasDelegate)
        {
            Values = next;
        }

        // JS already painted this list: the next render must not push it back over the interop
        // boundary (that would be one round trip per drag frame).
        _reportedValues = next;

        await ValuesChanged.InvokeAsync(next);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, (Expression?)ValuesExpression ?? ValueExpression);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The JS drag entry point (<c>SetThumbValueFromJs</c>).</summary>
    [JSInvokable]
    public Task SetThumbValueFromJs(int index, double value) => SetThumbValueAsync(index, value);

    /// <summary>Rounds to the step grid and clamps into [<see cref="Min"/>, <see cref="Max"/>], like Radix.</summary>
    private double Snap(double value)
    {
        var clamped = Math.Clamp(value, EffectiveMin, EffectiveMax);
        var stepText = EffectiveStep.ToString(CultureInfo.InvariantCulture);
        var dot = stepText.IndexOf('.');
        var decimals = dot < 0 ? 0 : stepText.Length - dot - 1;
        return Math.Round(
            Math.Round((clamped - EffectiveMin) / EffectiveStep) * EffectiveStep + EffectiveMin,
            decimals);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!IsMultiple)
        {
            return;
        }

        var current = CurrentValues;
        var options = new SliderBindOptions(EffectiveMin, EffectiveMax, EffectiveStep, Orientation, Disabled);
        // A drag changes the values on both sides, so the component re-renders once per reported
        // value: rebinding then would be a round trip per frame for an unchanged option snapshot.
        if (_module is not null && _boundOptions == options && ReferenceEquals(current, _reportedValues))
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js);
            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindSlider", _root, _self, new
            {
                min = EffectiveMin,
                max = EffectiveMax,
                step = EffectiveStep,
                orientation = Orientation.ToDataValue(),
                disabled = Disabled,
                values = current.ToArray(),
            });
            _boundOptions = options;
            _reportedValues = current;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_module is not null && _boundOptions is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "unbindSlider", _root);
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        _self?.Dispose();
        _validationWatcher.Dispose();

        GC.SuppressFinalize(this);
    }

    private string? Classes => ShadcnSplat.MergeClass(
        AdditionalAttributes,
        MergeClass("cn-slider relative flex w-full touch-none items-center select-none data-disabled:opacity-50 data-vertical:h-full data-vertical:w-auto data-vertical:flex-col"));

    private string? Styles => ShadcnSplat.MergeStyle(AdditionalAttributes, Style);

    private IReadOnlyDictionary<string, object>? Attributes => ShadcnSplat.Resolve(
        AdditionalAttributes,
        ("id", Id),
        ("class", Classes),
        ("style", Styles));

    private static string TrackClasses => "cn-slider-track relative grow overflow-hidden data-horizontal:w-full data-vertical:h-full";

    private static string RangeClasses => "cn-slider-range absolute select-none data-horizontal:h-full data-vertical:w-full";

    private static string ThumbClasses => "cn-slider-thumb block shrink-0 select-none disabled:pointer-events-none disabled:opacity-50";
}
