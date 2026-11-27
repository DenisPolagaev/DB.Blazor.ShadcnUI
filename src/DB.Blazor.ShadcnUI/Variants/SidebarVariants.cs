namespace DB.Blazor.ShadcnUI.Components;

/// <summary>shadcn/ui <c>Sidebar</c> side.</summary>
public enum SidebarSide
{
    /// <summary><c>left</c></summary>
    Left,
    /// <summary><c>right</c></summary>
    Right,
}

/// <summary>shadcn/ui <c>Sidebar</c> variant.</summary>
public enum SidebarVariant
{
    /// <summary><c>sidebar</c></summary>
    Sidebar,
    /// <summary><c>floating</c></summary>
    Floating,
    /// <summary><c>inset</c></summary>
    Inset,
}

/// <summary>shadcn/ui <c>Sidebar</c> collapsible mode.</summary>
public enum SidebarCollapsible
{
    /// <summary><c>offcanvas</c></summary>
    Offcanvas,
    /// <summary><c>icon</c></summary>
    Icon,
    /// <summary><c>none</c></summary>
    None,
}

/// <summary>shadcn/ui <c>SidebarMenuButton</c> variant.</summary>
public enum SidebarMenuButtonVariant
{
    /// <summary><c>default</c></summary>
    Default,
    /// <summary><c>outline</c></summary>
    Outline,
}

/// <summary>shadcn/ui <c>SidebarMenuButton</c> size.</summary>
public enum SidebarMenuButtonSize
{
    /// <summary><c>default</c></summary>
    Default,
    /// <summary><c>sm</c></summary>
    Sm,
    /// <summary><c>lg</c></summary>
    Lg,
}

/// <summary>shadcn/ui <c>SidebarMenuSubButton</c> size.</summary>
public enum SidebarMenuSubButtonSize
{
    /// <summary><c>md</c></summary>
    Md,
    /// <summary><c>sm</c></summary>
    Sm,
}

/// <summary>The C# port of <c>sidebarMenuButtonVariants</c>.</summary>
public static class SidebarVariants
{
    /// <summary>The variant-independent class list.</summary>
    public const string MenuButtonBase =
        "cn-sidebar-menu-button peer/menu-button group/menu-button flex w-full items-center overflow-hidden outline-hidden " +
        "disabled:pointer-events-none disabled:opacity-50 aria-disabled:pointer-events-none aria-disabled:opacity-50 " +
        "[&_svg]:size-4 [&_svg]:shrink-0 [&>span:last-child]:truncate";

    /// <summary>Classes for the menu button <paramref name="variant"/>.</summary>
    public static string MenuButtonVariant(SidebarMenuButtonVariant variant) => variant == SidebarMenuButtonVariant.Outline
        ? "cn-sidebar-menu-button-variant-outline"
        : "cn-sidebar-menu-button-variant-default";

    /// <summary>Classes for the menu button <paramref name="size"/>.</summary>
    public static string MenuButtonSize(SidebarMenuButtonSize size) => size switch
    {
        SidebarMenuButtonSize.Sm => "cn-sidebar-menu-button-size-sm",
        SidebarMenuButtonSize.Lg => "cn-sidebar-menu-button-size-lg",
        _ => "cn-sidebar-menu-button-size-default",
    };

    /// <summary><c>sidebarMenuButtonVariants({ variant, size })</c>.</summary>
    public static string MenuButton(SidebarMenuButtonVariant variant = SidebarMenuButtonVariant.Default, SidebarMenuButtonSize size = SidebarMenuButtonSize.Default) =>
        Cn.Join(MenuButtonBase, MenuButtonVariant(variant), MenuButtonSize(size))!;

    /// <summary><c>data-size</c> value.</summary>
    public static string SizeValue(SidebarMenuButtonSize size) => size switch
    {
        SidebarMenuButtonSize.Sm => "sm",
        SidebarMenuButtonSize.Lg => "lg",
        _ => "default",
    };

    /// <summary><c>data-size</c> value of a sub-button.</summary>
    public static string SubSizeValue(SidebarMenuSubButtonSize size) => size == SidebarMenuSubButtonSize.Sm ? "sm" : "md";
}
