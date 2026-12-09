using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of a part that owns a two-way bound value: <see cref="ShadcnPart"/> plus
/// <c>Value</c>/<c>ValueChanged</c> for <c>@bind-Value</c> and the expression <c>EditForm</c> uses to
/// report validation. It is a part rather than a field, so it keeps <c>ChildContent</c> and does not
/// add the field identity parameters.
/// </summary>
/// <typeparam name="TValue">
/// The bound type. Use a nullable type for a value type (<c>int?</c>, <c>Guid?</c>) so the
/// "nothing selected" state is representable.
/// </typeparam>
public abstract class ShadcnPartValueBase<TValue> : ShadcnPart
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
