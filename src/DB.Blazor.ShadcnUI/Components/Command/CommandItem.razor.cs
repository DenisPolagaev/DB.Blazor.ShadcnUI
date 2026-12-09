using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CommandItem : ShadcnComponent
{
    [CascadingParameter] private CommandStack? Stack { get; set; }
    [CascadingParameter] private CommandPage.CommandPageState? PageState { get; set; }

    /// <summary>The value used for filtering and selection; falls back to the item's text.</summary>
    [Parameter] public string? Value { get; set; }

    /// <summary>Extra search terms, space separated (cmdk's <c>keywords</c>).</summary>
    [Parameter] public string? Keywords { get; set; }

    /// <summary>Disables the item.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Marks the item as the chosen one (the trailing check indicator).</summary>
    [Parameter] public bool Checked { get; set; }

    /// <summary>Runs when the item is chosen.</summary>
    [Parameter] public EventCallback OnSelect { get; set; }

    /// <summary>
    /// Pushes this page onto the enclosing <see cref="CommandStack"/> when the item is chosen
    /// (diceui's <c>CommandStackItem page</c>). Ignored outside a stack.
    /// </summary>
    [Parameter] public string? ToPage { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private async Task HandleClickAsync()
    {
        if (Disabled)
        {
            return;
        }

        await OnSelect.InvokeAsync();
        if (!string.IsNullOrEmpty(ToPage) && Stack is not null)
        {
            await Stack.NavigateAsync(ToPage);
        }
    }

    private string? Classes => MergeClass("cn-command-item group/command-item data-[disabled=true]:pointer-events-none data-[disabled=true]:opacity-50 [&_svg]:pointer-events-none [&_svg]:shrink-0");
}
