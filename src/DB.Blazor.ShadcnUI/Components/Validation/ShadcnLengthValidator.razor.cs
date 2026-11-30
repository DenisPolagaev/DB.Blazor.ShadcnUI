using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Validates the length of a field's value. Both bounds are optional and inclusive; the length is
/// the string length of a string value (the invariant text for any other value).
/// </summary>
/// <remarks>
/// A <c>null</c> value fails when <see cref="Min"/> is set and passes when only
/// <see cref="Max"/> is set, matching the behaviour of the data-annotation length rule.
/// </remarks>
public partial class ShadcnLengthValidator : ShadcnValidatorBase
{
    /// <summary>The minimum accepted length (inclusive), or <c>null</c> for no lower bound.</summary>
    [Parameter]
    public int? Min { get; set; }

    /// <summary>The maximum accepted length (inclusive), or <c>null</c> for no upper bound.</summary>
    [Parameter]
    public int? Max { get; set; }

    /// <inheritdoc />
    protected override string? ValidateValue(object? value)
    {
        if (value is null)
        {
            return Min is null ? null : EffectiveMessage;
        }

        var length = value is string text
            ? text.Length
            : value.ToString()?.Length ?? 0;

        if (Min is { } min && length < min)
        {
            return EffectiveMessage;
        }

        if (Max is { } max && length > max)
        {
            return EffectiveMessage;
        }

        return null;
    }
}
