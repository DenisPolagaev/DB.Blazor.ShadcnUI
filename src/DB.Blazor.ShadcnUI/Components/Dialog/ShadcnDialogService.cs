using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The dialog queue behind <see cref="DialogHost"/>. Register it scoped with
/// <c>AddShadcnDialogs()</c> and open dialogs from anywhere with <see cref="ShowAsync{TDialog,TResult}"/>
/// or <see cref="ConfirmAsync"/>.
/// </summary>
/// <remarks>
/// The service is deliberately small and imperative, like <see cref="ToastService"/>: it keeps a
/// list of requests, raises <see cref="Changed"/> and lets the host do the rendering. Several
/// dialogs can be open at once — each request gets its own <see cref="ResponsiveDialog"/>.
/// </remarks>
public sealed class ShadcnDialogService : IShadcnDialogService
{
    /// <summary>The parameter name the typed handle is passed under.</summary>
    internal const string DialogParameterName = "Dialog";

    private readonly List<DialogRequest> _requests = [];

    /// <summary>Raised when a request is added or removed.</summary>
    public event Action? Changed;

    /// <summary>The open requests, oldest first.</summary>
    public IReadOnlyList<DialogRequest> Requests => _requests;

    /// <inheritdoc />
    public async Task<TResult?> ShowAsync<TDialog, TResult>(
        IDictionary<string, object?>? parameters = null,
        DialogOptions? options = null)
        where TDialog : IComponent
    {
        var dialog = new DialogInstance<TResult>();
        var resolved = options ?? new DialogOptions();
        dialog.Options = resolved;
        var values = parameters is null
            ? new Dictionary<string, object?>(StringComparer.Ordinal)
            : new Dictionary<string, object?>(parameters, StringComparer.Ordinal);

        if (values.ContainsKey(DialogParameterName))
        {
            throw new ArgumentException(
                $"The '{DialogParameterName}' parameter is reserved: the service passes the typed dialog handle.",
                nameof(parameters));
        }

        values[DialogParameterName] = dialog;

        Add(new DialogRequest
        {
            ComponentType = typeof(TDialog),
            Parameters = values,
            Dialog = dialog,
            Options = resolved,
        });

        return await dialog.GetResultAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<bool> ConfirmAsync(
        string title,
        string? description = null,
        string? confirmText = null,
        string? cancelText = null,
        ButtonVariant? confirmVariant = null,
        DialogOptions? options = null)
    {
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["ConfirmText"] = confirmText ?? ShadcnLocalizer.Get("OK"),
            ["CancelText"] = cancelText ?? ShadcnLocalizer.Get("Cancel"),
            ["ConfirmVariant"] = confirmVariant ?? ButtonVariant.Default,
        };

        var resolved = (options ?? new DialogOptions()) with
        {
            Title = title,
            Description = description,
        };

        return ShowAsync<ConfirmDialog, bool>(parameters, resolved);
    }

    /// <inheritdoc />
    public async Task AlertAsync(
        string title,
        string? description = null,
        string? okText = null,
        DialogOptions? options = null)
    {
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["ShowCancel"] = false,
            ["ConfirmText"] = okText ?? ShadcnLocalizer.Get("OK"),
        };

        var resolved = (options ?? new DialogOptions()) with
        {
            Title = title,
            Description = description,
        };

        // The boolean result is irrelevant to an acknowledgement: dismissal and the OK button both
        // complete the caller.
        await ShowAsync<ConfirmDialog, bool>(parameters, resolved).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<string?> PromptAsync(
        string title,
        string? label = null,
        string? defaultValue = null,
        Func<string, string?>? validate = null,
        DialogOptions? options = null)
    {
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["Label"] = label,
            ["DefaultValue"] = defaultValue,
            ["Validate"] = validate,
            ["ConfirmText"] = ShadcnLocalizer.Get("OK"),
            ["CancelText"] = ShadcnLocalizer.Get("Cancel"),
        };

        var resolved = (options ?? new DialogOptions()) with { Title = title };
        return ShowAsync<PromptDialog, string>(parameters, resolved);
    }

    /// <inheritdoc />
    public Task<TResult?> OpenSideAsync<TDialog, TResult>(
        DialogSide side,
        IDictionary<string, object?>? parameters = null,
        DialogOptions? options = null)
        where TDialog : IComponent
    {
        var resolved = (options ?? new DialogOptions()) with { Side = side };
        return ShowAsync<TDialog, TResult>(parameters, resolved);
    }

    /// <inheritdoc />
    public void Refresh() => Notify();

    /// <inheritdoc />
    public Task RefreshAsync()
    {
        Notify();
        return Task.CompletedTask;
    }

    /// <summary>Queues a request and notifies the host.</summary>
    /// <param name="request">The request to render.</param>
    internal void Add(DialogRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _requests.Add(request);
        Notify();
    }

    /// <summary>Removes a settled request and notifies the host.</summary>
    /// <param name="request">The request to remove.</param>
    internal void Remove(DialogRequest request)
    {
        if (_requests.Remove(request))
        {
            Notify();
        }
    }

    /// <summary>Raises <see cref="Changed"/>.</summary>
    internal void Notify() => Changed?.Invoke();
}
