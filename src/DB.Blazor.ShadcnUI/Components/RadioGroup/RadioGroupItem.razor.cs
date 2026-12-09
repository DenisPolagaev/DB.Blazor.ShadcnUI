using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class RadioGroupItem<TItem> : ShadcnComponent
{
    private RadioGroup<TItem>? _group;
    private ElementReference _element;

    [CascadingParameter] private RadioGroup<TItem>? Group { get; set; }

    /// <summary>The value this item represents.</summary>
    [Parameter] public TItem? Value { get; set; }

    /// <summary>Disables this item.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>True when this item can be selected.</summary>
    internal bool IsEnabled => !Disabled && Group is not { Disabled: true };

    /// <summary>True when this item is the selected one.</summary>
    internal bool IsSelected => Group is not null && Group.IsSelected(Value);

    private bool IsChecked => IsSelected;

    protected override void OnInitialized()
    {
        _group = Group;
        if (_group is not null)
        {
            _group.Changed += OnGroupChanged;
            _group.Register(this);
        }
    }

    private void OnGroupChanged() => _ = InvokeAsync(StateHasChanged);

    /// <summary>Selects this item and moves focus to it (arrow-key navigation).</summary>
    internal async Task ActivateAsync()
    {
        await SelectAsync();
        await _element.FocusAsync();
    }

    private async Task SelectAsync()
    {
        if (!IsEnabled || Group is null)
        {
            return;
        }

        await Group.SelectAsync(Value);
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Group is null || !IsEnabled)
        {
            return;
        }

        switch (args.Key)
        {
            case "ArrowRight" or "ArrowDown":
                await Group.MoveAsync(this, 1);
                break;
            case "ArrowLeft" or "ArrowUp":
                await Group.MoveAsync(this, -1);
                break;
            case "Home":
                await Group.MoveToEdgeAsync(last: false);
                break;
            case "End":
                await Group.MoveToEdgeAsync(last: true);
                break;
        }
    }

    public void Dispose()
    {
        if (_group is not null)
        {
            _group.Changed -= OnGroupChanged;
            _group.Unregister(this);
        }

        GC.SuppressFinalize(this);
    }

    private string? Classes => MergeClass("cn-radio-group-item group/radio-group-item peer relative aspect-square shrink-0 border outline-none after:absolute after:-inset-x-3 after:-inset-y-2 disabled:cursor-not-allowed disabled:opacity-50");
}
