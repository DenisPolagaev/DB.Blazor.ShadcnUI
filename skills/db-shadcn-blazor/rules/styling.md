# Styling

The library ships the same Tailwind v4 tokens and `cn-*` class lists as shadcn/ui. Use the design
tokens; do not fight the component styles.

## Semantic tokens

```razor
@* Incorrect: raw color, breaks dark mode and presets. *@
<div class="bg-white text-gray-500 border-gray-200">...</div>

@* Correct. *@
<div class="bg-background text-muted-foreground border-border">...</div>
```

Common tokens: `background`, `foreground`, `card`, `popover`, `primary`, `secondary`, `muted`,
`accent`, `destructive`, `border`, `input`, `ring`, `chart-1`…`chart-5`, `sidebar-*`.

## Spacing

```razor
@* Incorrect. *@
<div class="space-y-4">...</div>

@* Correct. *@
<div class="flex flex-col gap-4">...</div>
```

Use `flex` with `gap-*`; for a row, `flex items-center gap-2`.

## Size

```razor
@* Incorrect. *@
<Avatar Class="w-10 h-10">...</Avatar>

@* Correct. *@
<Avatar Class="size-10">...</Avatar>
```

## Truncate

```razor
<p class="truncate">A very long line…</p>
```

## Conditional classes

```razor
@code {
    private string CardClass(bool active) =>
        active ? "border-primary ring-2 ring-ring" : "border-border";
}

<Card Class="@CardClass(_active)">...</Card>
```

The component's `Class` is merged with its own class list through `Merge`, so utilities can
override but component structure stays intact.

## Overlays and z-index

Do not add `z-50` to `DialogContent`, `SheetContent`, `PopoverContent`, `DropdownMenuContent`,
`TooltipContent` or `ContextMenuContent`. The overlay infrastructure manages stacking and portals.

## Dark mode

`dark` is a class on `<html>`. Use semantic tokens instead of `dark:` overrides:

```razor
@* Incorrect. *@
<div class="bg-white dark:bg-gray-900">...</div>

@* Correct. *@
<div class="bg-background">...</div>
```

## Inline styles

`Style` exists for one-off CSS values, but layout, spacing, color, borders and typography belong in
Tailwind utilities or in the component's own classes.
