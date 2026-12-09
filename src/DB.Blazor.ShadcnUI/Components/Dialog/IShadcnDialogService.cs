using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Opens dialogs with a result, the Blazor equivalent of MudBlazor's <c>IDialogService</c>:
/// <c>await Dialogs.ShowAsync&lt;EditCustomerDialog, Customer&gt;(...)</c> and
/// <c>await Dialogs.ConfirmAsync(...)</c>.
/// </summary>
/// <remarks>
/// Register it with <c>AddShadcnDialogs()</c> and render <see cref="DialogHost"/> once in the layout
/// (next to <c>Toaster</c>). The service only queues requests: the host renders each one as a
/// <see cref="ResponsiveDialog"/> — the desktop Dialog or the mobile Drawer.
/// </remarks>
public interface IShadcnDialogService
{
    /// <summary>
    /// Opens <typeparamref name="TDialog"/> and returns the value it closes with, or <c>null</c>
    /// when the panel is dismissed (Escape, overlay click, close button, <see cref="DialogInstance.Cancel"/>).
    /// </summary>
    /// <typeparam name="TDialog">The dialog component; it must accept a <c>Dialog</c> parameter.</typeparam>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <param name="parameters">
    /// Component parameters by name. The typed <c>Dialog</c> handle is added automatically; passing
    /// one yourself is an <see cref="ArgumentException"/>.
    /// </param>
    /// <param name="options">
    /// Header, size/style, side, breakpoint, drag/resize, focus and close flags; the same object is
    /// exposed to the dialog component through <see cref="DialogInstance.Options"/>.
    /// </param>
    Task<TResult?> ShowAsync<TDialog, TResult>(
        IDictionary<string, object?>? parameters = null,
        DialogOptions? options = null)
        where TDialog : IComponent;

    /// <summary>
    /// Shows a confirmation dialog and returns <c>true</c> when the confirm button is pressed,
    /// <c>false</c> when it is cancelled or dismissed.
    /// </summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="description">Optional supporting text under the title.</param>
    /// <param name="confirmText">Label of the confirm button, <c>OK</c> by default.</param>
    /// <param name="cancelText">Label of the cancel button, <c>Cancel</c> by default.</param>
    /// <param name="confirmVariant">Visual variant of the confirm button, <see cref="ButtonVariant.Default"/> by default.</param>
    /// <param name="options">Optional breakpoint, size, side and close flags; the title and description are taken from the arguments.</param>
    Task<bool> ConfirmAsync(
        string title,
        string? description = null,
        string? confirmText = null,
        string? cancelText = null,
        ButtonVariant? confirmVariant = null,
        DialogOptions? options = null);

    /// <summary>
    /// Shows a one-button acknowledgement dialog and completes when the button is pressed or the
    /// panel is dismissed (Escape, overlay click, close button).
    /// </summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="description">Optional supporting text under the title.</param>
    /// <param name="okText">Label of the acknowledgement button, <c>OK</c> by default.</param>
    /// <param name="options">Optional breakpoint, size, side and close flags; the title and description are taken from the arguments.</param>
    Task AlertAsync(
        string title,
        string? description = null,
        string? okText = null,
        DialogOptions? options = null);

    /// <summary>
    /// Shows a single-field prompt and returns the entered text, or <see langword="null"/> when the
    /// prompt is cancelled or dismissed. An empty string is a valid result and is not a cancellation.
    /// </summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="label">Optional label above the input.</param>
    /// <param name="defaultValue">Initial input value.</param>
    /// <param name="validate">
    /// Optional validator: receives the current text and returns an error message, or
    /// <see langword="null"/> when the value is accepted. A rejected value keeps the prompt open.
    /// </param>
    /// <param name="options">Optional breakpoint, size, side and close flags; the title is taken from the argument.</param>
    Task<string?> PromptAsync(
        string title,
        string? label = null,
        string? defaultValue = null,
        Func<string, string?>? validate = null,
        DialogOptions? options = null);

    /// <summary>
    /// Same as <see cref="ShowAsync{TDialog,TResult}"/> but docks the panel to <paramref name="side"/>
    /// (a sheet-like layout) instead of leaving <see cref="DialogOptions.Side"/> at its value.
    /// </summary>
    /// <typeparam name="TDialog">The dialog component; it must accept a <c>Dialog</c> parameter.</typeparam>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <param name="side">The edge the panel is docked to; <see cref="DialogSide.Center"/> keeps the centered dialog.</param>
    /// <param name="parameters">Component parameters by name; the typed <c>Dialog</c> handle is added automatically.</param>
    /// <param name="options">Header, size/style, breakpoint, focus and close flags; <see cref="DialogOptions.Side"/> is replaced by <paramref name="side"/>.</param>
    Task<TResult?> OpenSideAsync<TDialog, TResult>(
        DialogSide side,
        IDictionary<string, object?>? parameters = null,
        DialogOptions? options = null)
        where TDialog : IComponent;

    /// <summary>Re-renders every <see cref="DialogHost"/> in the current scope.</summary>
    /// <remarks>Useful after a consumer mutated a dialog's state outside the service (for example a custom result object) and wants the host to refresh.</remarks>
    void Refresh();

    /// <summary>Asynchronous form of <see cref="Refresh"/>.</summary>
    Task RefreshAsync();
}
