using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Small, null-safe bridge between the library's bound-value components and Blazor's
/// <see cref="EditContext"/>. A field only joins an <c>EditForm</c> when the consumer supplies an
/// expression; every member here therefore treats a missing context or expression as "not part of
/// a form" instead of throwing.
/// </summary>
/// <remarks>
/// The helpers deliberately do not render anything: a component computes
/// <see cref="AriaInvalid"/> on every render and calls <see cref="NotifyFieldChanged"/> once the
/// bound model has been updated (so validation runs against the new value, like
/// <c>InputBase</c>).
/// </remarks>
public static class EditContextBridge
{
    /// <summary>
    /// Notifies <paramref name="context"/> that the field described by <paramref name="expression"/>
    /// changed. Does nothing when either argument is <c>null</c>.
    /// </summary>
    /// <param name="context">The ambient edit context, or <c>null</c> outside a form.</param>
    /// <param name="expression">The bound-value expression, or <c>null</c> when the field is unbound.</param>
    public static void NotifyFieldChanged(EditContext? context, Expression? expression)
    {
        if (context is null || Identifier(expression) is not { } identifier)
        {
            return;
        }

        context.NotifyFieldChanged(identifier);
    }

    /// <summary>
    /// Resolves the <see cref="FieldIdentifier"/> for any lambda expression. Returns <c>null</c> for
    /// a missing or unsupported expression instead of letting <see cref="FieldIdentifier.Create{T}"/>
    /// throw.
    /// </summary>
    /// <param name="expression">A member-access lambda such as <c>() =&gt; model.Name</c>.</param>
    public static FieldIdentifier? Identifier(Expression? expression)
    {
        if (expression is null)
        {
            return null;
        }

        try
        {
            if (expression is Expression<Func<object?>> typed)
            {
                return FieldIdentifier.Create(typed);
            }

            if (expression is LambdaExpression lambda)
            {
                // FieldIdentifier.Create only accepts a generic Func<T>. Re-wrap the body as
                // Func<object?>; Create unwraps the resulting Convert node and finds the member.
                var body = Expression.Convert(lambda.Body, typeof(object));
                var boxed = Expression.Lambda<Func<object?>>(body, lambda.Parameters);
                return FieldIdentifier.Create(boxed);
            }
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            // A constant, method-call or parameterized lambda does not describe a model field.
        }

        return null;
    }

    /// <summary>
    /// True when <paramref name="context"/> currently holds at least one validation message for the
    /// field described by <paramref name="expression"/>. Null-safe: a missing context or expression
    /// is always valid.
    /// </summary>
    public static bool IsInvalid(EditContext? context, Expression? expression) =>
        context is not null &&
        Identifier(expression) is { } identifier &&
        context.GetValidationMessages(identifier).Any();

    /// <summary>
    /// The value a form control writes to <c>aria-invalid</c>: <c>"true"</c> when the field has
    /// validation messages, otherwise <c>null</c> (the attribute is omitted).
    /// </summary>
    public static string? AriaInvalid(EditContext? context, Expression? expression) =>
        IsInvalid(context, expression) ? "true" : null;
}

/// <summary>
/// Re-renders a field whenever the ambient <see cref="EditContext"/> validation state changes, so
/// <c>aria-invalid</c>/<c>data-invalid</c> reflect a message added by a validator after submission.
/// </summary>
internal sealed class EditContextValidationWatcher : IDisposable
{
    private readonly Func<Task> _invalidate;
    private EditContext? _context;

    public EditContextValidationWatcher(Func<Task> invalidate) => _invalidate = invalidate;

    /// <summary>Subscribes to <paramref name="context"/>, replacing any previous subscription.</summary>
    public void Attach(EditContext? context)
    {
        if (ReferenceEquals(_context, context))
        {
            return;
        }

        Detach();
        _context = context;
        if (_context is not null)
        {
            _context.OnValidationStateChanged += HandleValidationStateChanged;
        }
    }

    /// <summary>Unsubscribes from the current context.</summary>
    public void Detach()
    {
        if (_context is not null)
        {
            _context.OnValidationStateChanged -= HandleValidationStateChanged;
        }

        _context = null;
    }

    private void HandleValidationStateChanged(object? sender, ValidationStateChangedEventArgs args) =>
        _ = _invalidate();

    /// <inheritdoc />
    public void Dispose()
    {
        Detach();
        GC.SuppressFinalize(this);
    }
}
