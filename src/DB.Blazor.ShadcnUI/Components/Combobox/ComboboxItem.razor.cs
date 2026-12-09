using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ComboboxItem<TItem> : ShadcnComponent
{
    private Combobox<TItem>? _root;
    private ComboboxGroup? _group;

    [CascadingParameter] private Combobox<TItem>? Root { get; set; }

    [CascadingParameter] private ComboboxGroup? Group { get; set; }

    /// <summary>The value this option represents.</summary>
    [Parameter, EditorRequired] public TItem? Value { get; set; }

    /// <summary>The text used for filtering and for the input display; defaults to <see cref="Value"/>.</summary>
    [Parameter] public string? Text { get; set; }

    /// <summary>Disables the option.</summary>
    [Parameter] public bool Disabled { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    internal string? Label => Text ?? Root?.ToStringFunc?.Invoke(Value) ?? Value?.ToString();

    internal string? TextValue => Label;

    private bool Selected => Root?.IsSelected(Value) ?? false;

    /// <summary>True when the item matches the current query; the owning group reads it too.</summary>
    public bool Visible => Root is null || Root.Matches(this);

    private bool IsHighlighted => Root?.IsHighlighted(this) ?? false;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _root = Root;
        if (_root is not null)
        {
            _root.Changed += OnRootChanged;
            _root.Register(this);
        }

        _group = Group;
        _group?.Register(this);
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    private async Task SelectAsync()
    {
        if (Disabled || Root is null)
        {
            return;
        }

        await Root.SelectItemAsync(this);
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key is "Enter" or " ")
        {
            await SelectAsync();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_root is not null)
        {
            _root.Changed -= OnRootChanged;
            _root.Unregister(this);
        }

        _group?.Unregister(this);
        GC.SuppressFinalize(this);
    }

    private string? Classes => MergeClass(
        "cn-combobox-item relative flex w-full cursor-default items-center outline-hidden select-none " +
        "data-disabled:pointer-events-none data-disabled:opacity-50 [&_svg]:pointer-events-none [&_svg]:shrink-0");
}
