using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ComboboxChipsInput : ShadcnComponent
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

    /// <summary>The hint text shown while the field is empty.</summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>Disables the field.</summary>
    [Parameter] public bool Disabled { get; set; }

    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        if (Root is null)
        {
            return;
        }

        var text = args.Value?.ToString();
        if (Root.CanCreate && Root.ContainsDelimiter(text))
        {
            // A paste (or typed separator) commits the whole text at once; the clipboard itself is
            // not exposed to Blazor, so the delimiter is what turns the value into several tags.
            if (!await Root.AddPastedTextAsync(text))
            {
                await Root.SetInputValueAsync(text);
            }

            return;
        }

        await Root.SetInputValueAsync(text);
    }

    /// <summary>
    /// Adds pasted text split by <c>Combobox.Delimiters</c>. Blazor does not expose the
    /// clipboard payload, so this is the programmatic entry point for a paste operation.
    /// </summary>
    public async Task HandlePasteAsync(string? text)
    {
        if (Root is null)
        {
            return;
        }

        if (!Root.CanCreate || !await Root.AddPastedTextAsync(text))
        {
            await Root.SetInputValueAsync(text);
        }
    }

    private Task HandleFocusAsync(Microsoft.AspNetCore.Components.Web.FocusEventArgs _) =>
        Root?.OpenFromFocusAsync() ?? Task.CompletedTask;

    private Task HandleClickAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs _) =>
        Root?.OpenFromInputAsync() ?? Task.CompletedTask;

    private async Task HandleKeyDownAsync(Microsoft.AspNetCore.Components.Web.KeyboardEventArgs args)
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
                await Root.SubmitInputAsync();
                break;
            case "Backspace" when Root.CanCreate && string.IsNullOrEmpty(Root.SearchValue):
                await Root.RemoveLastValueAsync();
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
