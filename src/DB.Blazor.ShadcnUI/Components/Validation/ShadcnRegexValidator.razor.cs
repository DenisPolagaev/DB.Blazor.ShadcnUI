using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Validates that the invariant text of a field's value matches a regular expression.
/// </summary>
/// <remarks>
/// A <c>null</c> or empty value is valid, so a format rule can be combined with
/// <see cref="ShadcnRequiredValidator"/> for a required, patterned field. The pattern must match the
/// whole value when it is anchored with <c>^</c>/<c>$</c>; use those anchors explicitly.
/// </remarks>
public partial class ShadcnRegexValidator : ShadcnValidatorBase
{
    /// <summary>The .NET regular expression the value must match.</summary>
    [Parameter]
    [EditorRequired]
    public string? Pattern { get; set; }

    /// <summary>An optional match timeout; <c>null</c> uses the regular expression defaults.</summary>
    [Parameter]
    public TimeSpan? MatchTimeout { get; set; }

    /// <inheritdoc />
    protected override string? ValidateValue(object? value)
    {
        if (value is null)
        {
            return null;
        }

        var text = value as string ?? Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(Pattern))
        {
            return null;
        }

        var matches = MatchTimeout is { } timeout
            ? Regex.IsMatch(text, Pattern, RegexOptions.None, timeout)
            : Regex.IsMatch(text, Pattern);

        return matches ? null : EffectiveMessage;
    }
}
