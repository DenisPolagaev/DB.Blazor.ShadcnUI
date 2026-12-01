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

/// <summary>
/// The toast queue behind <see cref="Toaster"/>. Register it scoped (<c>AddScoped&lt;ToastService&gt;()</c>)
/// and call <see cref="Show(string, ToastOptions?)"/> from anywhere.
/// </summary>
/// <remarks>
/// The service only owns the queue: it raises <see cref="Changed"/> and <see cref="Toaster"/>
/// renders, schedules the per-toast timers and invokes the interaction callbacks. The dismiss
/// callback belongs to the service because every removal path ends in <see cref="Dismiss(Guid)"/>,
/// so it runs exactly once per toast.
/// </remarks>
public sealed class ToastService
{
    private readonly List<ToastMessage> _toasts = [];

    /// <summary>Raised when the set of visible toasts changes.</summary>
    public event Action? Changed;

    /// <summary>Currently visible toasts, newest first.</summary>
    public IReadOnlyList<ToastMessage> Toasts => _toasts;

    /// <summary>Queues a toast with the default options and returns its id.</summary>
    /// <param name="title">The heading of the toast.</param>
    public Guid Show(string title) => Show(title, (ToastOptions?)null);

    /// <summary>Queues a toast and returns its id.</summary>
    /// <param name="title">The heading of the toast.</param>
    /// <param name="options">Optional per-toast options; the defaults are a plain, dismissible toast.</param>
    public Guid Show(string title, ToastOptions? options = null)
    {
        options ??= new ToastOptions();
        var toast = new ToastMessage
        {
            Id = Guid.NewGuid(),
            Title = title,
            Description = options.Description,
            ActionLabel = options.ActionLabel,
            Action = options.Action,
            CreatedAt = DateTimeOffset.UtcNow,
            Type = options.Type,
            Duration = options.Duration,
            OnClick = options.OnClick,
            OnDismiss = options.OnDismiss,
            Payload = options.Payload,
            Dismissible = options.Dismissible,
            CloseButton = options.CloseButton,
            Icon = options.Icon,
        };

        _toasts.Insert(0, toast);
        Changed?.Invoke();
        return toast.Id;
    }

    /// <summary>Queues a toast using the pre-options call shape and returns its id.</summary>
    /// <param name="title">The heading of the toast.</param>
    /// <param name="description">Optional supporting text.</param>
    /// <param name="action">Optional action button label.</param>
    /// <param name="type">The variant of the toast.</param>
    public Guid Show(string title, string? description = null, string? action = null, ToastType type = ToastType.Default) =>
        Show(title, new ToastOptions
        {
            Description = description,
            ActionLabel = action,
            Type = type,
        });

    /// <summary>Queues a toast of <paramref name="type"/> and returns its id.</summary>
    /// <param name="title">The heading of the toast.</param>
    /// <param name="type">The variant of the toast.</param>
    /// <param name="description">Optional supporting text.</param>
    /// <param name="action">Optional action button label.</param>
    public Guid Show(string title, ToastType type, string? description = null, string? action = null) =>
        Show(title, new ToastOptions
        {
            Description = description,
            ActionLabel = action,
            Type = type,
        });

    /// <summary>Queues a success toast and returns its id.</summary>
    /// <param name="title">The heading of the toast.</param>
    /// <param name="options">Optional per-toast options; <see cref="ToastOptions.Type"/> is overridden to <see cref="ToastType.Success"/>.</param>
    public Guid Success(string title, ToastOptions? options = null) =>
        Show(title, WithType(options, ToastType.Success));

    /// <summary>Queues an informational toast and returns its id.</summary>
    /// <param name="title">The heading of the toast.</param>
    /// <param name="options">Optional per-toast options; <see cref="ToastOptions.Type"/> is overridden to <see cref="ToastType.Info"/>.</param>
    public Guid Info(string title, ToastOptions? options = null) =>
        Show(title, WithType(options, ToastType.Info));

    /// <summary>Queues a warning toast and returns its id.</summary>
    /// <param name="title">The heading of the toast.</param>
    /// <param name="options">Optional per-toast options; <see cref="ToastOptions.Type"/> is overridden to <see cref="ToastType.Warning"/>.</param>
    public Guid Warning(string title, ToastOptions? options = null) =>
        Show(title, WithType(options, ToastType.Warning));

    /// <summary>Queues an error toast and returns its id.</summary>
    /// <param name="title">The heading of the toast.</param>
    /// <param name="options">Optional per-toast options; <see cref="ToastOptions.Type"/> is overridden to <see cref="ToastType.Error"/>.</param>
    public Guid Error(string title, ToastOptions? options = null) =>
        Show(title, WithType(options, ToastType.Error));

    /// <summary>Queues a loading toast and returns its id.</summary>
    /// <param name="title">The heading of the toast.</param>
    /// <param name="options">Optional per-toast options; <see cref="ToastOptions.Type"/> is overridden to <see cref="ToastType.Loading"/>.</param>
    public Guid Loading(string title, ToastOptions? options = null) =>
        Show(title, WithType(options, ToastType.Loading));

    /// <summary>Removes a toast by id and invokes its dismiss callback.</summary>
    /// <param name="id">The id returned by <see cref="Show(string, ToastOptions?)"/>.</param>
    /// <returns><see langword="true"/> when the toast was queued; <see langword="false"/> when it was already gone.</returns>
    public bool Dismiss(Guid id)
    {
        var index = _toasts.FindIndex(toast => toast.Id == id);
        if (index < 0)
        {
            return false;
        }

        var toast = _toasts[index];
        _toasts.RemoveAt(index);
        Changed?.Invoke();
        InvokeOnDismiss(toast);
        return true;
    }

    /// <summary>Removes every queued toast and invokes each dismiss callback once.</summary>
    /// <returns>The number of removed toasts.</returns>
    public int DismissAll()
    {
        if (_toasts.Count == 0)
        {
            return 0;
        }

        var dismissed = _toasts.ToArray();
        _toasts.Clear();
        Changed?.Invoke();
        foreach (var toast in dismissed)
        {
            InvokeOnDismiss(toast);
        }

        return dismissed.Length;
    }

    /// <summary>
    /// Replaces the presentation and callbacks of a queued toast, keeping its id and creation
    /// time. The toaster restarts the countdown when the duration changed.
    /// </summary>
    /// <param name="id">The id of the toast to update.</param>
    /// <param name="options">The new options; the title cannot be changed.</param>
    /// <returns><see langword="true"/> when the toast was queued; <see langword="false"/> when it was already gone.</returns>
    public bool Update(Guid id, ToastOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var index = _toasts.FindIndex(toast => toast.Id == id);
        if (index < 0)
        {
            return false;
        }

        _toasts[index] = _toasts[index] with
        {
            Description = options.Description,
            ActionLabel = options.ActionLabel,
            Action = options.Action,
            Type = options.Type,
            Duration = options.Duration,
            OnClick = options.OnClick,
            OnDismiss = options.OnDismiss,
            Payload = options.Payload,
            Dismissible = options.Dismissible,
            CloseButton = options.CloseButton,
            Icon = options.Icon,
        };

        Changed?.Invoke();
        return true;
    }

    private static ToastOptions WithType(ToastOptions? options, ToastType type) =>
        (options ?? new ToastOptions()) with { Type = type };

    /// <summary>
    /// Runs the dismiss callback once. A callback must not break the queue or the host's
    /// countdown, so its exception is swallowed deliberately.
    /// </summary>
    /// <param name="toast">The toast that left the queue.</param>
    private static void InvokeOnDismiss(ToastMessage toast)
    {
        try
        {
            toast.OnDismiss?.Invoke(toast);
        }
        catch (Exception)
        {
            // Deliberately ignored: see the method summary.
        }
    }
}
