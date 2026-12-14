using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class TabsList : ShadcnPart
{
    [CascadingParameter] private ITabsContext? Owner { get; set; }

    /// <summary>List style, <c>default</c> or <c>line</c>.</summary>
    [Parameter] public TabsListVariant Variant { get; set; } = TabsListVariant.Default;

    private DropdownMenu? _moreMenu;

    protected override void OnInitialized()
    {
        if (Owner is not null)
        {
            Owner.StateChanged += HandleOwnerChanged;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Owner is not null)
        {
            Owner.StateChanged -= HandleOwnerChanged;
        }
    }

    private void HandleOwnerChanged() => StateHasChanged();

    private string? OrientationValue => Owner?.Orientation.ToDataValue();

    private static string MoreLabel => ShadcnLocalizer.Get("More");

    private string? Classes => MergeClass(TabsListVariants.Get(Variant));

    /// <summary>
    /// The wrapper that keeps the overflow menu outside the tablist. Without overflow it is
    /// <c>display: contents</c>, so the tablist stays the only layout box; with overflow it becomes
    /// the flex row that holds the tablist and the menu button.
    /// </summary>
    private string ShellClasses => Owner is { HasOverflow: true }
        ? "relative flex min-w-0 items-center gap-1"
        : "contents";

    private static string? MoreItemClasses(TabsOverflowItem item) =>
        Cn.Join(
            "cn-tabs-more-item relative flex cursor-default items-center gap-2 rounded-sm px-2 py-1.5 text-sm outline-hidden select-none",
            item.Active ? "bg-accent text-accent-foreground" : null,
            item.Disabled ? "pointer-events-none opacity-50" : null);

    private async Task SelectAsync(TabsOverflowItem item)
    {
        if (Owner is null || item.Disabled)
        {
            return;
        }

        await Owner.SelectOverflowItemAsync(item);
        if (_moreMenu is not null)
        {
            await _moreMenu.CloseAsync();
        }
    }

    private Task HandleItemKeyDownAsync(KeyboardEventArgs args, TabsOverflowItem item) =>
        args.Key is "Enter" or " " ? SelectAsync(item) : Task.CompletedTask;
}
