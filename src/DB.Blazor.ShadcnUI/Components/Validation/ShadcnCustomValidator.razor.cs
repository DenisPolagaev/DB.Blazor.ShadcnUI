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

    /// <summary>
    /// Asynchronous validator returning the error message, or <c>null</c> when valid. Cancelled when
    /// the field changes again, the validator is disposed or another validation supersedes it.
    /// </summary>
    [Parameter]
    public Func<object?, CancellationToken, Task<string?>>? ValidateAsync { get; set; }

    /// <summary>Asynchronous predicate that returns <c>true</c> when the value is valid.</summary>
    [Parameter]
    public Func<object?, CancellationToken, Task<bool>>? IsValidAsync { get; set; }

    /// <summary>Debounce in milliseconds before an asynchronous validation starts; 0 validates immediately.</summary>
    [Parameter]
    public int DebounceMilliseconds { get; set; }

    /// <inheritdoc />
    protected override bool HasAsyncValidation => ValidateAsync is not null || IsValidAsync is not null;

    /// <inheritdoc />
    protected override int ValidateDebounceMilliseconds => Math.Max(0, DebounceMilliseconds);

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

    /// <inheritdoc />
    protected override async ValueTask<string?> ValidateValueAsync(object? value, CancellationToken cancellationToken)
    {
        if (ValidateAsync is not null)
        {
            var message = await ValidateAsync(value, cancellationToken).ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(message) ? null : message;
        }

        if (IsValidAsync is not null)
        {
            return await IsValidAsync(value, cancellationToken).ConfigureAwait(false)
                ? null
                : EffectiveMessage;
        }

        return ValidateValue(value);
    }
}
