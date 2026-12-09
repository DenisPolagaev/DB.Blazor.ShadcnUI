using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NativeSelectOption : ShadcnPart
{
    private NativeSelect? _root;

    [CascadingParameter] private NativeSelect? Root { get; set; }

    /// <summary>The option value.</summary>
    [Parameter] public string? Value { get; set; }

    /// <summary>Explicitly selects the option (normally the parent <c>NativeSelect.Value</c> decides).</summary>
    [Parameter] public bool Selected { get; set; }

    /// <summary>Disables the option.</summary>
    [Parameter] public bool Disabled { get; set; }

    protected override void OnInitialized()
    {
        _root = Root;
        if (_root is not null)
        {
            _root.Changed += OnRootChanged;
        }
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public void Dispose()
    {
        if (_root is not null)
        {
            _root.Changed -= OnRootChanged;
        }

        GC.SuppressFinalize(this);
    }

    private string? Classes => MergeClass("bg-[Canvas] text-[CanvasText]");
}
