using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The library's spelling of Blazor's <see cref="DataAnnotationsValidator"/>: place it once inside
/// an <c>EditForm</c> to validate <c>[Required]</c>, <c>[StringLength]</c>, <c>[Range]</c>,
/// <c>[RegularExpression]</c> and the other data-annotation attributes on the model.
/// </summary>
/// <remarks>
/// This is a composition, not a replacement: it renders the standard validator, so the messages
/// land in the same <see cref="EditContext"/> and are read by <c>ValidationMessage</c>,
/// <see cref="FieldError"/> and the fields' <c>aria-invalid</c> state. Use the individual
/// <c>Shadcn*Validator</c> components when the rules live in the form markup instead of attributes.
/// </remarks>
public partial class ShadcnDataAnnotationsValidator
{
}
