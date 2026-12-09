using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of the text-entry controls: a bound value with the placeholder and the native
/// <c>autocomplete</c>/<c>inputmode</c> hints. Pickers that own a typable field (date, time,
/// duration, range) derive from it too, so manual entry behaves the same everywhere.
/// </summary>
/// <typeparam name="TValue">The bound value type (for example <c>string</c> or <c>DateTime?</c>).</typeparam>
public abstract class ShadcnTextInputBase<TValue> : ShadcnEditableValueBase<TValue>
{
    /// <summary>Placeholder shown while the field is empty.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Native <c>autocomplete</c> hint (for example <c>email</c>, <c>one-time-code</c> or <c>off</c>).</summary>
    [Parameter]
    public string? AutoComplete { get; set; }

    /// <summary>Native <c>inputmode</c> hint; a family default (numeric, tel, off) applies when omitted.</summary>
    [Parameter]
    public string? InputMode { get; set; }
}
