# Icons

## The built-in icon

```razor
@using DB.Blazor.ShadcnUI.Components

<ShadcnIcon Name="search" Class="size-4" />
<ShadcnIcon Name="chevron-down" />
```

`ShadcnIcon` renders the library's own normalized glyph slots and works without an icon package.

## Full icon sets

Install one of the optional packages and wrap the subtree:

```bash
dotnet add package DB.Blazor.ShadcnUI.Icons.Lucide
```

```razor
@using DB.Blazor.ShadcnUI.Icons

<IconLibraryProvider Set="ShadcnLucideIcons.All">
    <ShadcnIcon Name="activity" />
    <ShadcnIcon Name="search-line" />
</IconLibraryProvider>
```

Available sets: `ShadcnLucideIcons`, `ShadcnTablerIcons`, `ShadcnHugeicons`,
`ShadcnPhosphorIcons`, `ShadcnRemixiconIcons`.

## Sizing

Components that place an icon themselves (buttons, menu items, alerts, inputs) size the glyph via
CSS. Do not add `size-4` to an icon inside `Button`, `DropdownMenuItem`, `Alert`, `Badge` or
`InputGroupAddon` unless the component's docs say otherwise.

```razor
@* Correct: the component sizes the icon. *@
<Button>
    <ShadcnIcon Name="plus" />
    New project
</Button>

@* Standalone icon: size it yourself. *@
<ShadcnIcon Name="settings" Class="size-5 text-muted-foreground" />
```

## Demo icons

The documentation demo has a small `LucideIcon` wrapper (`DB.Blazor.ShadcnUI.Demo.Client.Components`)
for the examples. Application code should use `ShadcnIcon` with a provider, not the demo helper.
