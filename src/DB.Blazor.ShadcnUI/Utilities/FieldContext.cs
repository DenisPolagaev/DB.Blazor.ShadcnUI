using System.Globalization;
using System.Linq.Expressions;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Shared identity of one <c>Field</c> and its parts: the ids the label, the control, the description
/// and the error region reuse, the registration flags that build <c>aria-describedby</c>, and the
/// invalid/required/disabled state a control mirrors.
/// </summary>
/// <remarks>
/// <para>
/// <c>Field</c> owns one instance and cascades it, so a composition no longer hand-wires
/// <c>Id</c>/<c>For</c> between the label, the control, the description and the error. Explicit
/// <c>Id</c>/<c>For</c> parameters still win over the context.
/// </para>
/// <para>
/// Registering a description or an error asks the owning field to publish a fresh context view.
/// Blazor skips a child whose parameters are unchanged, so a mutated shared instance would leave a
/// control rendered before the description with a stale <c>aria-describedby</c>; a new view makes
/// the cascading value change and re-renders every consumer.
/// </para>
/// </remarks>
public sealed class FieldContext
{
    private readonly FieldState _state;

    /// <summary>Creates the context of one field.</summary>
    /// <param name="elementId">The id of the owning <c>Field</c>; every part id derives from it.</param>
    /// <param name="onRegistrationChanged">
    /// Invoked when a description or an error registers or unregisters, so the owner can publish a
    /// fresh view. <see langword="null"/> disables the notification.
    /// </param>
    public FieldContext(string elementId, Func<Task>? onRegistrationChanged = null)
        : this(new FieldState(elementId, onRegistrationChanged))
    {
    }

    /// <summary>Creates a view over the state shared by every part of one field.</summary>
    internal FieldContext(FieldState state) => _state = state;

    /// <summary>The state shared by the views of one field.</summary>
    internal FieldState State => _state;

    /// <summary>The id the field's control renders: <c>{field.ElementId}-control</c>.</summary>
    public string ControlId => _state.ControlId;

    /// <summary>
    /// The id the field's <c>FieldLabel</c> renders: <c>{field.ElementId}-label</c>. A focusable root
    /// that <c>for</c> cannot label (a dropzone or a canvas) points its <c>aria-labelledby</c> here.
    /// </summary>
    public string LabelId => _state.LabelId;

    /// <summary>The id of the first registered <c>FieldDescription</c>: <c>{field.ElementId}-description</c>.</summary>
    public string DescriptionId => _state.DescriptionId;

    /// <summary>The id of the first registered <c>FieldError</c> region: <c>{field.ElementId}-error</c>.</summary>
    public string ErrorId => _state.ErrorId;

    /// <summary>True while at least one <c>FieldDescription</c> is mounted.</summary>
    public bool HasDescription => _state.HasDescription;

    /// <summary>True while at least one <c>FieldError</c> with a message is mounted.</summary>
    public bool HasError => _state.HasError;

    /// <summary>
    /// True when the field is invalid. The owning <c>Field</c> keeps it in sync with its explicit
    /// <c>Invalid</c> parameter and with the validation messages of the ambient <c>EditContext</c>.
    /// </summary>
    public bool Invalid
    {
        get => _state.Invalid;
        set => _state.SetInvalid(value);
    }

    /// <summary>True when the mounted control is required.</summary>
    public bool Required
    {
        get => _state.Required;
        set => _state.Required = value;
    }

    /// <summary>True when the mounted control is disabled.</summary>
    public bool Disabled
    {
        get => _state.Disabled;
        set => _state.Disabled = value;
    }

    /// <summary>
    /// The space-joined ids of the registered descriptions and errors, in that order, or
    /// <see langword="null"/> when neither part is mounted — the value a control writes to
    /// <c>aria-describedby</c>.
    /// </summary>
    public string? DescribedBy => _state.DescribedBy;

    /// <summary>
    /// The bound model field of the owning <c>Field</c>, when it has one. <c>FieldError</c> inherits
    /// it so a composition declares <c>For</c> once, on the field.
    /// </summary>
    internal Expression<Func<object?>>? For
    {
        get => _state.For;
        set => _state.For = value;
    }

    /// <summary>
    /// Registers one mounted <c>FieldDescription</c> and returns the id it must render. The first
    /// description uses <see cref="DescriptionId"/>; additional descriptions get a numbered suffix,
    /// so a field with more than one description never emits duplicate ids.
    /// </summary>
    /// <returns>The id the description element renders.</returns>
    public string RegisterDescription() => _state.RegisterDescription();

    /// <summary>Unregisters the given description id.</summary>
    /// <param name="descriptionId">The id returned by <see cref="RegisterDescription"/>.</param>
    public void UnregisterDescription(string descriptionId) => _state.UnregisterDescription(descriptionId);

    /// <summary>Unregisters the most recently registered description.</summary>
    public void UnregisterDescription() => _state.UnregisterDescription();

    /// <summary>Records whether the mounted error region renders messages and returns its id.</summary>
    /// <param name="currentId">The id this error region registered on the previous render, or <c>null</c>.</param>
    /// <param name="hasMessages">True when the <c>FieldError</c> has at least one message.</param>
    /// <returns>The id the error region must render, or <c>null</c> when it has no messages.</returns>
    public string? RegisterError(string? currentId, bool hasMessages) => _state.RegisterError(currentId, hasMessages);

    /// <summary>Registers or clears the single error region of a field.</summary>
    /// <param name="hasMessages">True when the <c>FieldError</c> has at least one message.</param>
    public void RegisterError(bool hasMessages) => _state.RegisterError(hasMessages);

    /// <summary>Unregisters the given error id.</summary>
    /// <param name="errorId">The id returned by <see cref="RegisterError(string?, bool)"/>.</param>
    public void UnregisterError(string? errorId) => _state.UnregisterError(errorId);

    /// <summary>Unregisters every error region of the field.</summary>
    public void UnregisterError() => _state.UnregisterError();
}

/// <summary>
/// The state shared by every <see cref="FieldContext"/> view of one field. The views are replaced
/// when the state changes so the fixed cascading value cannot leave a child with stale markup.
/// </summary>
internal sealed class FieldState
{
    private readonly Func<Task>? _onChanged;
    private readonly List<string> _descriptionIds = [];
    private readonly List<string> _errorIds = [];

    public FieldState(string elementId, Func<Task>? onChanged)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(elementId);
        _onChanged = onChanged;
        ControlId = string.Concat(elementId, "-control");
        LabelId = string.Concat(elementId, "-label");
        DescriptionId = string.Concat(elementId, "-description");
        ErrorId = string.Concat(elementId, "-error");
    }

    public string ControlId { get; }

    public string LabelId { get; }

    public string DescriptionId { get; }

    public string ErrorId { get; }

    public bool Invalid { get; private set; }

    public bool Required { get; set; }

    public bool Disabled { get; set; }

    public Expression<Func<object?>>? For { get; set; }

    public bool HasDescription => _descriptionIds.Count > 0;

    public bool HasError => _errorIds.Count > 0;

    public string? DescribedBy
    {
        get
        {
            if (_descriptionIds.Count == 0 && _errorIds.Count == 0)
            {
                return null;
            }

            return string.Join(' ', _descriptionIds.Concat(_errorIds));
        }
    }

    public void SetInvalid(bool invalid)
    {
        if (Invalid == invalid)
        {
            return;
        }

        Invalid = invalid;
        Notify();
    }

    public string RegisterDescription()
    {
        var id = _descriptionIds.Count == 0
            ? DescriptionId
            : string.Concat(
                DescriptionId,
                "-",
                _descriptionIds.Count.ToString(CultureInfo.InvariantCulture));
        _descriptionIds.Add(id);
        Notify();
        return id;
    }

    public void UnregisterDescription(string descriptionId)
    {
        if (!_descriptionIds.Remove(descriptionId))
        {
            return;
        }

        Notify();
    }

    public void UnregisterDescription()
    {
        if (_descriptionIds.Count == 0)
        {
            return;
        }

        _descriptionIds.RemoveAt(_descriptionIds.Count - 1);
        Notify();
    }

    public string? RegisterError(string? currentId, bool hasMessages)
    {
        if (hasMessages)
        {
            if (currentId is null)
            {
                currentId = _errorIds.Count == 0
                    ? ErrorId
                    : string.Concat(
                        ErrorId,
                        "-",
                        _errorIds.Count.ToString(CultureInfo.InvariantCulture));
                _errorIds.Add(currentId);
                Notify();
            }

            return currentId;
        }

        if (currentId is not null)
        {
            _errorIds.Remove(currentId);
            Notify();
        }

        return null;
    }

    public void RegisterError(bool hasMessages)
    {
        if (hasMessages)
        {
            if (_errorIds.Count == 0)
            {
                _errorIds.Add(ErrorId);
                Notify();
            }

            return;
        }

        if (_errorIds.Count > 0)
        {
            _errorIds.Clear();
            Notify();
        }
    }

    public void UnregisterError(string? errorId)
    {
        if (errorId is null || !_errorIds.Remove(errorId))
        {
            return;
        }

        Notify();
    }

    public void UnregisterError()
    {
        if (_errorIds.Count == 0)
        {
            return;
        }

        _errorIds.Clear();
        Notify();
    }

    private void Notify() => _ = _onChanged?.Invoke();
}
