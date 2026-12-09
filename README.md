# DB.Blazor.ShadcnUI

[shadcn/ui](https://ui.shadcn.com) for Blazor Server and WebAssembly — the same components,
variants and visual style, built for `net10.0` and `net11.0`.

The library keeps the shadcn/ui v4 component contract: the same names (`Button`, `Card`, `Dialog`,
`Select`, `DataTable`, …), the same variant values and the same eight style presets. It ships as
ordinary Razor components — no React, no npm runtime.

## Features

- **Full shadcn/ui component set:** primitives, forms, data tables, charts, navigation, overlays,
  menus, editors, AI elements and ready-made page blocks.
- **Eight style presets:** `nova`, `luma`, `lyra`, `maia`, `mira`, `rhea`, `sera`, `vega`.
- **Dark mode and RTL** through the standard `class="dark"` and `dir="rtl"` attributes.
- **Works in Blazor Server, WebAssembly and MAUI Blazor.**
- **Optional icon packages:** Lucide, Tabler, Hugeicons, Phosphor and Remixicon.
- **MIT licensed.**

## Install

```xml
<PackageReference Include="DB.Blazor.ShadcnUI" Version="0.7.0" />
```

Add the namespace to `_Imports.razor`:

```razor
@using DB.Blazor.ShadcnUI.Components
```

Load the base styles and one theme preset in `index.html` or `App.razor`:

```html
<link rel="stylesheet" href="_content/DB.Blazor.ShadcnUI/presets/base.css" />
<link rel="stylesheet" href="_content/DB.Blazor.ShadcnUI/presets/theme-nova.css" />
```

The `style-<preset>` class on the root element activates that preset:

```html
<html class="style-nova">
```

Without it the components render unstyled. Switch presets by changing both the class and the
`theme-*.css` link.

## Use

```razor
<Button OnClick="SaveAsync">Save</Button>

<Button Variant="ButtonVariant.Outline" Size="ButtonSize.Sm">
    Cancel
</Button>

<Card>
    <CardHeader>
        <CardTitle>Team</CardTitle>
        <CardDescription>Manage your team members.</CardDescription>
    </CardHeader>
    <CardContent>
        <Input Placeholder="Search..." />
    </CardContent>
</Card>
```

Components are two-way bindable with ordinary Blazor syntax:

```razor
<Select TItem="string" @bind-Value="_selected">
    <SelectTrigger>
        <SelectValue Placeholder="Choose a value" />
    </SelectTrigger>
    <SelectContent>
        <SelectItem Value="@("a")">Option A</SelectItem>
        <SelectItem Value="@("b")">Option B</SelectItem>
    </SelectContent>
</Select>
```

## Themes

The stylesheet uses shadcn/ui CSS variables. Override them to match your brand — no rebuild of the
library is needed:

```css
:root {
    --primary: oklch(0.55 0.2 260);
    --primary-foreground: oklch(0.985 0 0);
    --radius: 0.75rem;
}
```

Dark mode and RTL work the same way as in shadcn/ui:

```html
<html class="style-nova dark" dir="rtl">
```

## Icons

The components render their own glyphs. To use a library's full icon set by name, install the
matching package and wrap the subtree in a provider:

```xml
<PackageReference Include="DB.Blazor.ShadcnUI.Icons.Lucide" Version="0.7.0" />
```

```razor
<IconLibraryProvider Set="ShadcnLucideIcons.All">
    <ShadcnIcon Name="activity" />
</IconLibraryProvider>
```

Available packages: `DB.Blazor.ShadcnUI.Icons.Lucide`, `.Tabler`, `.Hugeicons`, `.Phosphor`,
`.Remixicon`.

## Demo

The repository ships a full documentation site built with the library:

```powershell
dotnet run --project samples/DB.Blazor.ShadcnUI.Demo
```

## License

MIT — see [LICENSE](LICENSE). Third-party notices are in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
