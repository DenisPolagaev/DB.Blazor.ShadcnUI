using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The comparison a <see cref="ShadcnCompareValidator"/> applies to its two values.</summary>
public enum ComparisonOperator
{
    /// <summary>The field value must equal the comparison value.</summary>
    Equal,

    /// <summary>The field value must differ from the comparison value.</summary>
    NotEqual,

    /// <summary>The field value must be greater than the comparison value.</summary>
    GreaterThan,

    /// <summary>The field value must be greater than or equal to the comparison value.</summary>
    GreaterThanOrEqual,

    /// <summary>The field value must be less than the comparison value.</summary>
    LessThan,

    /// <summary>The field value must be less than or equal to the comparison value.</summary>
    LessThanOrEqual,
}

/// <summary>
/// Compares the field's value with another expression, for example a password confirmation
/// (<c>Operator="ComparisonOperator.Equal" CompareTo="() =&gt; model.Password"</c>).
/// </summary>
/// <remarks>
/// Strings are compared ordinally; other values use <see cref="IComparable"/> on the field's type,
/// converting the comparison value when the two types differ.
/// </remarks>
public partial class ShadcnCompareValidator : ShadcnValidatorBase
{
    private Func<object?>? _compareAccessor;
    private Expression<Func<object?>>? _compareSource;

    /// <summary>The expression that produces the value to compare against.</summary>
    [Parameter]
    [EditorRequired]
    public Expression<Func<object?>>? CompareTo { get; set; }

    /// <summary>The comparison to apply; <see cref="ComparisonOperator.Equal"/> by default.</summary>
    [Parameter]
    public ComparisonOperator Operator { get; set; } = ComparisonOperator.Equal;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (!ReferenceEquals(_compareSource, CompareTo))
        {
            _compareSource = CompareTo;
            _compareAccessor = CompareTo?.Compile();
        }
    }

    /// <inheritdoc />
    protected override string? ValidateValue(object? value)
    {
        if (_compareAccessor is null)
        {
            return null;
        }

        var comparison = Compare(value, _compareAccessor());
        if (comparison is null)
        {
            return EffectiveMessage;
        }

        var valid = Operator switch
        {
            ComparisonOperator.Equal => comparison == 0,
            ComparisonOperator.NotEqual => comparison != 0,
            ComparisonOperator.GreaterThan => comparison > 0,
            ComparisonOperator.GreaterThanOrEqual => comparison >= 0,
            ComparisonOperator.LessThan => comparison < 0,
            ComparisonOperator.LessThanOrEqual => comparison <= 0,
            _ => false,
        };

        return valid ? null : EffectiveMessage;
    }

    private static int? Compare(object? value, object? other)
    {
        if (value is null && other is null)
        {
            return 0;
        }

        if (value is null)
        {
            return -1;
        }

        if (other is null)
        {
            return 1;
        }

        if (value is string leftText && other is string rightText)
        {
            return string.CompareOrdinal(leftText, rightText);
        }

        try
        {
            if (value.GetType() == other.GetType() && value is IComparable comparable)
            {
                return comparable.CompareTo(other);
            }

            var converted = Convert.ChangeType(other, value.GetType(), CultureInfo.InvariantCulture);
            return value is IComparable leftComparable && converted is not null
                ? leftComparable.CompareTo(converted)
                : null;
        }
        catch (Exception exception) when (
            exception is InvalidCastException or FormatException or OverflowException or ArgumentException)
        {
            return null;
        }
    }
}
