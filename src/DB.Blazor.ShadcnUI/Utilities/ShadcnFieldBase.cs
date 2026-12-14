using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of the form controls: the identity and state every field exposes — element id, native
/// name, required/disabled flags and the accessible name. A component adds its value, placeholder,
/// read-only mode and family-specific parameters on top.
/// </summary>
/// <remarks>
/// <para>
/// The parameters already existed on each control with the same names and defaults; they are
/// declared once here so the XML docs, the docs API table and the validation contract cannot
/// drift between the input, the pickers and the custom editors.
/// </para>
/// <para>
/// The control also consumes the <see cref="FieldContext"/> of an enclosing <c>Field</c>, so
/// <c>aria-describedby</c>/<c>aria-invalid</c>/<c>data-invalid</c> no longer need hand-wired
/// <c>Id</c>/<c>For</c> parameters. An explicit <see cref="Id"/> still wins.
/// </para>
/// </remarks>
public abstract class ShadcnFieldBase : ShadcnComponent
{
    /// <summary>The enclosing <c>Field</c> context, or <c>null</c> when the control is used standalone.</summary>
    [CascadingParameter]
    protected FieldContext? Field { get; set; }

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

    /// <summary>
    /// The id the control renders: an explicit <see cref="Id"/> wins over the enclosing field's
    /// <see cref="FieldContext.ControlId"/>.
    /// </summary>
    protected string? EffectiveId => Id ?? Field?.ControlId;

    /// <summary>
    /// The registered description/error ids of the enclosing field, or <c>null</c> when the control
    /// is standalone or the field has neither part — the value for <c>aria-describedby</c>.
    /// </summary>
    protected string? FieldDescribedBy => Field?.DescribedBy;

    /// <summary>True when the enclosing field is invalid.</summary>
    protected bool FieldInvalid => Field?.Invalid == true;

    /// <summary>
    /// The text <c>aria-invalid</c> and <c>data-invalid</c> receive: <c>"true"</c> while the
    /// enclosing field is invalid, otherwise <see langword="null"/> (the attributes are omitted).
    /// </summary>
    protected string? FieldInvalidText => FieldInvalid ? "true" : null;
}
