using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of the form controls: the identity and state every field exposes — element id, native
/// name, required/disabled flags and the accessible name. A component adds its value, placeholder,
/// read-only mode and family-specific parameters on top.
/// </summary>
/// <remarks>
/// The parameters already existed on each control with the same names and defaults; they are
/// declared once here so the XML docs, the docs API table and the validation contract cannot
/// drift between the input, the pickers and the custom editors.
/// </remarks>
public abstract class ShadcnFieldBase : ShadcnComponent
{
    /// <summary>The element id, used by a <c>FieldLabel For</c> and by the control itself.</summary>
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
