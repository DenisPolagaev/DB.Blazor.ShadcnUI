using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The toast variants Sonner renders an icon for.</summary>
public enum ToastType
{
    /// <summary>A plain toast, no icon (Sonner's <c>toast()</c>).</summary>
    Default,

    /// <summary>A success toast (check icon).</summary>
    Success,

    /// <summary>An informational toast (info icon).</summary>
    Info,

    /// <summary>A warning toast (triangle icon).</summary>
    Warning,

    /// <summary>An error toast (octagon icon).</summary>
    Error,

    /// <summary>A loading toast (spinning loader).</summary>
    Loading,
}

/// <summary>One toast: shadcn/ui's sonner renders title + description with an optional action.</summary>
public sealed record ToastMessage(
    Guid Id,
    string Title,
    string? Description,
    string? Action,
    DateTimeOffset CreatedAt,
    ToastType Type = ToastType.Default);

/// <summary>
/// The toast queue behind <see cref="Toaster"/>. Register it scoped (<c>AddScoped&lt;ToastService&gt;()</c>)
/// and call <see cref="Show(string, string?, string?, ToastType)"/> from anywhere.
/// </summary>
public sealed class ToastService
{
    private readonly List<ToastMessage> _toasts = [];

    /// <summary>Raised when the set of visible toasts changes.</summary>
    public event Action? Changed;

    /// <summary>Currently visible toasts, newest first.</summary>
    public IReadOnlyList<ToastMessage> Toasts => _toasts;

    /// <summary>Queues a toast and returns its id.</summary>
    public Guid Show(string title, string? description = null, string? action = null, ToastType type = ToastType.Default)
    {
        var toast = new ToastMessage(Guid.NewGuid(), title, description, action, DateTimeOffset.UtcNow, type);
        _toasts.Insert(0, toast);
        Changed?.Invoke();
        return toast.Id;
    }

    /// <summary>Queues a toast of <paramref name="type"/> and returns its id.</summary>
    public Guid Show(string title, ToastType type, string? description = null, string? action = null) =>
        Show(title, description, action, type);

    /// <summary>Removes a toast by id.</summary>
    public void Dismiss(Guid id)
    {
        if (_toasts.RemoveAll(toast => toast.Id == id) > 0)
        {
            Changed?.Invoke();
        }
    }
}
