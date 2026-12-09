using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of the editable fields: <see cref="ShadcnFieldBase"/> plus the read-only flag. Controls that
/// only display or pick a value (a file queue) stay on <see cref="ShadcnFieldBase"/>; anything that
/// keeps the value visible while blocking edits derives from this type.
/// </summary>
public abstract class ShadcnEditableFieldBase : ShadcnFieldBase
{
    /// <summary>Keeps the value visible but blocks edits.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }
}
