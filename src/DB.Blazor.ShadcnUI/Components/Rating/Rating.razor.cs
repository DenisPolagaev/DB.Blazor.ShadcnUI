using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// ReUI <c>Rating</c>: a star rating with a hover preview, optional half precision, click-to-clear
/// and full keyboard control.
/// </summary>
/// <remarks>
/// <para>
/// ReUI's rating is a presentational row of stars: it renders partial fill from <c>rating</c> and
/// only raises <c>onRatingChange</c> on click. The port adds the interactive contract the DiceUI
/// rating models on top of it (roving radio buttons, hover preview, arrow/Home/End keys, clearable
/// value and <c>EditForm</c> notification), because a form control needs those.
/// </para>
/// <para>
/// Deliberate differences: there is no pointer hit-testing JS. With <see cref="Precision"/> 0.5 the
/// left half of a star commits <c>n - 0.5</c> and the right half <c>n</c>, using the pointer offset
/// inside the 20px star box (the same measurement DiceUI takes from
/// <c>getBoundingClientRect</c>); a click without a usable offset is treated as the right half.
/// <see cref="Value"/> is clamped to <c>0..Max</c> for display but is not silently rewritten when
/// the parent passes an out-of-range value; the next interaction snaps it.
/// </para>
/// </remarks>
public partial class Rating : ShadcnComponent
{
    /// <summary>The width of one star in CSS pixels; half-precision hit testing splits it in two.</summary>
    private const double StarSizePixels = 20d;

    private double? _hovered;

    /// <summary>The ambient form context, used only to notify <c>EditForm</c> and read validity.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The committed rating, <c>0</c>..<see cref="Max"/>.</summary>
    [Parameter]
    public double Value { get; set; }

    /// <summary>Value change callback, raised on click and on every keyboard change.</summary>
    [Parameter]
    public EventCallback<double> ValueChanged { get; set; }

    /// <summary>The maximum rating (the number of stars), <c>5</c> by default.</summary>
    [Parameter]
    public double Max { get; set; } = 5d;

    /// <summary>
    /// Step granularity, <c>1</c> by default. Only <c>1</c> and <c>0.5</c> are meaningful; the value
    /// is clamped into that range, so anything below <c>1</c> behaves as <c>0.5</c> and anything
    /// above <c>1</c> behaves as <c>1</c>.
    /// </summary>
    [Parameter]
    public double Precision { get; set; } = 1d;

    /// <summary>Makes the rating read-only: it stays focusable but no interaction commits a value.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Disables the rating and its buttons.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Clicking the current value clears it back to <c>0</c>, <c>true</c> by default.</summary>
    [Parameter]
    public bool AllowClear { get; set; } = true;

    /// <summary>Accessible label of the <c>radiogroup</c>.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Native form field name; when set, a hidden input posts the committed value.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Exposes the group as required through <c>aria-required="true"</c>.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>
    /// Typed DOM <c>id</c> of the <c>radiogroup</c>, for <c>Label.For</c> and ARIA wiring. A
    /// splatted <c>id</c> keeps working when this is left <c>null</c>.
    /// </summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>Shows the numeric value next to the stars.</summary>
    [Parameter]
    public bool ShowValue { get; set; }

    /// <summary>Custom filled-star content; the default is an inline yellow star.</summary>
    [Parameter]
    public RenderFragment? Icon { get; set; }

    /// <summary>Custom empty-star content; the default is an inline muted outline star.</summary>
    [Parameter]
    public RenderFragment? EmptyIcon { get; set; }

    /// <summary>Expression for validation messages when the field is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<double>>? ValueExpression { get; set; }

    /// <summary>The step actually applied: <c>1</c> or <c>0.5</c>.</summary>
    private double EffectivePrecision => Precision >= 1d ? 1d : 0.5d;

    /// <summary>The largest committed value; a non-positive <see cref="Max"/> is treated as <c>5</c>.</summary>
    private double EffectiveMax => Max > 0d ? Max : 5d;

    /// <summary>The number of rendered stars.</summary>
    private int StarCount => Math.Max(1, (int)Math.Floor(EffectiveMax));

    /// <summary>The value painted while hovering, otherwise the committed value.</summary>
    private double PreviewValue => Math.Clamp(_hovered ?? Value, 0d, EffectiveMax);

    /// <summary>True when the field has validation messages for <see cref="ValueExpression"/>.</summary>
    private bool IsInvalid => CurrentEditContext is not null &&
                              ValueExpression is not null &&
                              CurrentEditContext.GetValidationMessages(FieldIdentifier.Create(ValueExpression)).Any();

    /// <summary>The committed value as an invariant <c>aria-valuenow</c> string.</summary>
    private string ValueText => Math.Clamp(Value, 0d, EffectiveMax).ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>The maximum as an invariant <c>aria-valuemax</c> string.</summary>
    private string MaxText => EffectiveMax.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>The localized value rendered by <see cref="ShowValue"/>.</summary>
    private string DisplayValue =>
        Math.Clamp(PreviewValue, 0d, EffectiveMax).ToString("0.0", ShadcnLocalizer.CurrentCulture);

    /// <summary>Localized <c>aria-label</c> of the star that rates <paramref name="index"/>.</summary>
    private string RateLabel(int index) => ShadcnLocalizer.Format("Rate {0} of {1}", index, StarCount);

    /// <summary>The filled fraction of one star, <c>0</c>..<c>100</c>.</summary>
    private double FillPercent(int index)
    {
        var value = PreviewValue;
        if (value >= index)
        {
            return 100d;
        }

        if (value <= index - 1)
        {
            return 0d;
        }

        return Math.Round((value - (index - 1)) * 100d, 2);
    }

    /// <summary>The state token of one star, matching ReUI's full/partial/empty rendering.</summary>
    private static string StateOf(double percent) => percent >= 100d
        ? "full"
        : percent > 0d ? "partial" : "empty";

    /// <summary>Inline clip width of the filled overlay.</summary>
    private static string FillStyle(double percent) =>
        "width: " + percent.ToString("0.##", CultureInfo.InvariantCulture) + "%";

    /// <summary>Roving tab stop: the selected star (a half value belongs to the star above it).</summary>
    private int TabStopIndex => Math.Clamp((int)Math.Ceiling(Math.Clamp(Value, 0d, EffectiveMax)), 1, StarCount);

    /// <summary>The value a pointer offset inside <paramref name="index"/> represents.</summary>
    private double ValueForOffset(int index, MouseEventArgs args)
    {
        if (EffectivePrecision >= 1d)
        {
            return index;
        }

        return args.OffsetX > 0d && args.OffsetX < StarSizePixels / 2d ? index - 0.5 : index;
    }

    private void HandleHover(int index, MouseEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        _hovered = ValueForOffset(index, args);
    }

    private void HandleMouseLeave()
    {
        if (_hovered is not null)
        {
            _hovered = null;
        }
    }

    private async Task HandleClickAsync(int index, MouseEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        var next = ValueForOffset(index, args);
        if (AllowClear && Math.Abs(next - Value) < 1e-9)
        {
            next = 0d;
        }

        _hovered = null;
        await SetValueAsync(next);
    }

    private async Task HandleKeyDownAsync(int index, KeyboardEventArgs args)
    {
        if (Disabled || ReadOnly)
        {
            return;
        }

        switch (args.Key)
        {
            case "Enter":
            case " ":
                await SetValueAsync(index);
                break;

            case "ArrowRight":
            case "ArrowUp":
                await StepAsync(EffectivePrecision);
                break;

            case "ArrowLeft":
            case "ArrowDown":
                await StepAsync(-EffectivePrecision);
                break;

            case "Home":
                await SetValueAsync(0d);
                break;

            case "End":
                await SetValueAsync(EffectiveMax);
                break;
        }
    }

    private Task StepAsync(double delta) => SetValueAsync(Value + delta);

    /// <summary>Clamps, snaps to the precision grid and publishes the value.</summary>
    private async Task SetValueAsync(double value)
    {
        var next = Snap(Math.Clamp(value, 0d, EffectiveMax));
        if (Math.Abs(next - Value) < 1e-9)
        {
            return;
        }

        _hovered = null;
        Value = next;
        await ValueChanged.InvokeAsync(next);

        if (CurrentEditContext is not null && ValueExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(ValueExpression));
        }
    }

    /// <summary>Rounds to the half or whole grid.</summary>
    private double Snap(double value) => Math.Round(value / EffectivePrecision, MidpointRounding.AwayFromZero) * EffectivePrecision;

    private string? Classes => ShadcnSplat.MergeClass(
        AdditionalAttributes,
        MergeClass("cn-rating flex items-center gap-2"));

    private string? Styles => ShadcnSplat.MergeStyle(AdditionalAttributes, Style);

    private IReadOnlyDictionary<string, object>? Attributes => ShadcnSplat.Resolve(
        AdditionalAttributes,
        ("id", Id),
        ("aria-required", Required ? "true" : null),
        ("class", Classes),
        ("style", Styles));

    private static string ItemsClasses => "cn-rating-items flex items-center gap-1";

    private static string ItemClasses =>
        "cn-rating-item group relative inline-flex size-5 cursor-pointer items-center justify-center rounded-sm " +
        "outline-none transition-colors focus-visible:ring-3 focus-visible:ring-ring/50 " +
        "disabled:cursor-not-allowed disabled:opacity-50 data-readonly:cursor-default";

    private static string EmptyStarClasses => "cn-rating-star inline-flex size-5 text-muted-foreground/30";

    private static string FilledStarClasses => "cn-rating-star-filled inline-flex size-5 fill-yellow-400 text-yellow-400";

    private static string ValueClasses => "cn-rating-value w-5 text-sm text-muted-foreground tabular-nums";
}
