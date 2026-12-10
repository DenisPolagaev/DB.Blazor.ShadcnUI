# Installation

## Package

```bash
dotnet add package DB.Blazor.ShadcnUI
```

Optional packages:

```bash
dotnet add package DB.Blazor.ShadcnUI.Blocks    # ready-made page blocks
dotnet add package DB.Blazor.ShadcnUI.Builder   # JSON page builder
dotnet add package DB.Blazor.ShadcnUI.Icons.Lucide
```

## Imports

`_Imports.razor`:

```razor
@using DB.Blazor.ShadcnUI.Components
```

Add only what the project uses:

```razor
@using DB.Blazor.ShadcnUI.Blocks
@using DB.Blazor.ShadcnUI.Builder
@using DB.Blazor.ShadcnUI.Icons
```

## Stylesheet

`dp-shadcn.css` is the complete library stylesheet; the preset is selected by the class on `<html>`:

```html
<link rel="stylesheet" href="_content/DB.Blazor.ShadcnUI/dp-shadcn.css" />
```

```html
<html class="style-nova">
```

Preset-only setup (one theme file instead of the full bundle):

```html
<link rel="stylesheet" href="_content/DB.Blazor.ShadcnUI/presets/base.css" />
<link rel="stylesheet" href="_content/DB.Blazor.ShadcnUI/presets/theme-nova.css" />
```

## Host page

- **Blazor Server / Web App:** put the link in `Components/App.razor`.
- **Blazor WebAssembly:** put the link in `wwwroot/index.html`.
- **MAUI Blazor Hybrid:** put the link in `wwwroot/index.html`.

Components need an interactive render mode. In a Blazor Web App, the default template applies
`InteractiveServer` per page/component; add `@rendermode InteractiveWebAssembly` when the page must
run in the browser. Static SSR alone renders markup but not interactions.

## Services and hosts

`Program.cs`:

```csharp
builder.Services.AddShadcnDialogs();
```

Layout (once):

```razor
<ShadcnThemeProvider>
    <Routes />
</ShadcnThemeProvider>

<Toaster />
<DialogHost />
```

`Toaster` and `DialogHost` are required by the toast and dialog services; without them the calls
silently have nowhere to render.

## Common mistakes

| Incorrect | Correct |
| --- | --- |
| `class="btn"` on a component | `Class="..."` |
| `variant="outline"` | `Variant="ButtonVariant.Outline"` |
| `@using DB.Blazor.ShadcnUI` only | `@using DB.Blazor.ShadcnUI.Components` |
| a stylesheet per component | one `dp-shadcn.css` link |
| `<html>` without a preset class | `<html class="style-nova">` |
