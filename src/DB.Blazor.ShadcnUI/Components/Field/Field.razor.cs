using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Field : ShadcnPart, IDisposable
{
    private readonly EditContextValidationWatcher _validationWatcher;
    private FieldState _state = default!;
    private FieldContext _context = default!;
    private bool _disposed;

    /// <summary>Creates the field and its validation-state watcher.</summary>
    public Field()
    {
        _validationWatcher = new EditContextValidationWatcher(RefreshAsync);
    }

    /// <summary>Layout direction, <c>vertical</c> by default.</summary>
    [Parameter] public FieldOrientation Orientation { get; set; } = FieldOrientation.Vertical;

    /// <summary>
    /// The model field this row edits, for example <c>() =&gt; model.Email</c>. When the ambient
    /// <c>EditForm</c> has validation messages for it the field becomes invalid, and a
    /// <c>FieldError</c> without its own <see cref="FieldError.For"/> renders those messages.
    /// </summary>
    [Parameter] public Expression<Func<object?>>? For { get; set; }

    /// <summary>
    /// Forces the invalid state (and the <c>aria-invalid</c>/<c>data-invalid</c> the control
    /// renders). <c>true</c> wins over the messages the ambient <c>EditContext</c> reports.
    /// </summary>
    [Parameter] public bool Invalid { get; set; }

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter] private EditContext? CurrentEditContext { get; set; }

    /// <inheritdoc />
    protected override string SlotName => "field";

    /// <summary>The context the field cascades to its label, control, description and error.</summary>
    private FieldContext Context => _context;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _state = new FieldState(ElementId, InvalidateAsync);
        _context = new FieldContext(_state);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);
        _state.For = For;
        _state.SetInvalid(ComputeInvalid());
    }

    /// <summary>True when the explicit parameter or the ambient validation messages mark the field invalid.</summary>
    private bool ComputeInvalid() => Invalid || EditContextBridge.IsInvalid(CurrentEditContext, For);

    /// <summary>Re-derives the invalid state before the re-render a validation change asks for.</summary>
    private async Task RefreshAsync()
    {
        if (_disposed)
        {
            return;
        }

        _state.SetInvalid(ComputeInvalid());
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Publishes a fresh context view after a part registered, unregistered or the invalid state
    /// changed. A new reference is what makes the cascading value reach a control whose parameters
    /// did not change.
    /// </summary>
    private Task InvalidateAsync()
    {
        if (_disposed)
        {
            return Task.CompletedTask;
        }

        _context = new FieldContext(_state);
        return InvokeAsync(StateHasChanged);
    }

    private string? Classes => MergeClass(FieldVariants.Get(Orientation));

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        _validationWatcher.Dispose();
        GC.SuppressFinalize(this);
    }
}
