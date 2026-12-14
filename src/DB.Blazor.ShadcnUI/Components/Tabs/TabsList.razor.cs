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
    /// The close controls of the visible tabs. They are rendered outside the tablist: ARIA allows a
    /// tablist to contain tabs only, and the control must not be nested inside the tab button either.
    /// </summary>
    private IReadOnlyList<TabsCloseTarget> CloseTargets =>
        Owner is null ? Array.Empty<TabsCloseTarget>() : Owner.CloseTargets;

    /// <summary>
    /// The wrapper that keeps the overflow menu outside the tablist. Without overflow it is
    /// <c>display: contents</c>, so the tablist stays the only layout box; with overflow it becomes
    /// the flex row that holds the tablist and the menu button.
    /// </summary>
    private string ShellClasses => Owner is { HasOverflow: true }
        ? "relative flex min-w-0 items-center gap-1"
        : "contents";

    /// <summary>
    /// The positioning context of the close layer. It is <c>display: contents</c> unless close
    /// controls are rendered, so the no-close markup is unchanged.
    /// </summary>
    /// <remarks>
    /// The frame carries the <c>group/tabs-trigger</c> marker the close styles key on: the layer is
    /// outside the trigger, so the row — trigger plus its close control — is the hover target. Hovering
    /// the row and focusing a trigger both reveal the controls.
    /// </remarks>
    private string FrameClasses => CloseTargets.Count > 0
        ? "group/tabs-trigger relative flex w-fit min-w-0 items-stretch"
        : "contents";

    /// <summary>
    /// The layer that mirrors the trigger row; it never takes pointer events itself. It repeats the
    /// list's gap so a cell keeps the width of its tab.
    /// </summary>
    private string? CloseLayerClasses => Cx(
        "pointer-events-none absolute inset-0 flex group-data-vertical/tabs:flex-col",
        Variant == TabsListVariant.Line ? "gap-1" : null);

    /// <summary>One cell per tab; sized by the same <c>flex-1</c> rule as the triggers.</summary>
    private static string CloseCellClasses =>
        "pointer-events-none flex min-h-0 min-w-0 flex-1 items-center justify-end pr-2";

    private static string OrderStyle(int order) => $"order: {order}";

    private string? CloseClasses(TabsCloseTarget target) => Cx(
        "cn-tabs-close pointer-events-auto ml-1 inline-flex size-4 shrink-0 items-center justify-center rounded-sm text-muted-foreground transition-opacity hover:bg-accent hover:text-accent-foreground",
        Owner?.ShowCloseOnHover == true
            ? "opacity-0 group-hover/tabs-trigger:opacity-100 group-focus-visible/tabs-trigger:opacity-100 focus:opacity-100"
            : null,
        target.Enabled ? null : "pointer-events-none opacity-50");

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
