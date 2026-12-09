using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of a floating root that is also a form field (the select and the combobox): the open state
/// of <see cref="ShadcnFloatingRoot"/> plus the identity every field exposes.
/// </summary>
public abstract class ShadcnFloatingFieldRoot : ShadcnFloatingRoot
{
    /// <summary>The element id, used by a <c>FieldLabel For</c> and by the trigger.</summary>
    [Parameter]
    public string? Id { get; set; }

    /// <summary>The native <c>name</c> the control contributes to a form post.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Marks the field required for native and ARIA validation.</summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>Disables the control: it cannot receive focus, change its value or post one.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The accessible name; when omitted the consumer's own label wiring is used.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }
}
