using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SelectItem<TItem> : ShadcnComponent
{
    private Select<TItem>? _root;

    [CascadingParameter] private Select<TItem>? Root { get; set; }

    /// <summary>The value this option represents.</summary>
    [Parameter, EditorRequired] public TItem? Value { get; set; }

    /// <summary>The text for the native option and assistive tech when the children are not plain text.</summary>
    [Parameter] public string? TextValue { get; set; }

    /// <summary>Disables the option.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>The option label.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private bool Selected => Root?.IsSelected(Value) ?? false;

    private bool IsDisabled => Disabled || (Root?.Disabled ?? false);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _root = Root;
        if (_root is not null)
        {
            _root.Changed += OnRootChanged;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet() => Root?.Register(this);

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public void Dispose()
    {
        if (_root is not null)
        {
            _root.Changed -= OnRootChanged;
        }

        Root?.Unregister(this);
        GC.SuppressFinalize(this);
    }

    private Task HandleClickAsync() => IsDisabled ? Task.CompletedTask : Root?.SelectAsync(Value) ?? Task.CompletedTask;

    private string? Classes => MergeClass("cn-select-item relative flex w-full cursor-default items-center outline-hidden select-none data-disabled:pointer-events-none data-disabled:opacity-50 [&_svg]:pointer-events-none [&_svg]:shrink-0");
}
