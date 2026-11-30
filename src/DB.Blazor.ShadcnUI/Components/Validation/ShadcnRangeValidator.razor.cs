using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Validates that a field's value lies inside an inclusive range built from two
/// <see cref="IComparable"/> bounds.
/// </summary>
/// <remarks>
/// The bounds may be of the same type as the value (the usual case) or convertible to it, so
/// <c>Min="1"</c> works for an <c>int</c> field. A <c>null</c> value fails unless
/// <see cref="AllowNull"/> is <c>true</c>.
/// </remarks>
public partial class ShadcnRangeValidator : ShadcnValidatorBase
{
    /// <summary>The inclusive lower bound, or <c>null</c> for no lower bound.</summary>
    [Parameter]
    public IComparable? Min { get; set; }

    /// <summary>The inclusive upper bound, or <c>null</c> for no upper bound.</summary>
    [Parameter]
    public IComparable? Max { get; set; }

    /// <summary>Treats a <c>null</c> value as valid (an optional field). <c>false</c> by default.</summary>
    [Parameter]
    public bool AllowNull { get; set; }

    /// <inheritdoc />
    protected override string? ValidateValue(object? value)
    {
        if (value is null)
        {
            return AllowNull ? null : EffectiveMessage;
        }

        if (Min is not null)
        {
            var lower = Compare(value, Min);
            if (lower is not { } comparison || comparison < 0)
            {
                return EffectiveMessage;
            }
        }

        if (Max is not null)
        {
            var upper = Compare(value, Max);
            if (upper is not { } comparison || comparison > 0)
            {
                return EffectiveMessage;
            }
        }

        return null;
    }

    private static int? Compare(object value, IComparable bound)
    {
        try
        {
            if (IsNumeric(value.GetType()) && IsNumeric(bound.GetType()))
            {
                // Compare numerics as decimals so an int bound does not round a double value
                // (17.5 against Min = 18 must stay invalid).
                return Convert.ToDecimal(value, CultureInfo.InvariantCulture)
                    .CompareTo(Convert.ToDecimal(bound, CultureInfo.InvariantCulture));
            }

            if (value.GetType() == bound.GetType() && value is IComparable comparable)
            {
                return comparable.CompareTo(bound);
            }

            var converted = Convert.ChangeType(value, bound.GetType(), CultureInfo.InvariantCulture);
            return converted is IComparable convertedComparable
                ? convertedComparable.CompareTo(bound)
                : null;
        }
        catch (Exception exception) when (
            exception is InvalidCastException or FormatException or OverflowException or ArgumentException)
        {
            return null;
        }
    }

    private static bool IsNumeric(Type type) =>
        Type.GetTypeCode(Nullable.GetUnderlyingType(type) ?? type) is
            TypeCode.Byte or TypeCode.SByte or TypeCode.Int16 or TypeCode.UInt16 or
            TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or
            TypeCode.Single or TypeCode.Double or TypeCode.Decimal;
}
