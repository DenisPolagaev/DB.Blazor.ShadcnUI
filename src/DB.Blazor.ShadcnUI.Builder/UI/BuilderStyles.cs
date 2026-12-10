namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>
/// The utility class lists the studio reuses, kept in one place so the markup stays readable.
/// </summary>
/// <remarks>
/// These are plain Tailwind utilities, not a stylesheet: the strings live in the source that
/// <c>styles/dp-shadcn.css</c> scans (<c>@source</c>), so every class ends up in the shipped
/// <c>dp-shadcn.css</c> next to the component utilities. Nothing here is hand-written CSS.
/// </remarks>
internal static class BuilderStyles
{
    /// <summary>A toolbar or dialog button.</summary>
    public const string Button =
        "inline-flex min-h-9 items-center justify-center gap-1.5 rounded-md border border-input bg-background px-3 py-1.5 " +
        "text-[0.8125rem] font-medium leading-5 whitespace-nowrap outline-none transition-colors " +
        "hover:bg-accent hover:text-accent-foreground " +
        "focus-visible:ring-2 focus-visible:ring-ring/50 disabled:pointer-events-none disabled:opacity-50";

    /// <summary>A button in its active (toggled) state.</summary>
    public const string ButtonActive = "border-primary/45 bg-primary/10";

    /// <summary>The primary action.</summary>
    public const string ButtonPrimary =
        "border-primary bg-primary text-primary-foreground hover:bg-primary/90 hover:text-primary-foreground";

    /// <summary>A destructive action.</summary>
    public const string ButtonDanger =
        "border-destructive/45 text-destructive hover:bg-destructive/10 hover:text-destructive";

    /// <summary>A square icon button, used by the node chrome and the repeatable lists.</summary>
    public const string IconButton =
        "inline-flex size-9 shrink-0 items-center justify-center rounded-md border border-transparent " +
        "text-sm leading-none text-muted-foreground outline-none transition-colors " +
        "hover:border-border hover:bg-accent hover:text-accent-foreground " +
        "focus-visible:ring-2 focus-visible:ring-ring/50 disabled:pointer-events-none disabled:opacity-35";

    /// <summary>The compact icon-only toolbar controls, matching the documentation example viewer.</summary>
    public const string ToolbarGroup =
        "inline-flex items-center gap-0.5 rounded-md border border-input bg-muted/40 p-0.5";

    /// <summary>One toggle inside <see cref="ToolbarGroup"/>; the active one carries <c>data-active</c>.</summary>
    public const string ToolbarSegment =
        "inline-flex size-7 shrink-0 items-center justify-center rounded-[4px] text-muted-foreground outline-none " +
        "transition-colors hover:bg-background hover:text-foreground focus-visible:ring-2 focus-visible:ring-ring/50 " +
        "data-active:bg-background data-active:text-foreground data-active:shadow-sm " +
        "disabled:pointer-events-none disabled:opacity-35";

    /// <summary>A compact square icon button next to a <see cref="ToolbarGroup"/>.</summary>
    public const string ToolbarIcon =
        "inline-flex size-7 shrink-0 items-center justify-center rounded-md border border-input bg-background " +
        "text-muted-foreground outline-none transition-colors hover:bg-accent hover:text-accent-foreground " +
        "focus-visible:ring-2 focus-visible:ring-ring/50 disabled:pointer-events-none disabled:opacity-35";

    /// <summary>An active <see cref="ToolbarIcon"/>.</summary>
    public const string ToolbarIconActive = "border-primary/45 bg-primary/10 text-foreground";

    /// <summary>A borderless compact icon button (undo, redo).</summary>
    public const string ToolbarGhost =
        "inline-flex size-7 shrink-0 items-center justify-center rounded-md text-muted-foreground outline-none " +
        "transition-colors hover:bg-accent hover:text-accent-foreground focus-visible:ring-2 focus-visible:ring-ring/50 " +
        "disabled:pointer-events-none disabled:opacity-35";

    /// <summary>The compact primary action (Save).</summary>
    public const string ToolbarPrimary =
        "inline-flex h-7 shrink-0 items-center justify-center gap-1.5 rounded-md border border-primary bg-primary " +
        "px-2.5 text-xs font-medium leading-5 text-primary-foreground outline-none transition-colors " +
        "hover:bg-primary/90 focus-visible:ring-2 focus-visible:ring-ring/50 disabled:pointer-events-none disabled:opacity-50";

    /// <summary>A compact text action next to the toolbar (copy JSON, reset).</summary>
    public const string ToolbarButton =
        "inline-flex h-7 shrink-0 items-center justify-center gap-1.5 rounded-md border border-input bg-background " +
        "px-2.5 text-xs font-medium leading-5 text-foreground outline-none transition-colors " +
        "hover:bg-accent hover:text-accent-foreground focus-visible:ring-2 focus-visible:ring-ring/50 " +
        "disabled:pointer-events-none disabled:opacity-50";

    /// <summary>The destructive variant of <see cref="IconButton"/>.</summary>
    public const string IconButtonDanger = "hover:text-destructive";

    /// <summary>The drag handle of a node.</summary>
    public const string DragHandle =
        "inline-flex size-6 shrink-0 cursor-grab touch-none items-center justify-center rounded-md " +
        "text-xs leading-none text-muted-foreground hover:bg-accent hover:text-accent-foreground " +
        "active:cursor-grabbing";

    /// <summary>A text input or textarea.</summary>
    public const string Input =
        "min-h-9 w-full rounded-md border border-input bg-background px-3 py-2 text-[0.8125rem] " +
        "text-foreground outline-none placeholder:text-muted-foreground focus-visible:ring-2 focus-visible:ring-ring/50";

    /// <summary>The field label.</summary>
    public const string Label = "text-xs font-medium text-muted-foreground";

    /// <summary>A secondary line under a field or in the palette.</summary>
    public const string Hint = "m-0 text-xs leading-snug text-muted-foreground";

    /// <summary>The pill that shows a count.</summary>
    public const string Count =
        "inline-flex shrink-0 items-center justify-center rounded-full bg-muted px-1.5 " +
        "text-xs text-muted-foreground tabular-nums whitespace-nowrap";

    /// <summary>A breadcrumb button in the inspector.</summary>
    public const string Crumb =
        "rounded-md px-1 py-0.5 text-inherit transition-colors hover:bg-accent hover:text-accent-foreground";

    /// <summary>A palette entry.</summary>
    public const string PaletteItem =
        "flex min-h-10 w-full flex-col justify-center gap-1 rounded-md border border-transparent px-2.5 py-2 text-left " +
        "outline-none transition-colors hover:border-border hover:bg-muted/60 focus-visible:ring-2 focus-visible:ring-ring/50";

    /// <summary>
    /// A node on the canvas: the hover and selection outline. Every visible piece of chrome (the
    /// label chip, the drag handle) is drawn by the overlay above the page, so a component with
    /// <c>overflow: hidden</c> can never clip it.
    /// </summary>
    public const string Node =
        "relative outline-2 -outline-offset-2 outline-transparent transition-colors " +
        "data-[hover=true]:outline-primary/40 data-selected:outline-primary " +
        "data-[drag-source=true]:opacity-40 " +
        "data-[drop=before]:before:pointer-events-none data-[drop=before]:before:absolute " +
        "data-[drop=before]:before:inset-x-0 data-[drop=before]:before:-top-[3px] " +
        "data-[drop=before]:before:h-[3px] data-[drop=before]:before:rounded-full " +
        "data-[drop=before]:before:bg-primary data-[drop=before]:before:content-[''] " +
        "data-[drop=after]:after:pointer-events-none data-[drop=after]:after:absolute " +
        "data-[drop=after]:after:inset-x-0 data-[drop=after]:after:-bottom-[3px] " +
        "data-[drop=after]:after:h-[3px] data-[drop=after]:after:rounded-full " +
        "data-[drop=after]:after:bg-primary data-[drop=after]:after:content-['']";

    /// <summary>The segmented control that switches the canvas between edit and device widths.</summary>
    public const string Segmented =
        "inline-flex items-center gap-0.5 rounded-md border border-input bg-muted/40 p-0.5";

    /// <summary>One segment of <see cref="Segmented"/>; the active one carries <c>data-active</c>.</summary>
    public const string Segment =
        "min-h-8 rounded px-2.5 py-1 text-xs font-medium leading-5 text-muted-foreground outline-none transition-colors " +
        "hover:bg-background hover:text-foreground focus-visible:ring-2 focus-visible:ring-ring/50 " +
        "data-active:bg-background data-active:text-foreground data-active:shadow-sm";
}
