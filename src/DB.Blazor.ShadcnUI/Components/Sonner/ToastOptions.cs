using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Everything a single toast can customise beyond its title: the description, the lifecycle
/// callbacks, the per-toast duration and the presentation flags. Pass an instance to
/// <see cref="ToastService.Show(string, ToastOptions?)"/> or one of the typed helpers.
/// </summary>
/// <remarks>
/// A <see langword="null"/> option falls back to the <see cref="Toaster"/> defaults: the toast is
/// dismissible, renders the close button and inherits the host's <c>DurationMilliseconds</c>.
/// </remarks>
public sealed record ToastOptions
{
    /// <summary>Optional supporting text rendered under the title.</summary>
    public string? Description { get; init; }

    /// <summary>The variant that selects the default icon and the ARIA role; <see cref="ToastType.Default"/> by default.</summary>
    public ToastType Type { get; init; } = ToastType.Default;

    /// <summary>
    /// How long this toast stays on screen. <see langword="null"/> uses the host's
    /// <see cref="Toaster.DurationMilliseconds"/>; zero or a negative value keeps the toast open
    /// until it is dismissed explicitly.
    /// </summary>
    public TimeSpan? Duration { get; init; }

    /// <summary>The text of the action button; when omitted no action is rendered.</summary>
    public string? ActionLabel { get; init; }

    /// <summary>
    /// Invoked when the action button is clicked. The callback receives the toast, so the
    /// <see cref="Payload"/> of the action is available to the handler.
    /// </summary>
    public Func<ToastMessage, Task>? Action { get; init; }

    /// <summary>
    /// Invoked when the toast body is clicked. Clicks on the action and close buttons do not
    /// bubble into this callback.
    /// </summary>
    public Func<ToastMessage, Task>? OnClick { get; init; }

    /// <summary>
    /// Invoked exactly once after the toast leaves the queue, whichever path removed it: the
    /// timer, the close button or <see cref="ToastService.Dismiss(Guid)"/>.
    /// </summary>
    public Action<ToastMessage>? OnDismiss { get; init; }

    /// <summary>Arbitrary state handed back to <see cref="OnClick"/>, <see cref="Action"/> and <see cref="OnDismiss"/>.</summary>
    public object? Payload { get; init; }

    /// <summary>
    /// Whether the toast may disappear on its own and whether the close button is rendered. A
    /// non-dismissible toast stays until <see cref="ToastService.Dismiss(Guid)"/> or
    /// <see cref="ToastService.DismissAll"/> is called; <see langword="true"/> by default.
    /// </summary>
    public bool Dismissible { get; init; } = true;

    /// <summary>Whether the close button is rendered on a dismissible toast; <see langword="true"/> by default.</summary>
    public bool CloseButton { get; init; } = true;

    /// <summary>
    /// Optional custom glyph that replaces the icon selected by <see cref="Type"/>. The fragment
    /// is rendered inside the status icon slot of the toast.
    /// </summary>
    public RenderFragment? Icon { get; init; }

    /// <summary>
    /// Custom body that replaces the title and description (the status icon, close button and
    /// action still render). Set it through <see cref="ToastService.Custom"/> or directly when
    /// calling <see cref="ToastService.Show(string, ToastOptions?)"/>.
    /// </summary>
    public RenderFragment? Content { get; init; }
}
