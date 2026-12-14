using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>One toast in the queue behind <see cref="Toaster"/>.</summary>
/// <remarks>
/// The record is immutable: <see cref="ToastService.Update(Guid, ToastOptions)"/> replaces the
/// whole presentation of a queued toast and the toaster picks the new values up from
/// <see cref="ToastService.Changed"/>.
/// </remarks>
public sealed record ToastMessage
{
    /// <summary>The identity of the toast; use it with <see cref="ToastService.Dismiss(Guid)"/>.</summary>
    public required Guid Id { get; init; }

    /// <summary>The heading of the toast.</summary>
    public required string Title { get; init; }

    /// <summary>Optional supporting text rendered under the heading.</summary>
    public string? Description { get; init; }

    /// <summary>The action button text, or <see langword="null"/> when the toast has no action.</summary>
    public string? ActionLabel { get; init; }

    /// <summary>The action button callback; <see langword="null"/> renders the label as plain text.</summary>
    public Func<ToastMessage, Task>? Action { get; init; }

    /// <summary>When the toast entered the queue.</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>The variant that selects the icon and the ARIA role.</summary>
    public ToastType Type { get; init; } = ToastType.Default;

    /// <summary>The per-toast duration; <see langword="null"/> falls back to the host's default.</summary>
    public TimeSpan? Duration { get; init; }

    /// <summary>Invoked when the body of the toast is clicked.</summary>
    public Func<ToastMessage, Task>? OnClick { get; init; }

    /// <summary>Invoked exactly once after the toast is removed from the queue.</summary>
    public Action<ToastMessage>? OnDismiss { get; init; }

    /// <summary>Arbitrary state handed back to the callbacks.</summary>
    public object? Payload { get; init; }

    /// <summary>Whether the toast auto-dismisses and renders its close button.</summary>
    public bool Dismissible { get; init; } = true;

    /// <summary>Whether a dismissible toast renders the close button.</summary>
    public bool CloseButton { get; init; } = true;

    /// <summary>An optional custom icon that replaces the variant glyph.</summary>
    public RenderFragment? Icon { get; init; }

    /// <summary>An optional custom body that replaces the title and description.</summary>
    public RenderFragment? Content { get; init; }

    /// <summary>Creates an empty toast for the object-initializer shape used by <see cref="ToastService"/>.</summary>
    public ToastMessage()
    {
    }

}
