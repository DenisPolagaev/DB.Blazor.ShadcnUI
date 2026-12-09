using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

public partial class NavigationMenuContent : ShadcnComponent
{
    private string? _previousMotion;

    [CascadingParameter] private INavigationMenuItemContext? Item { get; set; }

    [CascadingParameter] private INavigationMenuContext? Root { get; set; }

    /// <summary>The panel content.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private bool ViewportMode => Root?.Viewport == true;

    private bool Mounted => Item is { } item && Root?.IsContentMounted(item.ItemValue) == true;

    private string DataState =>
        Root is { } root && Item is { } item && root.IsActive(item.ItemValue) ? "open" : "closed";

    /// <summary>
    /// Radix's <c>motionAttribute</c>: <c>from-*</c> when this item is entered from another one,
    /// <c>to-*</c> while it is leaving for another one, and absent on a plain open/close. The last
    /// value is kept for contents that are neither selected nor leaving (Radix's
    /// <c>prevMotionAttributeRef</c>).
    /// </summary>
    private string? Motion
    {
        get
        {
            if (Root is not { } root || Item is not { } item)
            {
                return _previousMotion;
            }

            var values = root.Items.Select(candidate => candidate.ItemValue).ToList();
            if (root.IsRtl)
            {
                values.Reverse();
            }

            var value = item.ItemValue;
            var index = values.FindIndex(candidate => root.ValuesEqual(candidate, root.CurrentValue));
            var previousIndex = values.FindIndex(candidate => root.ValuesEqual(candidate, root.PreviousValue));
            var isSelected = root.ValuesEqual(value, root.CurrentValue);
            var wasSelected = previousIndex >= 0
                && previousIndex == values.FindIndex(candidate => root.ValuesEqual(candidate, value));
            if (!isSelected && !wasSelected)
            {
                return _previousMotion;
            }

            string? attribute = null;
            if (index != previousIndex)
            {
                if (isSelected && previousIndex != -1)
                {
                    attribute = index > previousIndex ? "from-end" : "from-start";
                }
                else if (wasSelected && index != -1)
                {
                    attribute = index > previousIndex ? "to-start" : "to-end";
                }
            }

            _previousMotion = attribute;
            return attribute;
        }
    }

    internal RenderFragment Body => builder =>
    {        var motion = Motion;
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "data-slot", "navigation-menu-content");
        builder.AddAttribute(2, "data-state", DataState);
        if (motion is not null)
        {
            builder.AddAttribute(3, "data-motion", motion);
        }

        if (Root?.OrientationValue is { } orientation)
        {
            builder.AddAttribute(4, "data-orientation", orientation);
        }

        if (Item?.ContentId is { } contentId)
        {
            builder.AddAttribute(5, "id", contentId);
        }

        if (Item?.TriggerId is { } triggerId)
        {
            builder.AddAttribute(6, "aria-labelledby", triggerId);
        }

        builder.AddAttribute(7, "class", Classes);
        if (Style is not null)
        {
            builder.AddAttribute(8, "style", Style);
        }

        builder.AddAttribute(9, "onpointerenter", EventCallback.Factory.Create<PointerEventArgs>(this, HandlePointerEnter));
        builder.AddAttribute(10, "onpointerleave", EventCallback.Factory.Create<PointerEventArgs>(this, HandlePointerLeave));
        builder.AddAttribute(11, "onkeydown", EventCallback.Factory.Create<KeyboardEventArgs>(this, HandleKeyDown));
        if (AdditionalAttributes is not null)
        {
            builder.AddMultipleAttributes(12, AdditionalAttributes);
        }

        builder.AddContent(13, ChildContent);
        builder.CloseElement();
    };

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Item is not null)
        {
            Item.Content = this;
        }

        if (Root is not null)
        {
            Root.StateChanged += HandleRootStateChanged;
            Root.RefreshWhenRendered();
        }
    }

    private void HandleRootStateChanged() => _ = InvokeAsync(StateHasChanged);

    private void HandlePointerEnter(PointerEventArgs args) => Root?.ContentEnter();

    private void HandlePointerLeave(PointerEventArgs args) => Root?.ContentLeave();

    private Task HandleKeyDown(KeyboardEventArgs args) =>
        args.Key == "Escape" ? Root?.CloseForEscapeAsync() ?? Task.CompletedTask : Task.CompletedTask;

    /// <inheritdoc />
    public void Dispose()
    {
        if (Root is not null)
        {
            Root.StateChanged -= HandleRootStateChanged;
        }

        if (Item is not null && ReferenceEquals(Item.Content, this))
        {
            Item.Content = null;
        }

        GC.SuppressFinalize(this);
    }

    RenderFragment INavigationMenuContentContext.Body => Body;

    private string? Classes => MergeClass("cn-navigation-menu-content top-0 left-0 w-full group-data-[viewport=false]/navigation-menu:top-full group-data-[viewport=false]/navigation-menu:mt-1.5 group-data-[viewport=false]/navigation-menu:overflow-hidden **:data-[slot=navigation-menu-link]:focus:ring-0 **:data-[slot=navigation-menu-link]:focus:outline-none md:absolute md:w-auto");
}
