using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Sidebar : ShadcnPart, IDisposable
{
    [CascadingParameter] private SidebarProvider? Root { get; set; }

    /// <summary>Subscribes to the provider so open/mobile transitions re-render the sidebar.</summary>
    protected override void OnInitialized()
    {
        if (Root is not null)
        {
            Root.StateChanged += OnProviderChanged;
        }
    }

    private void OnProviderChanged() => _ = InvokeAsync(StateHasChanged);

    /// <summary>Unsubscribes from the provider.</summary>
    public void Dispose()
    {
        if (Root is not null)
        {
            Root.StateChanged -= OnProviderChanged;
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>Which side the sidebar sits on, <c>left</c> by default.</summary>
    [Parameter] public SidebarSide Side { get; set; } = SidebarSide.Left;

    /// <summary><c>sidebar</c>, <c>floating</c> or <c>inset</c>.</summary>
    [Parameter] public SidebarVariant Variant { get; set; } = SidebarVariant.Sidebar;

    /// <summary><c>offcanvas</c>, <c>icon</c> or <c>none</c>.</summary>
    [Parameter] public SidebarCollapsible Collapsible { get; set; } = SidebarCollapsible.Offcanvas;

    /// <summary>
    /// Accessible name of the sidebar landmark. When <c>null</c> (the default) the localized
    /// "Sidebar" string is used.
    /// </summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>ARIA role of the sidebar root, <c>navigation</c> by default.</summary>
    [Parameter] public string Role { get; set; } = "navigation";

    /// <summary>
    /// Text direction (<c>ltr</c> or <c>rtl</c>) of the sidebar and, most importantly, of the
    /// portalled mobile sheet. Since the sheet is moved to <c>document.body</c> it escapes a
    /// parent <see cref="DirectionProvider"/> wrapper; pass the same value here to keep the
    /// mobile sidebar RTL, matching <c>&lt;Sidebar dir="rtl" side="right"&gt;</c> upstream.
    /// </summary>
    [Parameter] public string? Dir { get; set; }

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Sidebar");

    private string SideValue => Side == SidebarSide.Right ? "right" : "left";

    private string VariantValue => Variant switch
    {
        SidebarVariant.Floating => "floating",
        SidebarVariant.Inset => "inset",
        _ => "sidebar",
    };

    private string CollapsibleValue => Collapsible switch
    {
        SidebarCollapsible.Icon => "icon",
        SidebarCollapsible.None => "none",
        _ => "offcanvas",
    };

    private string GapClasses => Cx(
        "cn-sidebar-gap relative w-(--sidebar-width) bg-transparent",
        "group-data-[collapsible=offcanvas]:w-0",
        "group-data-[side=right]:rotate-180",
        Variant is SidebarVariant.Floating or SidebarVariant.Inset
            ? "group-data-[collapsible=icon]:w-[calc(var(--sidebar-width-icon)+(--spacing(4)))]"
            : "group-data-[collapsible=icon]:w-(--sidebar-width-icon)")!;

    private string? ContainerClasses => Cn.Merge(
        "fixed inset-y-0 z-10 hidden h-svh w-(--sidebar-width) transition-[left,right,width] duration-200 ease-linear " +
        "data-[side=left]:left-0 data-[side=left]:group-data-[collapsible=offcanvas]:left-[calc(var(--sidebar-width)*-1)] " +
        "data-[side=right]:right-0 data-[side=right]:group-data-[collapsible=offcanvas]:right-[calc(var(--sidebar-width)*-1)] md:flex",
        Variant is SidebarVariant.Floating or SidebarVariant.Inset
            ? "p-2 group-data-[collapsible=icon]:w-[calc(var(--sidebar-width-icon)+(--spacing(4))+2px)]"
            : "group-data-[collapsible=icon]:w-(--sidebar-width-icon) group-data-[side=left]:border-r group-data-[side=right]:border-l",
        Class);
}
