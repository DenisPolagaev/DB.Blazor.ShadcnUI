using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class FieldDescription : ShadcnPart
{
    private string? _descriptionId;

    /// <summary>The enclosing field, or <c>null</c> when the description is used standalone.</summary>
    [CascadingParameter] private FieldContext? Field { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized() => _descriptionId = Field?.RegisterDescription();

    private string? Classes => MergeClass(Cx("cn-field-description leading-normal font-normal group-has-data-horizontal/field:text-balance", "last:mt-0 nth-last-2:-mt-1", "[&>a]:underline [&>a]:underline-offset-4 [&>a:hover]:text-primary"));

    /// <inheritdoc />
    public void Dispose()
    {
        if (_descriptionId is not null)
        {
            Field?.UnregisterDescription(_descriptionId);
        }

        GC.SuppressFinalize(this);
    }
}
