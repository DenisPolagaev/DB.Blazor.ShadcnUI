# DB.Blazor.ShadcnUI

> Repository and NuGet package **DB.Blazor.ShadcnUI** — MIT license

[shadcn/ui](https://ui.shadcn.com) ported to Blazor — Server and WebAssembly, `net10.0` and `net11.0`.

The port keeps the **component contract of shadcn/ui v4**: the same component names (`Button`,
`Card`, `CardHeader`, `Dialog`, `DropdownMenuItem`, …), the same variant values
(`default`/`destructive`/`outline`/`secondary`/`ghost`/`link`, `sm`/`lg`/`icon`), the same
`data-slot` / `data-state` / `data-variant` markup and the same semantic `cn-*` class names of the
**shadcn/ui style presets** - all eight ship (`nova`, `luma`, `lyra`, `maia`, `mira`, `rhea`, `sera`,
`vega`) - only the React/Radix plumbing is replaced by Blazor parameters, cascading contexts and a
few small JS modules. The visual half of those class names lives in `styles/style-<preset>.css` (the
complete upstream presets, every component and Base UI variant), scoped under `.style-<preset>`;
animations come from the vendored `tw-animate-css` (`styles/tw-animate.css`), the same package the
shadcn/ui class lists target.

Authoring is one component per folder on a shared `ShadcnComponent` base (`Class`, `Style`, `Id`,
`AdditionalAttributes`), C# variant tables instead of `cva`, cascading contexts instead of React
context, and explicit two-way parameters instead of React state.

```
DB.Blazor.ShadcnUI
|-- src/DB.Blazor.ShadcnUI          the library (Razor class library, net10.0 + net11.0)
|-- src/DB.Blazor.ShadcnUI.Blocks  ready-made page blocks (registry + marketing + application)
|-- src/DB.Blazor.ShadcnUI.Icons.*  the whole glyph library of one icon set, one package per set
|-- samples/DB.Blazor.ShadcnUI.Demo Blazor Web App demo (InteractiveServer + InteractiveWebAssembly)
|-- tests/DB.Blazor.ShadcnUI.Tests  bUnit + xUnit v3 tests (2433 tests)
|-- tests/e2e                      Playwright browser tests (one suite per component family, 490 specs)
|-- styles/dp-shadcn.css            Tailwind v4 source of the shipped stylesheet
|-- styles/style-nova.css           the presets (semantic `cn-*` classes), scoped to `.style-<preset>`
|-- styles/style-luma.css           … plus `lyra`, `maia`, `mira`, `rhea`, `sera`, `vega`
|-- styles/tw-animate.css           vendored tw-animate-css (enter/exit, fade/zoom/slide utilities)
|-- styles/shadcn-utilities.css     vendored shadcn shared utilities (`scroll-fade-*`, `shimmer-*`)
|-- js                             source of the browser modules (built into `wwwroot`, see below)
`-- src/DB.Blazor.ShadcnUI/wwwroot   dp-shadcn.css + the minified dp-*.js modules
                                    (overlays, carousel, resizable, message scroller, …)
```

## Quick start

```xml
<ProjectReference Include="libs/DB.Blazor.ShadcnUI/src/DB.Blazor.ShadcnUI/DB.Blazor.ShadcnUI.csproj" />
<!-- Optional: 87 ready-made page blocks built from the components above. -->
<ProjectReference Include="libs/DB.Blazor.ShadcnUI/src/DB.Blazor.ShadcnUI.Blocks/DB.Blazor.ShadcnUI.Blocks.csproj" />
```

`_Imports.razor`:

```razor
@using DB.Blazor.ShadcnUI.Components
@using DB.Blazor.ShadcnUI.Blocks
```

A block is an ordinary Razor component, so it can be dropped into any page:

```razor
<Hero01Block />
<Feature05Block />
<Metrics09Block />
```

`DB.Blazor.ShadcnUI.Blocks` ships the 30 shadcn/ui registry blocks plus 57 new ones:
30 marketing sections (hero, features, pricing, stats, testimonials, FAQ, CTA, header, footer,
contact, blog, customer logos), 15 metrics cards, 5 complete form layouts and 7 onboarding flows.
They render the same `data-slot`/`cn-*` contract as the components, so
they follow the active style preset and dark mode without extra CSS. Motion and chart pieces the
upstream React sources get from framer-motion, embla or Recharts are rebuilt on the port: timers and
state for the word swap and onboarding progress, `Carousel` for the logo rows, `Chart` for the
sparklines, and CSS conic rings for the radial gauges.

Icon packages are optional: the components' own glyphs ship with the library, and rendering a
library's icons by name (`<ShadcnIcon Name="activity" />`) needs that set's package
(`DB.Blazor.ShadcnUI.Icons.Lucide`, `.Tabler`, `.Hugeicons`, `.Phosphor`, `.Remixicon`) plus
`@using DB.Blazor.ShadcnUI.Icons`.

`index.html` / `App.razor` — no `npm` required. Load the shared base and one theme; the base is
cached while the theme file is the only thing that changes when the user switches presets:

```html
<link rel="stylesheet" href="_content/DB.Blazor.ShadcnUI/presets/base.css" />
<link rel="stylesheet" href="_content/DB.Blazor.ShadcnUI/presets/theme-nova.css" />
<html class="style-nova">
```

The `style-<preset>` class on the root element is **required**: it activates that preset's
stylesheet (`.style-<preset> .cn-*`). Without it the components render unstyled markup. Pick any of
`nova` (default), `luma`, `lyra`, `maia`, `mira`, `rhea`, `sera`, `vega`.

The split files are the recommended setup:

| File | What it contains | gzip |
|---|---|---|
| `presets/base.css` | tokens, utilities, scoped preflight, WCAG overlay | ~31 KB |
| `presets/theme-<name>.css` | one preset's `cn-*` rules | ~21 KB |
| `presets/<name>.css` | tiny compatibility entry importing `base.css` + `theme-<name>.css` | <1 KB |
| `dp-shadcn.css` | legacy all-in-one bundle (all eight presets) | ~180 KB |

`presets/nova.css` still works as a one-link entry; it imports the two files above. Do not load
`dp-shadcn.css` together with a preset — that would include all eight themes.

```razor
<Button OnClick="SaveAsync">Save</Button>
<Button Variant="ButtonVariant.Outline" Size="ButtonSize.Sm">Cancel</Button>
<Button Size="ButtonSize.Icon" aria-label="Settings"><SettingsIcon /></Button>
```

The base + theme pair carries the shadcn **neutral** tokens (`--background`, `--primary`, … as
`oklch()`), the active preset (sizes, colors, spacing and states of every `cn-*` class), the
utilities the components use, and a scoped slice of Tailwind preflight. Dark mode is the shadcn
convention: add `class="dark"` to `<html>`. RTL follows the platform `dir` attribute (`dir="rtl"` on
`<html>` or any ancestor), exactly like shadcn/ui; `cn-rtl-flip` mirrors directional glyphs.
`presets/theme-<name>.css` is intentionally preset-only: switching themes does not re-download
`base.css`.

To re-theme, override the tokens — no rebuild of the library is needed:

```css
:root {
  --primary: oklch(0.55 0.2 260);
  --primary-foreground: oklch(0.985 0 0);
  --radius: 0.75rem;
}
```

## What is in the port

| Group | Components |
| --- | --- |
| Primitives | `Button`, `Badge`, `Card` (+ `CardHeader`/`CardTitle`/`CardDescription`/`CardAction`/`CardContent`/`CardFooter`, `Size`), `Alert` (+ `AlertTitle`/`AlertDescription`/`AlertAction`), `Avatar` (+ `AvatarImage`/`AvatarFallback`/`AvatarBadge`/`AvatarGroup`/`AvatarGroupCount`), `Separator`, `Skeleton`, `Progress`, `Spinner`, `Kbd`/`KbdGroup`, `AspectRatio`, `DirectionProvider`, `IconLibraryProvider`, `ShadcnIcon` |
| Forms | `Input`, `Textarea`, `Label`, `Checkbox` (incl. `Indeterminate`), `Switch`, `RadioGroup`/`RadioGroupItem`, `NativeSelect`/`NativeSelectOption`/`NativeSelectOptGroup`, `Select` (+8), `InputOTP` (+3), `Combobox` (+16), `Field` (+9), `InputGroup` (+5), `ButtonGroup` (+2), `Calendar`, `Questionnaire` (+16) |
| Data & navigation | `Table` + 8 slots, `DataTable<TItem>`, `Tabs`/`TabsList`/`TabsTrigger`/`TabsContent`, `Accordion`, `Breadcrumb` + 6 slots, `Pagination` + 5 slots, `Menubar` (+15), `NavigationMenu` (+7), `Sidebar` (+22), `Chart` (+7) / `ChartPie`, `Typography` |
| Overlays | `Dialog` (+7), `AlertDialog` (+8), `Sheet` (+6), `Drawer` (+7), `DropdownMenu` (+13), `Popover` (+6), `Tooltip`/`TooltipProvider`/`TooltipTrigger`/`TooltipContent`, `Command` (+8, including `CommandDialog`), `ContextMenu` (+14), `HoverCard` |
| Composition | `Item` (+9), `Empty` (+5), `Toggle`/`ToggleGroup`, `Collapsible`, `ScrollArea`, `Slider`, `Sonner` toaster, `Carousel` (+4), `Resizable` (+2), `CodeBlock` (+7) |
| AI elements | `Attachment` (+8), `Bubble` (+3), `Marker` (+2), `Message` (+5), `MessageScroller` (+5), `Trace` (+7) |
| Blocks | 30 shadcn/ui registry blocks (16 sidebar, 5 login, 5 signup, dashboard, 3 previews), 30 marketing sections, 15 metrics cards, 5 form layouts, 7 onboarding flows |

63 families: the whole v4 registry, including `CodeBlock` with an optional shiki bridge.
Components that upstream builds on third-party libraries (`react-day-picker`, `embla-carousel`,
`react-resizable-panels`, `recharts`, `@tanstack/react-table`, `@shadcn/react/*`) are ported without
them; each component's docs page describes the replacement for its upstream dependency.

Together that is every component a site needs to ship: layout, forms, data display, charts,
navigation, modals and menus.

### Parameter parity (0.6.0 / Plan 1)

`docs/parameter-parity-plan.md` Plan 1 is implemented additively: no existing parameter, event or
markup contract was renamed or removed. The public surface now carries the form and overlay
contracts directly where consumers previously had to fall back to `AdditionalAttributes`:

- **Forms:** `Required`, `Id`, `AriaLabel`, `AutoComplete`, `InputMode` and the native validation
  attributes (`MinLength`, `MaxLength`, `Pattern`, `Rows`, `Wrap`, `Multiple`) on the input family;
  `Name`/`ReadOnly` on the pickers; `Clearable`/`FooterTemplate`/`SecondsStep` on the date and time
  pickers. Min/Max/Step guards are shared and never throw.
- **Overlays:** `Popover`/`Tooltip`/`HoverCard`/menus accept `Disabled`, `AriaLabel`, `Arrow`,
  `Interactive`, `Loop`, `Dir`, `Modal`, `AutoFocus`, `CloseOnEscape`, `CloseOnOverlayClick` and
  `ZIndex`; modals add `TrapFocus`/`RestoreFocus`; `Toaster` adds `Position`, `MaxToasts`,
  `CloseButton`, `Expand`, `Offset` and `AriaLabel`.
- **Data:** `DataTable.SelectionMode` (`None`/`Single`/`Multiple`/`CheckBox`), `IsLoading`,
  `ShowHeader`, row/cell click and context-menu events, and `RowRender`; `EventCalendar`,
  `Kanban` and `Gantt` accept item/header/column/task templates; `Tree` adds `ItemClick`,
  `ItemContextMenu`, `ShowExpandAll` and a retryable lazy-load error row.
- **Accessibility/media:** named landmarks and roles across the display components; `MediaPlayer`
  adds `Muted`, `Volume`, `ShowControls` and `ShowTime`.

Bug fixes in the same pass: a failed `Tree.ExpandAsync` no longer marks the node as loaded,
`Combobox.ItemsProvider` and `Cascader` loader failures raise `LoadError` and render a retry row
instead of being swallowed, and the DataTable/Toaster edge cases above are covered by tests.
Every new member has XML documentation, so the demo's generated **API Reference** tables update
from the assembly automatically.

### Generic value families

`Select`, `Combobox`, `RadioGroup`, `ToggleGroup`, `Tabs`, `Accordion` and `NavigationMenu` are
generic over the value they select: `Select<TItem>`, `Combobox<TItem>`, and so on. The radio
groups inside `DropdownMenu`, `Menubar` and `ContextMenu` (`DropdownMenuRadioGroup<TItem>` and
their items) work the same way. `TItem` is inferred from `Value`/`DefaultValue`/`Values`; when a
root is used without any of them (for example a purely uncontrolled `Select`), pass it explicitly:
`<Select TItem="string">`.

```razor
<Select TItem="User" @bind-Value="_selectedUser" Comparer="UserComparer.Instance">
    <SelectTrigger>
        <SelectValue Placeholder="Select a user" />
    </SelectTrigger>
    <SelectContent>
        @foreach (var user in _users)
        {
            <SelectItem Value="@user" TextValue="@user.Name">@user.Name</SelectItem>
        }
    </SelectContent>
</Select>
```

- `Comparer` (`IEqualityComparer<TItem>`) controls equality; the default handles records and
  `IEquatable<T>`.
- Only the roots and the value-bearing parts (`SelectItem<TItem>`, `TabsTrigger<TItem>`,
  `AccordionItem<TItem>`, …) are generic. The shell parts (`SelectTrigger`, `SelectValue`,
  `TabsList`, `AccordionContent`, `NavigationMenuViewport`, …) are non-generic and read a
  non-generic context interface, so there is no cascaded type parameter to clash between nested
  component families.
- In a generic component Razor parses the attribute value as a C# expression for type inference, so
  a literal string is written `Value="@("apple")"`. A typed variable (`Value="@user"`) needs no
  wrapper; this is also why an uncontrolled root has to say `TItem="string"` explicitly.
- A value-bearing part with no `Value` of its own cannot infer `TItem`, so write it explicitly:
  `<ComboboxValue TItem="User" />`, or `<NavigationMenuItem TItem="string">` when the item has no
  value.
- `ToStringFunc` turns a value into text where the DOM still needs a string (the hidden native
  `<select>` in `Select`, the input and filter in `Combobox`); it defaults to `ToString()`.
- `Combobox.OnCreate` maps typed text to a `TItem` for `Creatable`; `Select.ValueFactory` maps the
  hidden native select's text back to `TItem` for plain-form posts.
- For a value type use a nullable type (`TItem="int?"` or `Guid?`) so "nothing selected" can be
  represented.
- `NavigationMenuItem.Value` is required when `NavigationMenu` uses a non-string `TItem`; a string
  menu still generates an id when the value is omitted (with `TItem="string"` on the item). `null`
  (or the old `""`) means closed.
### Declarative items

Every value family also accepts `Items` as an alternative to the manual item children. The
`ItemTemplate`/`ContentTemplate` render fragments and `ItemDisabled` selector are optional; the
default label comes from `ToStringFunc` (or `ToString()`).

```razor
<Select Items="_users" ItemTemplate="u => @u.Name" @bind-Value="_user" Placeholder="Select a user" />

<Combobox Items="_users" ToStringFunc="u => u.Name" ItemTemplate="u => @u.Name"
          @bind-Value="_user" Placeholder="Search a user..." />

<RadioGroup Items="_options" ItemTemplate="o => @o.Label" @bind-Value="_option" />

<Tabs Items="_tabs" ItemTemplate="t => @t.Title" ContentTemplate="t => @t.Body" />

<Accordion Items="_faqs" ItemTemplate="f => @f.Question" ContentTemplate="f => @f.Answer" />

<NavigationMenu Items="_sections" ItemTemplate="s => @s.Title" ContentTemplate="s => @s.Body" />
```

- With `Items` set, the manual children of the same list are ignored. Leave `Items` unset to keep
  the original `<SelectItem>` / `<TabsTrigger>` / `<AccordionItem>` markup.
- `Select` and `Combobox` still render the default trigger/input/content shell when `ChildContent`
  is empty; pass a custom shell if you need custom trigger or panel classes.
- `Tabs` and `NavigationMenu` render a default list when `ChildContent` is empty; a custom
  `<TabsList />` or `<NavigationMenuList />` still works and receives the generated items.
- `ContentTemplate` is used by `Tabs`, `Accordion` and `NavigationMenu`; `ItemTemplate` is the
  visible trigger/label for every family.

### Icon libraries

shadcn/ui can generate a component for five icon libraries. The port ships the same five sets —
Lucide, Tabler, Hugeicons, Phosphor and Remixicon — for every glyph its components render. Wrap a
subtree in a provider to switch:

```razor
<IconLibraryProvider Library="ShadcnIconLibrary.Phosphor">
    <Select TItem="string">…</Select>
</IconLibraryProvider>
```

`ShadcnIconData.g.cs` is generated from the upstream packages by `scripts/download-icons.ps1` (the
exact versions are pinned there) and `scripts/build-icon-data.mjs`; the glyph slots are
`ShadcnGlyph` (chevrons, check, x, search, status icons, …), so a component never hard-codes a
library. The Create builder's icon picker switches the same provider in its preview.

Any other icon package plugs into the same switch through `IShadcnIconSet` — a provider parameter,
not a fork of the library:

```csharp
public sealed class MyIconSet : IShadcnIconSet
{
    public string Name => "my-icons";
    public string DefaultSize => "16";
    public string? GetClassName(string glyph) => "my-icon";
    public bool TryGet(string glyph, [NotNullWhen(true)] out ShadcnGlyphData? data) => …;
}
```

```razor
<IconLibraryProvider Set="MyIconSet.Instance">
    <ShadcnIcon Name="chevron-down" />   @* any slot name, resolved by the selected set *@
    <ChevronDownIcon />                  @* the same glyph through a typed wrapper *@
</IconLibraryProvider>
```

A set only has to implement the slots it changes: a name it does not have resolves to Lucide, the
same per-glyph fallback the shadcn/ui docs use. `TryGet` takes the kebab-case slot name
(`chevron-down`, `circle-check`), and every glyph carries its own `viewBox`, `fill`/`stroke` and
inner markup, so a custom set is not restricted to stroke icons on a 24×24 grid. `<ShadcnIcon
Name="…">` renders by name from whatever set is in scope; a name no set knows renders an empty
`<svg>` rather than throwing.

The five built-in sets carry their **whole** glyph library, in one package per set, so a name
outside the slot table resolves the way that package spells it. Install only the sets you render by
name:

```xml
<PackageReference Include="DB.Blazor.ShadcnUI.Icons.Lucide" Version="0.6.0" />
```

```razor
<IconLibraryProvider Set="ShadcnLucideIcons.All">
    <ShadcnIcon Name="activity" Size="16" />   @* Lucide's own name; the slots still resolve *@
    <ChevronDownIcon />                        @* the normalized slot, same glyph *@
</IconLibraryProvider>

<IconLibraryProvider Set="ShadcnTablerIcons.All">
    <ShadcnIcon Name="dots" Size="16" />       @* Tabler's own name for `more-horizontal` *@
</IconLibraryProvider>

<IconLibraryProvider Set="ShadcnPhosphorIcons.All">
    <ShadcnIcon Name="acorn" Size="16" />      @* Phosphor: `acorn`, `caret-down`, … *@
</IconLibraryProvider>
```

`Library="ShadcnIconLibrary.Tabler"` still works without a package: it selects the port's own glyph
table, which is what the components themselves render (the slots). Names are matched ignoring
separators and case (`search-line`, `SearchLine`), and the slot table wins where both exist, so
components keep rendering the same glyph in every set. A free-form name needs its set's package;
without one, `Name="activity"` renders an empty `<svg>`.

| package | glyphs | embedded, deflated |
| --- | --- | --- |
| `DB.Blazor.ShadcnUI` (core) | the 20 slots the components render | — |
| `…Icons.Lucide` | 1 548 | 69 KB |
| `…Icons.Tabler` | 4 964 | 226 KB |
| `…Icons.Hugeicons` | 4 559 | 993 KB |
| `…Icons.Phosphor` | 1 512 | 189 KB |
| `…Icons.Remixicon` | 3 135 | 451 KB |

A package's data is parsed lazily: the set is decompressed on the first lookup of a name the slot
table does not have, so an app that only renders component glyphs never pays for it.
`scripts/download-icons.ps1 -Full` + `scripts/build-icon-libraries.mjs` regenerate the resources
(`src/DB.Blazor.ShadcnUI.Icons.*/Resources/*.dat`) and the shared attribute table.

## How the React contract maps to Blazor

| shadcn/ui (React) | DB.Blazor.ShadcnUI |
| --- | --- |
| `className` | `Class` (Blazor binds `class="…"` to it), merged with `cn()` — a port of `clsx` + `tailwind-merge` |
| `variant` / `size` props | `ButtonVariant` / `ButtonSize` enums, rendered as `data-variant` / `data-size` |
| React context (`DialogContext`, `TabsContext`, …) | `CascadingValue` of the root component |
| `asChild` + `<Slot>` | the renderless-trigger pattern below; components whose `asChild` renders a link take `Href` instead (`BubbleContent`, `Marker`, `AttachmentTrigger`, `SidebarMenuButton`, `NavigationMenuLink`) |
| Portals (`DialogPortal`, `Popover` portal) | a `data-slot="…-portal"` wrapper rendered in place; panels are `position: fixed` |
| Radix behaviour | `js/dp-shadcn.js` (source) -> `wwwroot/dp-shadcn.js` (shipped): focus trap, Escape, scroll lock, outside click, placement, menu keys, navigation-menu viewport; plus `dp-carousel.js`, `dp-resizable.js` and `dp-message-scroller.js` for their own pointer/scroll engines |
| `onValueChange` / `onCheckedChange` | `ValueChanged` / `CheckedChanged`, so `@bind-Value` / `@bind-Checked` work |
| `uncontrolled` + `defaultValue` | `DefaultValue` / `DefaultOpen` (+ controlled `Value`/`Open`) |

### Triggers are renderless

React's `<DialogTrigger asChild>` clones the child and attaches the handler. Blazor cannot attach a
handler to a child's root element, so a trigger renders a wrapper with the `contents` utility and
forwards the event:

```razor
<Dialog>
    <DialogTrigger><Button>Edit profile</Button></DialogTrigger>
    <DialogContent>…</DialogContent>
</Dialog>
```

There is no second `<button>` (which would be invalid HTML inside a button), the markup stays
semantic, and clicks/keyboard activation of the inner control bubble to the wrapper. The trade-off:
`aria-expanded`/`aria-haspopup` live on the wrapper, not on the consumer's button.

### Deviations from shadcn/ui

1. **No portal element in `<body>`.** Panels render where the component is placed (`position: fixed`
   with a fixed z-index). A parent with `transform`, `filter` or `contain: paint` creates a
   containing block and will offset a fixed panel.
2. **Exit animations play.** Closing is two-phase: the root keeps the panel mounted with
   `data-state="closed"` for one animation window (100 ms for popovers, menus and dialogs, 200 ms
   for sheets and drawers) so `animate-out`,
   `fade-out-0`, `zoom-out-95` and `slide-out-to-*` run, then removes it — the lifecycle Radix
   gets from Presence.
3. **`asChild` has no equivalent.** `Button` always renders a native `<button>` (as it does in
   React without `asChild`); for a link, put `ButtonVariants.Get(...)` on an `<a>`, which is what
   the shadcn docs recommend for `<a>` elements. Triggers are the one place where the child element
   needs the handler, so they render a `contents` wrapper instead of cloning it.
4. **Accordion height** is measured by the same mechanism Radix uses
   (`--radix-accordion-content-height`), so the CSS transition and the class list are identical.
5. **Tooltip arrow** is the same SVG triangle Radix renders; its tip is anchored with `data-side`
   instead of Radix's popper transform.
6. **`Command` collides with a deprecated HTML element.** `<command>` is a void element in Razor's
   parser, so the root must be written fully qualified:
   `<DB.Blazor.ShadcnUI.Components.Command>` (the other `Command*` components need no prefix).
7. Every registry family is ported, including the ones upstream builds on third-party packages
   (`Calendar`/`DatePicker`, `Carousel`, `Resizable`, `NavigationMenu`, `DataTable`, `Chart`,
   `Typography` and the AI elements). Those packages are not shipped; each component's docs page
   describes its replacement and the remaining scope boundaries.

## Demo site

`samples/DB.Blazor.ShadcnUI.Demo` is a copy of the ui.shadcn.com documentation site: the same header,
sidebar, "Preview / Code" cards, component pages, examples and copy, built from the ported
components. Every example card has upstream's Preview/Code toggle: the Code side shows the example's
Razor source in a highlighted `CodeBlock` (generated by `scripts/port-example-cards.mjs`). Every
component page ends in the **API Reference** section Radzen-style: one table of parameters (name,
type, default, description), one of events and the component's own design notes, read at runtime
from the shipped assembly — reflection for the members, the library's XML documentation for the
prose — so the tables cannot drift from the code. A right-hand **On This Page** rail lists the
rendered sections of every docs page (built from the DOM by `wwwroot/docs-rail.js` in the demo
project). The
sidebar keeps upstream's documentation groups: **Components** (the registry families),
**Charts** (the chart gallery), **Graph** (the mdxcn text figures) and **AI Elements** (the 21
agentic-interface patterns from `content/docs/ai-elements`), plus the AI Elements index. `/blocks`
lists the ported blocks in the upstream interactive BlockViewer (live iframe, Preview/Code, device
widths, open/refresh, copy command) and the three internal preview compositions: the 30 shadcn
registry blocks, 30 marketing sections, 15 metrics cards, 5 form layouts and 7 onboarding flows.
`/docs/charts/{type}` is the chart gallery with all 70 upstream
examples, and `/docs/graph/{slug}` the glyph graphs; `/typeset` is the
upstream typeset builder (five content fixtures, font/rhythm pickers, live iframe preview, history,
shuffle, preset CSS and the Blazor install prompt); `/create` is the design-system builder (style,
base color, theme, chart color, fonts, icon library, radius, menu color/accent, live preview,
undo/redo, random/reset, preset codes and a real Blazor preset/CSS/Razor output); and
`/docs` plus the guide pages cover Getting Started (Server/WASM/MAUI), Introduction, Theming, Typeset,
Dark Mode, RTL, Parameter Parity (the 0.6.0 contracts in one live page), scroll-fade and shimmer. `/` is the
ui.shadcn.com landing page - the hero and the five-column card collage (dashboard cards, charts,
forms, menus) rebuilt from the ported components, with no docs sidebar.
`samples/DB.Blazor.ShadcnUI.Demo/wwwroot/docs.css` is a demo-only Tailwind bundle
(`styles/docs.css` = the library source + the demo pages), because the docs examples use utilities
(`w-56`, `max-w-sm`, `text-right`, …) that the library itself never emits.

```powershell
dotnet run --project samples/DB.Blazor.ShadcnUI.Demo   # http://localhost:5199
```

## Styling contract

* Every component part renders its preset class (`cn-button`, `cn-card-header`, `cn-dialog-content`,
  …). Sizes, colors, spacing and state styling come from the active `.style-<preset> .cn-*` block;
  the C# class list only adds the layout utilities the preset source names. All eight presets ship
  in `dp-shadcn.css`; `<html class="style-nova">` (or `style-luma`, `style-lyra`, `style-maia`,
  `style-mira`, `style-rhea`, `style-sera`, `style-vega`) activates one. The class is required:
  without it the components render unstyled markup.
* `Class` is merged with `tailwind-merge`, so `Class="px-8"` removes a `px-…` in the component's own
  class list. Consumer utilities also win over the preset's `cn-*` CSS, because utilities are
  emitted **unlayered** while the presets are imported into `layer(base)`.
* The shipped `dp-shadcn.css` is Tailwind v4 output: tokens in `oklch`, all eight presets, only the
  utilities the components use, **no preflight** (it would reset the host app). The slice of
  preflight the components need (`border-box`, `border: 0 solid`, form controls inheriting the page
  font, and zero margins on the block text components render — `ItemDescription`,
  `FieldDescription`, `DialogDescription` are real `<p>`s) is scoped to `[data-slot]` subtrees.
* A host that already runs Tailwind can skip `dp-shadcn.css` and point its own build at the library:
  `@source "…/libs/DB.Blazor.ShadcnUI/src/DB.Blazor.ShadcnUI/**/*.razor";` plus `styles/style-nova.css`
  and the tokens from `styles/dp-shadcn.css`.

## Build and test

```powershell
dotnet build DB.Blazor.ShadcnUI.slnx        # library for net10.0 + net11.0, demo, tests
dotnet test tests/DB.Blazor.ShadcnUI.Tests  # 2433 tests (bUnit + xUnit v3)
npx playwright test                       # 490 browser tests (needs a Chromium/Edge channel)
dotnet run --project samples/DB.Blazor.ShadcnUI.Demo   # http://localhost:5199

# Only after changing a component's class list, styles/dp-shadcn.css, styles/style-nova.css or a demo page:
scripts/build-css.ps1 -Install           # npm install once, then both Tailwind v4 builds

# Only after adding, renaming or moving a component folder (updates the docs API families/summaries):
node scripts/build-component-families.mjs
node scripts/build-component-summaries.mjs   # needs a library build for the XML doc file

# Only after changing a browser module in js/: minifies js/*.js -> src/.../wwwroot/dp-*.js
npm run build:js

# Only after adding, renaming or moving a block in src/DB.Blazor.ShadcnUI.Blocks:
node scripts/port-block-code.mjs   # refreshes the Code tab source in the demo

# Optional syntax highlighting used by the demo's code blocks (shiki, bundled with esbuild):
npm run build:highlight                  # -> samples/.../wwwroot/dp-shiki-highlighter.js
```

The generated `wwwroot/dp-shadcn.css` and `wwwroot/dp-*.js` are committed: `dotnet build`,
`dotnet pack` and every NuGet consumer work without Node. The JavaScript sources live in `js/`
(readable, commented) and are shipped minified with `--keep-names`, so stack traces stay usable:
38 modules, 526 KB of source -> 237 KB shipped (−55%).

`CodeBlockContent` renders plain text on its own. Highlighting is an optional bridge: register
`window.DPShadcnCodeBlockHighlighter(code, language)` (or load the library's
`dp-shiki-highlighter.js`, which imports **shiki** — bundle it or provide an import map). The demo
bundles that module with `npm run build:highlight` and loads it from `App.razor`, so every docs Code
and Usage panel is highlighted with shiki's `github-light`/`github-dark` themes; without the bridge
the blocks stay readable plain text. The Code Block page carries the same instructions.

## License

MIT — see [LICENSE](LICENSE).

The ported class strings, markup and tokens come from [shadcn/ui](https://ui.shadcn.com) (MIT),
the inline glyphs from [lucide](https://lucide.dev) (ISC), the marketing sections from
[twblocks](https://github.com/tommyjepsen/twblocks) (MIT) and the application blocks from
[blocks.so](https://github.com/ephraimduncan/blocks) (MIT); the full texts are in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

