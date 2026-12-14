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
- **Page builder:** a JSON page model, an editable block catalog and a three-pane studio
  (`DB.Blazor.ShadcnUI.Builder`).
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

## Page builder

`DB.Blazor.ShadcnUI.Builder` composes a page from three kinds of node: the ready-made blocks, the
library's own components and two layout containers. A page is a JSON tree - a title and a list of
nodes, each a slug, its props and its children - so it survives a database, a file or
`localStorage`, and it renders without any code generation.

```xml
<PackageReference Include="DB.Blazor.ShadcnUI.Builder" Version="0.7.0" />
```

The studio is styled with the same Tailwind utilities as the components, so it needs no stylesheet
of its own: the `dp-shadcn.css` you already load carries every class.

The studio: palette, canvas with drag and drop (from the palette too), inspector with the path to
the selected node, undo/redo, the device widths right in the toolbar, a full-screen preview, the
document JSON and `localStorage` persistence.

```razor
@* The studio fills its container, so give it a height and let it own the scrolling. *@
<div class="h-[calc(100dvh-57px)] overflow-hidden">
    <PageBuilder PreviewUrl="/builder/preview" />
</div>
```

Shortcuts: `Delete` removes the selected node, `Ctrl/Cmd+Z` / `Ctrl/Cmd+Shift+Z` undo and redo,
`Esc` clears the selection. Moving, duplicating and deleting also live in the inspector header, so
the canvas chrome never covers the page.

A public route renders a stored document - the same JSON the studio edits:

```razor
<PageRenderer Document="_document" />
```

### Nodes

| Kind | Examples | Children |
|---|---|---|
| `Block` | `hero-01`, `pricing-01`, `metrics-01` | no |
| `Component` | `component:card`, `component:button`, `component:input` | only containers (`Card`, `Alert`, ...) |
| `Layout` | `layout:stack`, `layout:columns` | yes |

Composite components arrive as **presets**: dropping a `Card` inserts the card with its header,
title, description, content and footer button already in place; `Dialog`, `Sheet`, `Popover`,
`Tooltip`, `DropdownMenu`, `Tabs`, `Accordion`, `Select`, `Table`, `Breadcrumb`, `Pagination`,
`Stepper`, `Field`, `InputGroup`, `ButtonGroup`, `Empty`, `Item`, `Alert`, `Avatar`, `Resizable`
and `Message` do the same. A `Button` arrives with the label "Button" instead of an empty box, and
the inspector edits only the real parameters of the component.

The palette carries every visual component of the library (56 entries). Building blocks of a
component (`CardHeader`, `DialogContent`, `TabsTrigger`, ...) and the data-driven widgets that would
render empty without data (`DataTable`, `Kanban`, `Gantt`, `Spreadsheet`, charts) are not in the main
list; they live under the collapsed *Component parts* list at the bottom, for the rare case that one
has to be added by hand.

Any node that declares `ChildContent` becomes a container: drop a `Button` into a `Card`, a `Card`
into a `Columns`, a `Columns` into a `Stack`. A block's content is a record
(`HeroContent`), a component's parameters are reflected from the component itself - the default of
every editable `[Parameter]` comes from a fresh instance, so the inspector never drifts from the
component.

```csharp
// A component descriptor is one line: the builder reads Text, Variant, Size, Disabled, ... itself.
new BlockDescriptor("component:button", "Button", ComponentGroups.Forms, typeof(Button));
```

Adding a block is still one entry, and your own components can be exposed the same way:

```csharp
new BlockDescriptor("my:stat", "Stat card", "Custom", typeof(StatCard))
{
    Kind = BlockKind.Component,
    Properties = [ BlockProperty.Text("Text", "Text", parameterName: "ChildContent") ],
}
```

`BlockCatalog.Validate()` (pinned by a test) reports an entry that no longer matches the
component's `[Parameter]`s. Pass a custom `BlockCatalog` to `PageBuilder` and `PageRenderer` to
limit the palette; a node whose slug the catalog does not know renders a visible placeholder
instead of failing the route.

### Device preview

Tailwind breakpoints answer to the viewport, so a narrowed `<div>` would keep the desktop layout.
The toolbar's icon toggles (`Edit`, `Desktop`, `Tablet`, `Mobile`) therefore swap the canvas for an
iframe: `Edit` shows the editable canvas, the three widths show the page at 390px, 820px or full
width while the palette and the inspector stay usable (every edit is pushed to the frame live).
The full-screen icon opens the same frame with its own width switcher and refresh action.

The frame is `<PagePreviewHost />` on a route of the host app:

```razor
@page "/builder/preview"
@layout PreviewLayout

<PagePreviewHost />
```

Without `PreviewUrl` the widths render inline (layout stays desktop).

## Demo

The repository ships a full documentation site built with the library:

```powershell
dotnet run --project samples/DB.Blazor.ShadcnUI.Demo
```

## Website

A standalone Blazor WebAssembly host of the same documentation lives in `website/` and is
published to GitHub Pages by `.github/workflows/website.yml`:

**Live: https://denispolagaev.github.io/DB.Blazor.ShadcnUI/**

```powershell
npm run build:website
npm run serve:website
# http://127.0.0.1:5199/
```

The pages are compiled from `samples/DB.Blazor.ShadcnUI.Demo.Client` (linked, not copied), so the
server demo and the static site cannot drift. The site is interactive: live components, theme and
preset switching, search, the page builder and the Create/Typeset tools. See
[website/README.md](website/README.md) for the Pages setup and the static hosting details.

## AI: MCP server

`mcp/` contains a dependency-free MCP server (Node) that exposes the component catalogue, the
actual C# parameters, defaults, events and complete Razor examples — the Blazor counterpart of
`shadcn mcp`:

```json
{
  "mcpServers": {
    "db-shadcn-blazor": {
      "command": "node",
      "args": ["mcp/server.mjs"]
    }
  }
}
```

Tools: `get_project_registries`, `list_items_in_registries`, `search_items_in_registries`,
`view_items_in_registries`, `get_item_examples_from_registries`, `get_add_command_for_items`,
`get_audit_checklist`, `list_presets`, `get_installation`, `get_skill`. The catalogue is generated
from the library and docs with `npm run build:mcp-catalog`. See [mcp/README.md](mcp/README.md).
The repository's `opencode.json`, `.mcp.json`, `.cursor/mcp.json` and `.vscode/mcp.json` already
register the server.

## AI: agent skill

`skills/db-shadcn-blazor/SKILL.md` teaches an AI assistant the project context, the critical Razor
rules (C# enums, `Class`, `@bind-Value`, composition, forms, theming, icons, chat, blocks) and the
workflow for finding and installing components:

```bash
npx skills add DenisPolagaev/DB.Blazor.ShadcnUI
```

## Migration

### 0.7.0

This release removes the placeholder column-virtualization parameters and settles the trigger and
tab markup. Nothing changes for a page that does not name the removed members.

**DataTable column window.** `AllowColumnVirtualization` and `ColumnVirtualizationOverscanCount` are
gone: neither rendered a window — they only emitted a `data-column-virtualization` marker. Replace
them with `VirtualizeColumns`, which defaults to off, and `VisibleColumnCount` (default `8`):

```razor
<DataTable TItem="Row" Items="_rows" Columns="_columns"
           VirtualizeColumns="true" VisibleColumnCount="6" />
```

`ColumnWindow` is the index of the first non-pinned visible column. The table clamps it and reports
the effective value through `ColumnWindowChanged`, so a consumer that tracks its own horizontal
scroll position updates it there. `ShowColumnWindowControls="true"` adds the built-in
previous/next buttons, so a consumer no longer has to move the window from a scroll handler. Pinned
columns always render, and every full-width row (empty, loading, group, footer, detail) spans exactly
the rendered columns.

**ToastMessage.** The positional constructor
`ToastMessage(Guid, string, string?, string?, DateTimeOffset, ToastType)` is gone. Build a message
with the object initializer — `Id` and `Title` are `required`, and the action is a label plus a
callback instead of one string:

```csharp
var message = new ToastMessage
{
    Id = Guid.NewGuid(),
    Title = "Saved",
    ActionLabel = "Undo",
    Action = toast => UndoAsync(toast),
};
```

In application code prefer `ToastService.Show(title, ToastOptions)`, which fills the identity and
the timestamp for you.

**Trigger ARIA.** The server markup of `DialogTrigger`, `SheetTrigger`, `DrawerTrigger`,
`PopoverTrigger`, `DropdownMenuTrigger`, `ContextMenuTrigger`, `AlertDialogTrigger`,
`HoverCardTrigger`, `TooltipTrigger` and `CollapsibleTrigger` now carries `data-a11y-haspopup`,
`data-a11y-expanded`, `data-a11y-controls`, `data-a11y-disabled` and `data-a11y-describedby`
instead of `aria-*`. `dp-trigger.js` adopts them onto the focusable child control after hydration
(and falls back to `role="button"`/`tabindex="0"` on the host when the trigger has no focusable
child). Custom CSS or tests that read `aria-expanded`/`aria-haspopup` on the first server render
must read the `data-a11y-*` attribute instead; the data attributes are removed once adopted.

**Tabs.** `TabsTrigger` gains `AriaLabel` for icon-only tabs (rendered as `aria-label`). The close
control no longer sits inside the `role="tab"` button: `TabsList` renders one close control per tab
in a sibling layer (`data-slot="tabs-close-layer"`, one `data-slot="tabs-close"` button per tab), so
a selector that assumed the close control was a child of the trigger — or that the tablist contains
only triggers — must target the layer instead. Lazy panels emit `aria-controls` only after the panel
has been mounted, so a never-visited lazy tab no longer points at a missing id.

**ITabsContext.** Implementations outside the library must add `CloseEnabled`, `ShowCloseOnHover`
and `CloseTargets` (`IReadOnlyList<TabsCloseTarget>`) — the surface `TabsList` uses to render the
close layer.

## License

MIT — see [LICENSE](LICENSE). Third-party notices are in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
