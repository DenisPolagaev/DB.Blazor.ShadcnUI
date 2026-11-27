namespace DB.Blazor.ShadcnUI.Components;

/// <summary>Radix <c>NavigationMenu.Root activationMode</c>.</summary>
public enum NavigationMenuActivationMode
{
    /// <summary>
    /// <c>automatic</c>: hovering or focusing a trigger opens its item, and leaving closes it after a
    /// short delay.
    /// </summary>
    Automatic,
    /// <summary><c>manual</c>: clicking a trigger toggles the item; hover and focus are ignored.</summary>
    Manual,
}

/// <summary>The C# port of <c>navigationMenuTriggerStyle()</c> from the <c>nova</c> style's <c>navigation-menu.tsx</c>.</summary>
public static class NavigationMenuVariants
{
    /// <summary>The class list <c>navigationMenuTriggerStyle()</c> returns.</summary>
    public const string Trigger =
        "cn-navigation-menu-trigger group/navigation-menu-trigger inline-flex h-9 w-max items-center justify-center outline-none disabled:pointer-events-none";

    /// <summary><c>navigationMenuTriggerStyle()</c>.</summary>
    public static string TriggerStyle() => Trigger;
}
