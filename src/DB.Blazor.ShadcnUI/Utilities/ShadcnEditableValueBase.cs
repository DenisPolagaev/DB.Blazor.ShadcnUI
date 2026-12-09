using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of an editable value control: <see cref="ShadcnValueBase{TValue}"/> plus the read-only flag.
/// Text inputs and pickers that keep the value visible while blocking edits derive from this type;
/// a control that only selects a value stays on <see cref="ShadcnValueBase{TValue}"/>.
/// </summary>
/// <typeparam name="TValue">The bound value type.</typeparam>
public abstract class ShadcnEditableValueBase<TValue> : ShadcnValueBase<TValue>
{
    /// <summary>Keeps the value visible but blocks edits.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }
}
