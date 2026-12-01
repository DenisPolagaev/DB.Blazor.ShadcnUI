using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One dialog the <see cref="ShadcnDialogService"/> asked <see cref="DialogHost"/> to render.
/// </summary>
/// <remarks>
/// The service owns the list; the host renders one <see cref="ResponsiveDialog"/> per request and
/// removes it after the panel closed. <see cref="Parameters"/> already contains the typed
/// <see cref="DialogInstance"/> under <c>"Dialog"</c>, so the dialog component receives it through
/// <c>DynamicComponent</c> by name.
/// </remarks>
public sealed class DialogRequest
{
    /// <summary>The dialog component type passed to <c>DynamicComponent</c>.</summary>
    public required Type ComponentType { get; init; }

    /// <summary>The parameters handed to the component, including the typed <c>Dialog</c> handle.</summary>
    public required IDictionary<string, object?> Parameters { get; init; }

    /// <summary>The handle the component settles; the caller's await completes with it.</summary>
    public required DialogInstance Dialog { get; init; }

    /// <summary>The <see cref="ResponsiveDialog"/> options (header, size, side, breakpoint, close flags, class).</summary>
    public DialogOptions Options { get; init; } = new();
}
