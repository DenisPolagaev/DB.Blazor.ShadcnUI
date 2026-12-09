using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ContextMenuCheckboxItem : ShadcnComponent
{
    private ContextMenu? _root;

    [CascadingParameter] private ContextMenu? Root { get; set; }

    /// <summary>Checked state (<c>@bind-Checked</c>).</summary>
    [Parameter] public bool Checked { get; set; }

    /// <summary>Checked change callback.</summary>
    [Parameter] public EventCallback<bool> CheckedChanged { get; set; }

    /// <summary>Disables the item.</summary>
    [Parameter] public bool Disabled { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized() => _root = Root;

    private async Task HandleClickAsync()
    {
        if (Disabled)
        {
            return;
        }

        Checked = !Checked;
        await CheckedChanged.InvokeAsync(Checked);
        // Radix keeps the menu open for a checkbox item: several options can be toggled in one
        // visit. Only Item/RadioItem close the menu.
    }

    private Task HandleKeyDownAsync(KeyboardEventArgs args) =>
        args.Key is "Enter" or " " ? HandleClickAsync() : Task.CompletedTask;

    private string? Classes => MergeClass("cn-context-menu-checkbox-item relative flex cursor-default items-center outline-hidden select-none data-disabled:pointer-events-none data-disabled:opacity-50 [&_svg]:pointer-events-none [&_svg]:shrink-0");
}
