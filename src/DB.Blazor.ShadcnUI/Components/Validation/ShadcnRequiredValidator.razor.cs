using System.Collections;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Requires the field to have a value: <c>null</c>, an empty/whitespace string, an empty
/// <see cref="IEnumerable"/> (other than a string) and <see cref="Guid.Empty"/> are invalid.
/// </summary>
/// <remarks>
/// The default message is the localised <c>Required</c> string; set
/// <see cref="ShadcnValidatorBase.Message"/> to override it.
/// </remarks>
public partial class ShadcnRequiredValidator : ShadcnValidatorBase
{
    /// <inheritdoc />
    protected override string DefaultMessage => ShadcnLocalizer.Get("Required");

    /// <inheritdoc />
    protected override string? ValidateValue(object? value)
    {
        var hasValue = value switch
        {
            null => false,
            string text => !string.IsNullOrWhiteSpace(text),
            Guid guid => guid != Guid.Empty,
            IEnumerable sequence => HasItems(sequence),
            _ => true,
        };

        return hasValue ? null : EffectiveMessage;
    }

    private static bool HasItems(IEnumerable sequence)
    {
        var enumerator = sequence.GetEnumerator();
        try
        {
            return enumerator.MoveNext();
        }
        finally
        {
            (enumerator as IDisposable)?.Dispose();
        }
    }
}
