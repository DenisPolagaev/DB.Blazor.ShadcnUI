using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Base of the library's renderless validator components. A validator reads one model field through
/// <see cref="For"/> and writes a message into a <see cref="ValidationMessageStore"/> keyed by that
/// field, so the standard <c>ValidationMessage</c>, <see cref="FieldError"/> and
/// <c>aria-invalid</c> conventions work without a data-annotation attribute.
/// </summary>
/// <remarks>
/// <para>
/// Validation runs on <see cref="EditContext.OnFieldChanged"/> (unless
/// <see cref="ValidateOnFieldChanged"/> is <c>false</c>) and on
/// <see cref="EditContext.OnValidationRequested"/>, which is what <c>EditForm</c> raises on submit.
/// The message is cleared as soon as the value becomes valid, and on disposal.
/// </para>
/// <para>
/// The component is intentionally renderless: it contributes messages only. It never throws for a
/// missing <see cref="EditContext"/> or <see cref="For"/>, which keeps a validator harmless outside
/// an <c>EditForm</c>.
/// </para>
/// </remarks>
public abstract class ShadcnValidatorBase : ComponentBase, IDisposable
{
    private EditContext? _context;
    private ValidationMessageStore? _messages;
    private FieldIdentifier? _identifier;
    private Func<object?>? _accessor;
    private Expression<Func<object?>>? _accessorSource;
    private string? _lastMessage;
    private bool _disposed;
    private CancellationTokenSource? _validationCancellation;
    private int _validationSequence;

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter]
    public EditContext? EditContext { get; set; }

    /// <summary>The model field to validate, for example <c>() =&gt; model.Email</c>.</summary>
    [Parameter]
    [EditorRequired]
    public Expression<Func<object?>>? For { get; set; }

    /// <summary>
    /// The message shown while the field is invalid. When empty, the validator's localised default
    /// (<see cref="DefaultMessage"/>) is used.
    /// </summary>
    [Parameter]
    public string? Message { get; set; }

    /// <summary>
    /// When <c>true</c> (the default) the field is validated as soon as it changes. When <c>false</c>
    /// the validator only runs on <c>EditForm</c> submission.
    /// </summary>
    [Parameter]
    public bool ValidateOnFieldChanged { get; set; } = true;

    /// <summary>The fallback message for an invalid value; <c>Invalid value</c> by default.</summary>
    protected virtual string DefaultMessage => ShadcnLocalizer.Get("InvalidValue");

    /// <summary>The effective message: <see cref="Message"/> when set, otherwise <see cref="DefaultMessage"/>.</summary>
    protected string EffectiveMessage =>
        string.IsNullOrWhiteSpace(Message) ? DefaultMessage : Message;

    /// <summary>True while the field currently has validation messages from any source.</summary>
    public bool IsFieldInvalid =>
        _context is not null &&
        _identifier is { } identifier &&
        _context.GetValidationMessages(identifier).Any();

    /// <summary>
    /// Validates a value. Returns <c>null</c> when the value is valid, otherwise the message to
    /// store.
    /// </summary>
    protected abstract string? ValidateValue(object? value);

    /// <summary>
    /// Asynchronous validation hook. The default bridges to <see cref="ValidateValue"/>;
    /// asynchronous validators override it and return <see cref="HasAsyncValidation"/> as
    /// <see langword="true"/>.
    /// </summary>
    /// <param name="value">The model value read through <see cref="For"/>.</param>
    /// <param name="cancellationToken">Cancelled when the field changes again or the validator is disposed.</param>
    /// <returns><see langword="null"/> when valid, otherwise the message to store.</returns>
    protected virtual ValueTask<string?> ValidateValueAsync(object? value, CancellationToken cancellationToken) =>
        new(ValidateValue(value));

    /// <summary>True when the validator performs asynchronous work and must run through the cancellable pipeline.</summary>
    protected virtual bool HasAsyncValidation => false;

    /// <summary>Delay in milliseconds before validation runs; zero validates immediately.</summary>
    protected virtual int ValidateDebounceMilliseconds => 0;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (EditContext is null || For is null)
        {
            Detach();
            return;
        }

        if (EditContextBridge.Identifier(For) is not { } identifier)
        {
            Detach();
            return;
        }

        if (!ReferenceEquals(EditContext, _context))
        {
            Detach();
            _context = EditContext;
            _messages = new ValidationMessageStore(EditContext);
            EditContext.OnFieldChanged += HandleFieldChanged;
            EditContext.OnValidationRequested += HandleValidationRequested;
        }

        if (_identifier is not { } current || !current.Equals(identifier))
        {
            if (_messages is not null && _identifier is { } previous)
            {
                _messages.Clear(previous);
            }

            _identifier = identifier;
            _lastMessage = null;
        }

        if (!ReferenceEquals(_accessorSource, For))
        {
            CancelPendingValidation();
            _accessorSource = For;
            _accessor = For.Compile();
        }
    }

    private void HandleFieldChanged(object? sender, FieldChangedEventArgs args)
    {
        if (ValidateOnFieldChanged &&
            _identifier is { } identifier &&
            args.FieldIdentifier.Equals(identifier))
        {
            ValidateCurrent();
        }
    }

    private void HandleValidationRequested(object? sender, ValidationRequestedEventArgs args) =>
        ValidateCurrent();

    private void ValidateCurrent()
    {
        if (_context is null || _messages is null || _identifier is not { } identifier || _accessor is null)
        {
            return;
        }

        var debounce = Math.Max(0, ValidateDebounceMilliseconds);
        if (!HasAsyncValidation && debounce == 0)
        {
            ApplyMessage(ValidateValue(_accessor()));
            return;
        }

        CancelPendingValidation();
        var cancellation = new CancellationTokenSource();
        _validationCancellation = cancellation;
        var sequence = ++_validationSequence;
        _ = RunValidationAsync(sequence, debounce, cancellation.Token);
    }

    private async Task RunValidationAsync(int sequence, int debounce, CancellationToken cancellationToken)
    {
        try
        {
            if (debounce > 0)
            {
                await Task.Delay(debounce, cancellationToken).ConfigureAwait(false);
            }

            if (cancellationToken.IsCancellationRequested || _disposed)
            {
                return;
            }

            var accessor = _accessor;
            if (accessor is null)
            {
                return;
            }

            var message = await ValidateValueAsync(accessor(), cancellationToken).ConfigureAwait(false);
            if (cancellationToken.IsCancellationRequested || _disposed || sequence != _validationSequence)
            {
                return;
            }

            await InvokeAsync(() =>
            {
                if (!cancellationToken.IsCancellationRequested && !_disposed && sequence == _validationSequence)
                {
                    ApplyMessage(message);
                }
            });
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void ApplyMessage(string? message)
    {
        if (_context is null || _messages is null || _identifier is not { } identifier)
        {
            return;
        }

        if (string.Equals(message, _lastMessage, StringComparison.Ordinal))
        {
            return;
        }

        _lastMessage = message;
        _messages.Clear(identifier);
        if (message is not null)
        {
            _messages.Add(identifier, message);
        }

        _context.NotifyValidationStateChanged();
    }

    private void CancelPendingValidation()
    {
        _validationSequence++;
        _validationCancellation?.Cancel();
        _validationCancellation?.Dispose();
        _validationCancellation = null;
    }

    private void Detach()
    {
        CancelPendingValidation();
        if (_context is not null)
        {
            _context.OnFieldChanged -= HandleFieldChanged;
            _context.OnValidationRequested -= HandleValidationRequested;
            if (_messages is not null && _identifier is { } identifier)
            {
                _messages.Clear(identifier);
            }
        }

        _context = null;
        _messages = null;
        _identifier = null;
        _accessor = null;
        _accessorSource = null;
        _lastMessage = null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CancelPendingValidation();
        Detach();
        GC.SuppressFinalize(this);
    }
}
