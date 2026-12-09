using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SidebarInput : ShadcnComponent
{
    /// <summary>The input type, <c>text</c> by default (`search` in the shadcn sidebar).</summary>
    [Parameter] public string Type { get; set; } = "text";

    /// <summary>The current value.</summary>
    [Parameter] public string? Value { get; set; }

    /// <summary>Raised when the value changes.</summary>
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>The hint text shown while the field is empty.</summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>The form field name.</summary>
    [Parameter] public string? Name { get; set; }

    /// <summary>Disables the field.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Makes the field read-only.</summary>
    [Parameter] public bool ReadOnly { get; set; }
}
