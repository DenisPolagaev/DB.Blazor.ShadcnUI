# Blocks and the page builder

## Blocks

`DB.Blazor.ShadcnUI.Blocks` ships complete sections and pages:

- sidebars: `Sidebar01Block` … `Sidebar16Block`
- authentication: `Login01Block` … `Login05Block`, `Signup01Block` … `Signup05Block`
- dashboard: `Dashboard01Block`
- marketing: hero, CTA, features, stats, pricing, FAQ, testimonials, header, footer, contact, blog
- metrics, forms, onboarding and the theme previews

```bash
dotnet add package DB.Blazor.ShadcnUI.Blocks
```

```razor
@using DB.Blazor.ShadcnUI.Blocks

<Login01Block />
```

A block is a page or section, not a primitive: use it at a route level and replace its sample data
with parameters or by editing the component. Browse the block gallery for the exact names and
screenshots.

## Page builder

`DB.Blazor.ShadcnUI.Builder` edits a JSON page tree:

```bash
dotnet add package DB.Blazor.ShadcnUI.Builder
```

```razor
@* The studio fills its container; give it a height. *@
<div class="h-[calc(100dvh-57px)] overflow-hidden">
    <PageBuilder PreviewUrl="/builder/preview" />
</div>
```

```razor
@page "/builder/preview"
@layout PreviewLayout

<PagePreviewHost />
```

The document is a title plus a list of nodes; each node is a slug, its props and its children:

```json
{
  "title": "Home",
  "sections": [
    { "slug": "hero-01", "props": {} },
    { "slug": "component:card", "props": {}, "children": [] }
  ]
}
```

Node kinds:

| Kind | Examples | Children |
| --- | --- | --- |
| `Block` | `hero-01`, `pricing-01`, `metrics-01` | no |
| `Component` | `component:card`, `component:button` | containers only |
| `Layout` | `layout:stack`, `layout:columns` | yes |

Public route:

```razor
<PageRenderer Document="_document" />
```

The builder uses `IPageStore` (`LocalStoragePageStore` by default); implement the interface for a
database. `BlockCatalog.Validate()` reports a descriptor that no longer matches a component's
`[Parameter]`s. Pass a custom `BlockCatalog` to limit the palette.

## Shortcuts

`Delete` removes the selected node, `Ctrl/Cmd+Z` and `Ctrl/Cmd+Shift+Z` undo/redo, `Esc` clears the
selection. Device widths (`Desktop`, `Tablet`, `Mobile`) swap the canvas for an iframe so Tailwind
breakpoints answer to the real viewport.
