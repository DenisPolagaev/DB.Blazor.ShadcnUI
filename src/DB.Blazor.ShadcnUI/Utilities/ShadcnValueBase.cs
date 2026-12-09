using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of a two-way bound value: <c>Value</c>/<c>ValueChanged</c> for <c>@bind-Value</c> and the
/// expression <c>EditForm</c> uses to report validation. A component adds the value semantics of its
/// family on top (text parsing, a mask, a list of options).
/// </summary>
/// <remarks>
/// The field identity and state come from <see cref="ShadcnFieldBase"/>; the read-only flag does not,
/// so a control that only chooses a value derives from this type and an editable value control uses
/// <see cref="ShadcnEditableValueBase{TValue}"/>.
/// </remarks>
/// <typeparam name="TValue">
/// The bound type. Use a nullable type for a value type (<c>int?</c>, <c>DateTime?</c>) so the
/// "nothing selected" state is representable.
/// </typeparam>
public abstract class ShadcnValueBase<TValue> : ShadcnFieldBase
{
    /// <summary>Two-way bound value (<c>@bind-Value</c>).</summary>
    [Parameter]
    public TValue? Value { get; set; }

    /// <summary>Value change callback.</summary>
    [Parameter]
    public EventCallback<TValue?> ValueChanged { get; set; }

    /// <summary>Expression for validation messages when the control is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<TValue?>>? ValueExpression { get; set; }
}
