using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One page of a <see cref="CommandStack"/>: a group of items shown only while its
/// <see cref="Value"/> is the stack's active page.
/// </summary>
/// <remarks>
/// Inactive pages stay mounted but carry <c>hidden</c> and <c>aria-hidden="true"</c>, matching the
/// primitives that keep every page in the render tree and hide the rest. The title and the back
/// button are rendered into the page header; the button appears only when the stack is nested.
/// </remarks>
public partial class CommandPage : ShadcnComponent
{
    private CommandPageState _state = new(false);

    [CascadingParameter]
    private CommandStack? Stack { get; set; }

    /// <summary>The page id, matched against <see cref="CommandStack.ActivePage"/> and used by
    /// <see cref="CommandItem.ToPage"/>.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>The page heading and its breadcrumb label.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>The accessible name of the back button.</summary>
    [Parameter]
    public string BackLabel { get; set; } = ShadcnLocalizer.Get("Back");

    /// <summary>The page's groups and items.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private bool Active => Stack?.IsActive(Value) ?? false;

    private bool HasHeader => Stack?.CanGoBack == true || !string.IsNullOrWhiteSpace(Title);

    private string? Classes => MergeClass("block w-full");

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        Stack?.RegisterPage(Value, Title);

        if (_state.IsActive != Active)
        {
            _state = new CommandPageState(Active);
        }
    }

    private async Task HandleBackAsync()
    {
        if (Stack is not null)
        {
            await Stack.BackAsync();
        }
    }

    /// <summary>
    /// Cascaded to the page's items so each one can mirror the page's <c>aria-hidden</c>, not only
    /// its hidden ancestor.
    /// </summary>
    public sealed class CommandPageState
    {
        /// <summary>Creates the state for a page.</summary>
        /// <param name="isActive">Whether the page is currently shown.</param>
        public CommandPageState(bool isActive) => IsActive = isActive;

        /// <summary>True while the page is the stack's active page.</summary>
        public bool IsActive { get; }
    }
}
