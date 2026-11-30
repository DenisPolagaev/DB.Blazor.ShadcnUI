using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Adapts an arbitrary rule to the validator contract, either as a boolean predicate
/// (<see cref="IsValid"/>) or as a callback that returns the error text
/// (<see cref="Validate"/>).
/// </summary>
/// <remarks>
/// <see cref="Validate"/> wins when both callbacks are set: a non-empty return value is the message
/// to show, while <c>null</c>/empty means valid. With <see cref="IsValid"/>, an invalid value uses
/// <see cref="ShadcnValidatorBase.Message"/> (or the localised fallback).
/// </remarks>
public partial class ShadcnCustomValidator : ShadcnValidatorBase
{
    /// <summary>A predicate that returns <c>true</c> when the value is valid.</summary>
    [Parameter]
    public Func<object?, bool>? IsValid { get; set; }

    /// <summary>A callback that returns the message when the value is invalid, or <c>null</c> when valid.</summary>
    [Parameter]
    public Func<object?, string?>? Validate { get; set; }

    /// <inheritdoc />
    protected override string? ValidateValue(object? value)
    {
        if (Validate is not null)
        {
            var message = Validate(value);
            return string.IsNullOrWhiteSpace(message) ? null : message;
        }

        if (IsValid is not null && !IsValid(value))
        {
            return EffectiveMessage;
        }

        return null;
    }
}
