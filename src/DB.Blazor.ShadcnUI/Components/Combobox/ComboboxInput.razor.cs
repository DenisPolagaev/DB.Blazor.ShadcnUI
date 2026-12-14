using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ComboboxInput : ShadcnPart
{
    private IComboboxContext? _root;

    [CascadingParameter] private IComboboxContext? Root { get; set; }

    protected override void OnInitialized()
    {
        _root = Root;
        if (_root is not null)
        {
            _root.Changed += OnRootChanged;
        }
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    public void Dispose()
    {
        if (_root is not null)
        {
            _root.Changed -= OnRootChanged;
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>Shows the chevron trigger inside the field.</summary>
    [Parameter] public bool ShowTrigger { get; set; } = true;

    /// <summary>Shows the clear button when there is a query or a selection.</summary>
    [Parameter] public bool ShowClear { get; set; }

    /// <summary>Placeholder of the search input.</summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>Native <c>name</c> of the search input.</summary>
    [Parameter] public string? Name { get; set; }

    /// <summary>
    /// The id of the search input; the default shell passes the root's control id — an explicit
    /// combobox <c>Id</c> or the enclosing <c>Field</c>'s control id — so a <c>FieldLabel For</c>
    /// needs no explicit value.
    /// </summary>
    [Parameter] public string? Id { get; set; }

    /// <summary>Marks the input and the native form value required.</summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>Accessible name of the search input.</summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>Disables the input independently of the root.</summary>
    [Parameter] public bool Disabled { get; set; }

    private Task HandleInputAsync(string? value) => Root?.SetInputValueAsync(value) ?? Task.CompletedTask;

    private Task HandleFocusAsync(Microsoft.AspNetCore.Components.Web.FocusEventArgs _) =>
        Root?.OpenFromFocusAsync() ?? Task.CompletedTask;

    private Task HandleClickAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs _) =>
        Root?.OpenFromInputAsync() ?? Task.CompletedTask;

    private async Task ToggleAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs _)
    {
        if (Root is null)
        {
            return;
        }

        await Root.ToggleAsync();
        Root.NotifyChanged();
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (Root is null)
        {
            return;
        }

        switch (args.Key)
        {
            case "ArrowDown" when !Root.IsOpen:
            case "ArrowUp" when !Root.IsOpen:
                await Root.OpenFromInputAsync(highlightFirst: true);
                break;
            case "ArrowDown":
                await Root.MoveHighlightAsync(1);
                break;
            case "ArrowUp":
                await Root.MoveHighlightAsync(-1);
                break;
            case "Enter":
                await Root.SelectHighlightedAsync();
                break;
            case "Home":
                await Root.MoveHighlightToEdgeAsync(last: false);
                break;
            case "End":
                await Root.MoveHighlightToEdgeAsync(last: true);
                break;
            case "Escape" or "Tab":
                await Root.DismissAsync();
                break;
        }
    }
}
