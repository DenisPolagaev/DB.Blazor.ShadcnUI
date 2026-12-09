using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

public partial class FieldError : ShadcnComponent
{
    private readonly EditContextValidationWatcher _validationWatcher;

    /// <summary>Creates the error region and its validation-state watcher.</summary>
    public FieldError()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

    /// <summary>Explicit content; when set it wins over <see cref="Errors"/> and <see cref="For"/> (shadcn's <c>children</c>).</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Error messages, de-duplicated like the React <c>errors</c> prop.</summary>
    [Parameter] public IReadOnlyList<string?>? Errors { get; set; }

    /// <summary>
    /// The model field whose <see cref="EditContext"/> messages are rendered, for example
    /// <c>() =&gt; model.Email</c>. Combined with <see cref="Errors"/> when both are set.
    /// </summary>
    [Parameter] public Expression<Func<object?>>? For { get; set; }

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter] private EditContext? CurrentEditContext { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet() => _validationWatcher.Attach(CurrentEditContext);

    private IReadOnlyList<string> Messages
    {
        get
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<string>();

            if (Errors is not null)
            {
                foreach (var error in Errors)
                {
                    Add(error);
                }
            }

            if (For is not null &&
                CurrentEditContext is not null &&
                EditContextBridge.Identifier(For) is { } identifier)
            {
                foreach (var error in CurrentEditContext.GetValidationMessages(identifier))
                {
                    Add(error);
                }
            }

            return result;

            void Add(string? error)
            {
                if (!string.IsNullOrWhiteSpace(error) && seen.Add(error))
                {
                    result.Add(error);
                }
            }
        }
    }

    private string? Classes => MergeClass("cn-field-error font-normal");

    /// <inheritdoc />
    public void Dispose()
    {
        _validationWatcher.Dispose();
        GC.SuppressFinalize(this);
    }
}
