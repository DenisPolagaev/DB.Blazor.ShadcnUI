# Theming

## Presets

Eight presets: `nova` (default), `luma`, `lyra`, `maia`, `mira`, `rhea`, `sera`, `vega`.

```html
<html class="style-nova">
```

The class activates the preset inside `dp-shadcn.css`; no per-component change is needed. The
matching preset-only stylesheet is `_content/DB.Blazor.ShadcnUI/presets/theme-<name>.css` (with
`presets/base.css` for the shared base).

## Dark mode and RTL

```html
<html class="style-nova dark" dir="rtl">
```

`dark` flips the semantic tokens; `dir="rtl"` is honoured by the components that need logical
spacing. Do not add per-component `dir` unless a subtree must differ.

## Tokens

Override tokens in the app's CSS, after the library stylesheet:

```css
:root {
    --primary: oklch(0.55 0.2 260);
    --primary-foreground: oklch(0.985 0 0);
    --radius: 0.75rem;
}

.dark {
    --primary: oklch(0.7 0.15 260);
}
```

Use the shadcn/ui token names; the components read them through Tailwind utilities.

## Runtime switching

```razor
<ShadcnThemeProvider>
    <Routes />
</ShadcnThemeProvider>
```

The provider cascades the resolved `ShadcnTheme` and exposes `SetPresetAsync`, `SetContrastAsync`
and `ToggleModeAsync`. The default `IShadcnThemeService` stores the choice in a cookie, accepts
`?theme=...&mode=...&contrast=...` and applies the attributes to `<html>`.

`ThemeToggle` is a ready-made header control.

## Contrast

```html
<html class="style-nova" data-contrast="more">
<html class="style-nova" data-contrast="wcag">
```

`more` raises contrast; `wcag` adds WCAG-oriented contrast and focus rings. The service normalizes
invalid values to the default (`nova`, `system`, normal contrast).

## Adding a custom preset

1. Copy a `style-<name>.css` file and change its tokens.
2. Scope every rule under `.style-<name>`.
3. Register the stylesheet and use the class on `<html>`.
4. Do not edit the component markup: presets are pure CSS.
