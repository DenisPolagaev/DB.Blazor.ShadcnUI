using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

public partial class FieldError : ShadcnPart
{
    private readonly EditContextValidationWatcher _validationWatcher;
    private IReadOnlyList<string> _messages = Array.Empty<string>();
    private string? _errorId;

    /// <summary>Creates the error region and its validation-state watcher.</summary>
    public FieldError()
    {
        _validationWatcher = new EditContextValidationWatcher(RefreshAsync);
    }

    /// <summary>Error messages, de-duplicated like the React <c>errors</c> prop.</summary>
    [Parameter] public IReadOnlyList<string?>? Errors { get; set; }

    /// <summary>
    /// The model field whose <see cref="EditContext"/> messages are rendered, for example
    /// <c>() =&gt; model.Email</c>. Combined with <see cref="Errors"/> when both are set; when
    /// omitted the enclosing <c>Field</c> supplies its own <c>For</c>.
    /// </summary>
    [Parameter] public Expression<Func<object?>>? For { get; set; }

    /// <summary>The ambient form context; <c>null</c> outside an <c>EditForm</c>.</summary>
    [CascadingParameter] private EditContext? CurrentEditContext { get; set; }

    /// <summary>The enclosing field, or <c>null</c> when the error is used standalone.</summary>
    [CascadingParameter] private FieldContext? Field { get; set; }

    /// <summary>An explicit <see cref="For"/> wins over the one the enclosing field declares.</summary>
    private Expression<Func<object?>>? EffectiveFor => For ?? Field?.For;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);
        UpdateMessages();
    }

    /// <summary>Recomputes the messages a validation change affects, then re-renders.</summary>
    private async Task RefreshAsync()
    {
        UpdateMessages();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Recomputes the messages once per parameter set or validation change and reports the error state.</summary>
    private void UpdateMessages()
    {
        _messages = ComputeMessages();
        _errorId = Field?.RegisterError(_errorId, _messages.Count > 0);
    }

    private IReadOnlyList<string> ComputeMessages()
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

        if (EffectiveFor is not null &&
            CurrentEditContext is not null &&
            EditContextBridge.Identifier(EffectiveFor) is { } identifier)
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

    private string? Classes => MergeClass("cn-field-error font-normal");

    /// <inheritdoc />
    public void Dispose()
    {
        Field?.UnregisterError(_errorId);
        _validationWatcher.Dispose();
        GC.SuppressFinalize(this);
    }
}
