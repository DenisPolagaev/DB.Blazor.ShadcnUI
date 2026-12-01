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
}
