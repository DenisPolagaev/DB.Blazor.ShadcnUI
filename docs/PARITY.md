# Parity with shadcn/ui v4

This page is the checklist used while porting and the place to look when a visual difference shows
up. The port targets the **`nova` style preset** of <https://github.com/shadcn-ui/ui>: component
markup and semantic `cn-*` class names are copied from the preset's Registry sources
(`apps/v4/registry/bases/radix/ui/*.tsx`, `apps/v4/registry/styles/style-nova.css`).

## Styling

* Components no longer carry the `new-york-v4` utility list in C#. Each part renders its semantic
  preset class (`cn-button`, `cn-card-header`, `cn-dialog-content`, ...) plus the layout
  utilities the preset source names; sizes, colors, spacing and states live in
  `styles/style-nova.css`, scoped under `.style-nova`.
* `styles/style-nova.css` is the complete upstream preset (all component families and the Base UI `-aria` variants included), not a trimmed slice.
* All eight `styles/style-<preset>.css` files are **byte-identical to their upstream counterparts**.
  They are never edited: no rule is reordered, added or removed, so the cascade (including the order
  in which two semantic tokens on one element win) is exactly the one shadcn/ui ships.
* The stylesheet is only active when the host marks the root element: `<html class="style-nova">`
  (the demo does this in `Components/App.razor`). Tokens are still overridable as before.
* The same `cn-*` contract is shared by every shadcn/ui style, and **all eight presets ship**:
  `styles/style-nova.css`, `style-luma.css`, `style-lyra.css`, `style-maia.css`, `style-mira.css`,
  `style-rhea.css`, `style-sera.css` and `style-vega.css` (verbatim upstream sources, compiled into
  `dp-shadcn.css`). Activate one by putting its class on the root element (`<html class="style-luma">`);
  no component changes. `new-york-v4` remains available in the upstream registry for legacy projects.
* Behaviour, parameters and `data-slot`/`data-state`/`data-variant` markup are unchanged from the
  earlier `new-york-v4` port; the migration is a class-name and stylesheet change.
* The scoped preflight (`styles/dp-shadcn.css`) also zeroes UA margins on block text that components
  render as real paragraphs (`ItemDescription`, `FieldDescription`, `DialogDescription`,
  `SheetDescription`, …). Upstream depends on Tailwind preflight for this; without it every
  description silently gained `1em` above and below and the form spacing drifted.
* The style preset is not the only stylesheet the class lists need. `shadcn/ui` also ships the
  shared `scroll-fade-*` and `shimmer-*` utilities (`packages/shadcn/src/tailwind.css`); the AI
  elements (`Attachment`, `Marker`, `Trace`, `MessageScroller`) and their `@apply` rules use them.
  The port vendors that slice verbatim as `styles/shadcn-utilities.css` (imported by
  `styles/dp-shadcn.css`), so the shimmer and the scroll fades behave exactly like upstream.
  `tailwindcss` 4.3 provides `scrollbar-thin`/`scrollbar-none`/`scrollbar-gutter-stable` itself.


## Animations

The class lists use **`tw-animate-css` 1.4.0 verbatim** (`styles/tw-animate.css`, vendored MIT):
`enter`/`exit`, every `fade-*`/`zoom-*`/`slide-*` utility, the accordion height keyframes and the
caret blink. `animate-spin` and `animate-pulse` come from Tailwind. There are no hand-written
animation utilities in the port, so `duration-*`, `ease-*`, `delay-*` and the fill-mode utilities
behave exactly as in the shadcn/ui source.

Four runtime behaviours make the preset's animation classes run in a Blazor render pipeline:

* **Two-phase closing.** A panel stays mounted with `data-state="closed"` for one animation
  window, then is removed - Radix's Presence. Without it `data-closed:animate-out` never applied:
  the panel went from `open` straight to unmounted.
* **Panels are placed before they animate.** A floating panel is rendered `visibility: hidden`;
  the enter animation is gated on `data-positioned` (set by `dp-shadcn.js` when `left/top` are
  final), and the popup slots opt out of CSS transitions. Without that, the `duration-*` class
  (which is the tw-animate duration source) also enables the browser's default `transition-property:
  all`, so the one-shot `left/top` change glided the panel across the screen (the "menu appears on
  the left and flies" bug in the table actions example). Only the *first* placement hides and
  zeroes the panel: a later reposition (the observer's first report, scroll, resize) moves the
  visible panel in one step instead of hiding and re-showing it, which read as the popup being
  created twice on the first open.
* **The exit end-state is held until the element is removed.** `tw-animate-css` defaults to
  `animation-fill-mode: none`; React drops a closed panel in the same frame its `animate-out`
  ends, the port one frame later (the JS -> .NET render round-trip). Without
  `animation-fill-mode: forwards` on `[data-state="closed"]` panels the popup snapped back to
  `opacity: 1` for that frame - a visible blink right before it disappeared.
* **A panel that is open on the first render does not play its enter animation.** Radix measures
  the content in a layout effect before paint; the port's `syncAccordion` runs after the render.
  Until it has measured, the keyframe target `var(--radix-accordion-content-height, …, auto)`
  resolves to `auto`, which `height` cannot interpolate, so an initially open panel jumped to the
  full height and then replayed the animation. `AccordionContent`/`CollapsibleContent` now render
  `data-no-animate` until the open state actually changes; the CSS keeps such a panel at its
  natural height and suppresses the animation.
* **Panels are out of flow from the first render.** The port has no portal, so a popup is a child
  of its preview/container. Some preset class lists carry `relative`, so between the render and
  the `dp-shadcn.js` measurement the panel was a normal-flow block: it grew the container,
  the container re-centred its content, the trigger jumped (55 px in the docs preview, plus a
  horizontal scrollbar) and the panel was then measured against the moved trigger. Radix and
  Base UI render every popup in a Portal, outside the app layout. The floating slots are
  `position: fixed` from the first render now, so the app never reflows and the trigger never
  moves.

`.cn-menu-translucent` carries `animate-none!` in the upstream preset, which cancels the
`data-open:animate-in` / `data-closed:animate-out` declarations of the dropdown, context, menubar,
combobox and select panels. The port keeps the declaration verbatim - menus behave exactly like
the source; item-aligned Select additionally opts out with
`data-[align-trigger=true]:animate-none`, as in Radix.

Animated components (where the preset does not opt out through `animate-none!`): Accordion (height),
slide-in/out content the vaul port has to animate itself), Popover, Tooltip, HoverCard,
DropdownMenu, ContextMenu, Menubar (fields), Select (popper mode), CommandDialog, Sonner toasts
(enter and exit), InputOTP caret, Spinner and Skeleton, NavigationMenu (viewport zoom + the
`data-motion` slide between items), Collapsible/Trace (height, `syncAccordion`), Carousel
(programmatic snap scrolls), MessageScroller (button translate/scale/opacity and the scroll fade),
Attachment/Marker/Trace shimmer.

## Markup

* Every component renders the same `data-slot` names as the React original: `button`, `badge`,
  `card`, `card-header`, `card-title`, `card-description`, `card-action`, `card-content`,
  `card-footer`, `alert`, `alert-title`, `alert-description`, `alert-action`, `avatar`, `avatar-image`,
  `avatar-fallback`, `avatar-badge`, `avatar-group`, `avatar-group-count`, `separator`, `skeleton`,
  `progress`, `progress-indicator`, `kbd`, `kbd-group`, `input`, `textarea`, `label`, `checkbox`,
  `checkbox-indicator`, `switch`, `switch-thumb`, `radio-group`, `radio-group-item`,
  `radio-group-indicator`, `native-select`, `native-select-wrapper`, `native-select-icon`,
  `native-select-option`, `native-select-optgroup`, `table-container`, `table`, `table-header`,
  `table-body`, `table-footer`, `table-row`, `table-head`, `table-cell`, `table-caption`, `tabs`,
  `tabs-list`, `tabs-trigger`, `tabs-content`, `accordion`, `accordion-item`, `accordion-trigger`,
  `accordion-content`, `breadcrumb`, `breadcrumb-list`, `breadcrumb-item`, `breadcrumb-link`,
  `breadcrumb-page`, `breadcrumb-separator`, `breadcrumb-ellipsis`, `pagination`,
  `pagination-content`, `pagination-item`, `pagination-link`, `pagination-ellipsis`, `dialog-portal`,
  `dialog-overlay`, `dialog-content`, `dialog-close`, `dialog-header`, `dialog-footer`,
  `dialog-title`, `dialog-description`, `alert-dialog-*` (the same set), `sheet-portal`,
  `sheet-overlay`, `sheet-content`, `sheet-close`, `sheet-header`, `sheet-footer`, `sheet-title`,
  `sheet-description`, `select`, `select-group`, `select-value`, `select-trigger`, `select-content`,
  `select-label`, `select-item`, `select-item-indicator`, `select-separator`,
  `select-scroll-up-button`, `select-scroll-down-button`, `command`, `command-input-wrapper`,
  `command-input-group`, `command-input-icon`, `command-input`, `command-list`, `command-empty`,
  `command-group`, `command-item`, `command-item-indicator`,
  `command-separator`, `command-shortcut`,
  `dropdown-menu-content`, `dropdown-menu-item`, `dropdown-menu-checkbox-item`,
  `dropdown-menu-radio-group`, `dropdown-menu-radio-item`, `dropdown-menu-label`,
  `dropdown-menu-separator`, `dropdown-menu-shortcut`, `dropdown-menu-group`,
  `dropdown-menu-sub-trigger`, `dropdown-menu-sub-content`, `popover-content`, `popover-header`,
  `popover-title`, `popover-description`, `popover-anchor`, `tooltip-content`, `tooltip-arrow`.
* `data-state` is `open`/`closed` on overlays, `checked`/`unchecked` on checkboxes, switches and
  radio items, `active`/`inactive` on tab triggers.
* There is no `Selected` prop on `TableRow` (the React table is plain HTML): pass
  `data-state="selected"` as an attribute, exactly like the shadcn examples do.
* The port exposes no parameters the original does not have. Two-way binding is the one addition —
  `Value`/`ValueChanged`, `Checked`/`CheckedChanged`, `Open`/`OpenChanged` map React's
  `value`/`onValueChange`, `checked`/`onCheckedChange`, `open`/`onOpenChange` onto `@bind-`.
* `data-variant` / `data-size` / `data-orientation` / `data-inset` / `data-side` carry the same
  values as the React original.
* `SelectContent` stays mounted with the `hidden` attribute while the select is closed. Radix keeps
  the items in a detached document fragment for the same reason: `SelectValue` and the hidden
  native `<select>` need the item text and values before the list has ever been opened.
* `Command` shares its name with the deprecated HTML void element `<command>`, so Razor requires the
  fully qualified root tag `<DB.Blazor.ShadcnUI.Components.Command>`; the other `Command*` components
  need no prefix.
* Command filtering is case-insensitive substring matching; cmdk ranks with its `command-score` fuzzy
  matcher, so ordering of partial matches can differ.

## Variants (C# → shadcn value)

| Component | C# | shadcn |
| --- | --- | --- |
| `Button` | `ButtonVariant.Default` | `default` |
| | `.Destructive` / `.Outline` / `.Secondary` / `.Ghost` / `.Link` | same names |
| `Button` size | `ButtonSize.Default`, `.Xs`, `.Sm`, `.Lg`, `.Icon`, `.IconXs`, `.IconSm`, `.IconLg` | `default`, `xs`, `sm`, `lg`, `icon`, `icon-xs`, `icon-sm`, `icon-lg` |
| `Badge` | `BadgeVariant.Default`, `.Secondary`, `.Destructive`, `.Outline`, `.Ghost`, `.Link` | same names |
| `Alert` | `AlertVariant.Default` / `.Destructive` | `default` / `destructive` |
| `Avatar` | `AvatarSize.Default` / `.Sm` / `.Lg` | `default` / `sm` / `lg` |
| `Switch` | `SwitchSize.Default` / `.Sm` | `default` / `sm` |
| `Sheet` | `SheetSide.Top` / `.Right` / `.Bottom` / `.Left` | `top`/`right`/`bottom`/`left` (default `right`) |
| `Tabs` | `ShadcnOrientation.Horizontal` / `.Vertical` | `horizontal` / `vertical` |
| `TabsList` | `TabsListVariant.Default` / `.Line` | `default` / `line` |
| `DropdownMenuItem` | `DropdownMenuItemVariant.Default` / `.Destructive` | `default` / `destructive` |
| `AlertDialogContent` | `AlertDialogContentSize.Default` / `.Small` | `default` / `sm` |
| `Card` | `CardSize.Default` / `.Sm` (`data-size` on `cn-card`) | `default` / `sm` |
| `Item` | `ItemVariant` (`Default`/`Outline`/`Muted`), `ItemSize` (`Default`/`Sm`/`Xs`) | `variant`, `size` |
| `ItemMedia` | `ItemMediaVariant.Default` / `.Icon` / `.Image` | same names |
| `EmptyMedia` | `EmptyMediaVariant.Default` / `.Icon` | same names |
| `Toggle` | `ToggleVariant.Default`/`.Outline`, `ToggleSize.Default`/`.Sm`/`.Lg` | same names |
| `Field` | `FieldOrientation.Vertical`/`.Horizontal`/`.Responsive` | `orientation` |
| `FieldLegend` | `FieldLegendVariant.Legend` / `.Label` | `variant` |
| `InputGroupAddon` | `InputGroupAlign` (`InlineStart`/`InlineEnd`/`BlockStart`/`BlockEnd`) | `align` |
| `InputGroupButton` | `InputGroupButtonSize` (`Xs`/`Sm`/`IconXs`/`IconSm`) | `size` |
| `ToggleGroup` | `Orientation`, `Spacing`, `Variant`, `Size` | `orientation`, `spacing`, `variant`, `size` |
| `ButtonGroup` | `ShadcnOrientation.Horizontal` / `.Vertical` | `orientation` |

## Right-to-left

The preset has no `direction` prop: RTL is the platform behaviour of the `dir` attribute, exactly
as in shadcn/ui. Put `dir="rtl"` on `<html>` (or any ancestor) and pass `dir` as a DOM attribute
through `AdditionalAttributes` for a local subtree. The stylesheet keys its RTL rules off
`[dir="rtl"]`, and `cn-rtl-flip` mirrors the directional glyphs (breadcrumb separator, submenu
chevrons, pagination arrows).

## Icon libraries

shadcn/ui can generate components for Lucide, Tabler, Hugeicons, Phosphor and Remixicon. The port
ships the same five sets for every glyph its components render and switches them with a provider,
mirroring the generated `IconPlaceholder`:

```razor
<IconLibraryProvider Library="ShadcnIconLibrary.Tabler">
    <Select>…</Select>
</IconLibraryProvider>
```

`ShadcnGlyph` names the glyph slots; `ShadcnIconData.g.cs` holds the verbatim SVG viewport,
attributes and inner markup for each `(library, glyph)` pair. The table is regenerated with
`scripts/download-icons.ps1` (pinned upstream package versions) and
`scripts/build-icon-data.mjs`; no component hard-codes a library. The pins are the versions the v4
`pnpm-lock.yaml` resolves - `lucide-react` 0.474.0, `@tabler/icons-react` 3.34.1,
`@hugeicons/core-free-icons` 1.2.1, `@phosphor-icons/react` 2.1.10, `@remixicon/react` 4.7.0 -
via the wrapper-free packages that carry the same assets (`lucide-static` 0.473.0, whose SVGs are
identical to 0.474.0 for every glyph the port renders, `@tabler/icons` 3.34.1,
`remixicon` 4.7.0, `@phosphor-icons/core` 2.1.1). The generated attributes match each upstream
renderer: Lucide/Tabler/Hugeicons at `stroke-width="2"` (shadcn's Hugeicons usage template passes
`strokeWidth={2}` over every glyph, so the baked-in 1.5 is overridden), with Hugeicons carrying its
linecap/linejoin on the glyphs rather than on the `<svg>`; Phosphor/Remixicon are filled at
`fill="currentColor"`.

The `<svg>` itself carries what the upstream component emits: `width`/`height` (24, `1em` for
Phosphor - `ShadcnIcon.Size` overrides it), the source `viewBox`, the fill/stroke attributes and the
library's own class list (`lucide lucide-<name>`, `tabler-icon tabler-icon-<name>`, `remixicon`;
Hugeicons and Phosphor add none) merged with the caller's `Class`. Sizing in components still comes
from the stylesheet (`[&_svg:not([class*='size-'])]:size-4`), exactly as upstream, so the rendered
class list never conflicts with it. The port also marks its icons
`aria-hidden="true" focusable="false"`: they are decorative, and the upstream components leave that
to the caller.

## Designer pages (demo)

The demo ports the two upstream builders as real pages, not mockups:

* `/typeset` - the typeset builder: the five content fixtures (docs/chat/article/changelog/notes),
  body/heading/mono pickers, measure, size, leading and flow, a live iframe preview,
  history/undo/redo, shuffle, reset, keyboard shortcuts, URL state, the `typeset.css`
  download/copy endpoint and the Blazor install prompt.
* `/create` - the design-system builder: style, base color, theme, chart color, fonts, icon library,
  radius, menu color and accent, live preview (three preview compositions, light/dark), undo/redo,
  random, reset, share, open/copy preset codes, and a real Blazor output (preset code, CSS tokens,
  `App.razor`/`index.html`/MAUI snippets). The preset codec is `PresetCodec` in the library and is
  byte-compatible with the upstream `@shadcn/registry` wire format.

Both pages generate Blazor-usable output (there is no React scaffolding command in the port) and live in
the demo client like their upstream routes; `PresetCodec` is the only piece kept in the library, because
the preset wire format is reusable outside the builder.

## Behaviour

| Behaviour | Radix | DB.Blazor.ShadcnUI |
| --- | --- | --- |
| Dialog/Sheet/AlertDialog focus trap | yes | yes (`dp-shadcn.js`), Tab/Shift+Tab cycle, focus restored to the trigger |
| Escape closes modals | yes | yes, topmost modal only |
| Body scroll lock | yes | yes, with scrollbar-gutter compensation, shared by every open modal |
| Overlay click closes dialog | yes | yes (`CloseOnInteractOutside`, on by default; alert dialogs never) |
| Popover/dropdown outside click | yes | yes (pointerdown, trigger excluded so the toggle works) |
| Menu keyboard navigation | Arrow/Home/End, roving focus | yes (ArrowUp/Down/Home/End, Enter/Space activate) |
| Menu typeahead | typing jumps to the next item whose text matches | yes, in `dp-shadcn.js` for dropdown/context/menubar menus |
| Submenu keyboard | ArrowRight opens and focuses the submenu, ArrowLeft returns | yes, for dropdown, context-menu and menubar submenus |
| Context menu placement | at the pointer, clamped to the viewport | yes (`position: fixed`, clamped by `clampFixedPanel`) |
| Menubar | one menu open at a time; moving across triggers switches it | yes, plus ArrowLeft/ArrowRight between triggers |
| Hover triggers | tooltip/hover card open from the real control | yes, JS binds pointer/focus on the child because the trigger wrapper is a `contents` box |
| Select listbox | Arrow/Home/End, typeahead, selected item focused on open, Escape/Tab handling | yes (the same keys plus closed-trigger typeahead; Tab is kept inside the open list like Radix) |
| InputGroup addon click | focuses the group's input/textarea unless a nested button was clicked | yes (`dp-shadcn.js` `bindInputGroupAddon`) |
| Select placement | `item-aligned` (default) or `popper` | both; item-aligned overlays the list on the trigger so the checked item lines up with it |
| Command filtering | cmdk filters items by value/keywords as you type, hides empty groups and shows `CommandEmpty` | same, client-side in `dp-shadcn.js` (`data-value`/`data-keywords`, falling back to the item text) |
| Command keyboard | Arrow/Home/End/PageUp/PageDown, Enter chooses | same; `Loop` wraps the selection |
| CommandDialog hotkey | not part of cmdk: the docs example binds a key itself | open it from your own key handler with `@bind-Open`; the component registers no global listener |
| Tabs keyboard navigation | Arrow/Home/End, roving tabindex | yes, including skipping disabled tabs, wrap-around |
| RadioGroup keyboard | Arrow/Home/End selects and moves focus; roving tabindex | yes, skipping disabled items, wrap-around |
| Combobox filtering | type-to-filter, Arrow/Home/End, Enter selects, Escape closes | yes; case-insensitive substring filter. A group whose items are all filtered out is hidden with its label and separator. ArrowDown/ArrowUp open the popup and highlight the first item |
| Combobox input text | cleared when the popup opens (the list is never pre-filtered by a selection); the selected label is shown while closed | same; the filter snapshot is kept while the popup plays its exit animation so the list does not re-expand under the pointer |
| Combobox focus after close | the popup returns focus to the input without reopening the list | same: `OpenFromFocusAsync` ignores the focus the close itself produces (otherwise the panel remounted in the frame it was unmounted, a visible flicker) |
| Accordion | single/multiple + `collapsible` | `AccordionType.Single`/`.Multiple` + `Collapsible` |
| Slider | one or more thumbs; dragging picks the closest thumb | same: `Value` (single) or `Values` (multiple), each thumb is `role="slider"` with its own `aria-valuenow`, and a drag moves only the picked thumb |
| InputOTP selection | each slot covers one character; typing replaces it instead of appending | same: `dp-shadcn.js` normalises the caret to a whole slot and routes the replacement through Blazor |
| Accordion animation | measures the content, animates `height` | same: `syncAccordion` measures `scrollHeight` into `--radix-accordion-content-height`, the CSS transitions `height` |
| Tooltip delay | provider `delayDuration` | `TooltipProvider DelayDuration` (0 by default, as in shadcn v4) |
| Tooltip stays open while hovered | yes | yes — the JS bridge keeps it open while the pointer is inside the content, and re-measures the arrow/placement |
| Submenu opens on hover | yes | yes with a 150 ms grace period, plus click |
| `aria-expanded` on the trigger | on the trigger element | on the renderless wrapper (see README) |
| Exit animations | yes | yes — closing is two-phase: the panel stays mounted with `data-state="closed"` for the class list's duration (100 ms), then is removed |

## Components that upstream builds on third-party libraries

These families are ported without the library; the markup/classes still come from the registry
source, the behaviour is reimplemented in C# (and, where the browser must be driven imperatively,
in a dedicated ES module next to `dp-shadcn.js`).

| Family | Upstream dependency | Port |
| --- | --- | --- |
| `Calendar`, `DatePicker` | `react-day-picker` | `DateOnly` grid: single/multiple/range, range swap/restart, hover preview, caption label/dropdown, ISO week numbers, `DisabledDays`, `FromDate`/`ToDate`, keyboard grid (arrows, Home/End, PageUp/PageDown, Shift+arrow). The DayPicker extension points are parameters: `Modifiers` (named predicates rendered as `data-*`/class hooks), the `Format*` formatters, and `DayButton`/`DayContent`/`MonthCaption`/`Chevron`/`WeekNumber` render fragments. `DatePicker` is composed in the docs from `Popover` + `Calendar`, as upstream documents it |
| `Carousel` | `embla-carousel` | CSS scroll-snap + `dp-carousel.js`: prev/next/scrollTo, `Align`, `SlidesToScroll`, active snap, `canScroll*`, RTL, and embla's options — `Loop` (cloned sets on both sides and a seam recentre), `DragFree`, `Duration`, `SkipSnaps`, `ContainScroll` — plus the autoplay plugin (`AutoPlay`, `AutoPlayDelay`, `StopAutoPlayOnInteraction`, `StopAutoPlayOnMouseEnter`) |
| `Resizable` | `react-resizable-panels` | `flex-grow` panels + `dp-resizable.js` (pointer capture, min/max, collapsible, double-click reset, keyboard ±1 %/±10 %) |
| `Chart` | `recharts` | own SVG engine: band scale, nice ticks, grouped/stacked bars, line/area, pie/donut, radar and radial primitives, hover bands, cursor, tooltip/legend with the `chart.tsx` markup; `ChartConfig` → `--color-*` for light and `.dark`, and the container is measured so the chart scales with its box |
| `DataTable` | `@tanstack/react-table` | generic `DataTable<TItem>` over the `Table` primitives: multi-column sorting, global filter, text and faceted column filters, pagination, row selection (tri-state), column visibility, pinning and drag reorder, grouping, row expansion, and the manual (server-side) sorting/filtering/pagination modes |
| `MessageScroller` | `@shadcn/react/message-scroller` | C# + `dp-message-scroller.js`: open at end/anchor/start, autoscroll only while at the bottom, release on scroll-up, the tail spacer reserved by anchored jumps, first-visible-row preservation on prepend, queued `scrollToMessage` until the row mounts, visibility store (`CurrentAnchorId`/`VisibleMessageIds`), `data-active` button, `data-autoscrolling`/`data-pending-scroll` |
| `Questionnaire` | `@shadcn/react/questionnaire` | C# form state machine: declarative children or the `Items` collection, item registry, current/first/last, answered/skipped/invalid, radio/checkbox choices, freeform input, shortcuts, validation, progress, arrow-key roving focus across the actions, `Submitted` answers |
| `Typography` | — (classes only) | `TypographyVariants` with the verbatim class strings; no components, exactly like upstream |
| `Direction` | `radix-ui` | `DirectionProvider`: cascading `ShadcnDirection` + `dir` on a `contents` wrapper |

`dp-carousel.js`, `dp-resizable.js` and `dp-message-scroller.js` are separate modules imported by
their own components; `dp-shadcn.js` remains the single overlay/keyboard module and also carries
`syncNavigationMenu` (viewport sizing + indicator placement).

## Known gaps (next iterations)

The gaps closed in the latest pass (each one now has bUnit and Playwright coverage) are no longer
listed here: `CodeBlock`, the carousel/embla options and autoplay plugin, DayPicker's
modifiers/formatters/component overrides, the chart's responsive container and pie/radar/radial
primitives, the data-table column facets/grouping/pinning/reorder and manual modes, the questionnaire
`Items` collection and action roving focus, the message-scroller tail spacer/prepend/queued scroll/
visibility store, menu typeahead, multi-thumb sliders, InputOTP slot replacement and combobox empty
groups.

What remains is a deliberate scope boundary rather than a missing behaviour:

* `CodeBlock` highlighting is an optional bridge. `CodeBlockContent Language="ts"` asks
  `window.DPShadcnCodeBlockHighlighter` (or the optional `wwwroot/dp-shiki-highlighter.js`, which
  imports the same **shiki** the React docs use); without a connected highlighter the block renders
  the original plain text, exactly like a server-rendered `<pre>`. The demo bundles that bridge with
  `npm run build:highlight` and loads it in `App.razor`, so every docs Code/Usage panel — including
  the AI component pages — is tokenised; the Code Block page and the README document the setup.
* `Carousel` is still scroll-snap driven rather than embla's pointer physics. The options and the
  autoplay plugin behave like upstream, and `Loop` clones a full slide set on both sides with a seam
  recentre, but a drag beyond a snap point feels like native scrolling, not embla's rubber band.
* `Calendar` covers the Gregorian calendar only. `Modifiers`, the `Format*` formatters and the
  `DayButton`/`DayContent`/`MonthCaption`/`Chevron`/`WeekNumber` overrides are parameters; Persian
  and Hijri calendars would need their own month/era model.
* `Chart` has no Recharts API surface: the series are typed component parameters instead of
  `dataKey`/`tickFormatter` props, tooltips are HTML inside the container rather than an SVG
  overlay, and the `.recharts-*` selector utilities stay inert for class-list fidelity.
* `Chart.DefaultIndex` / `ChartTooltip.DefaultIndex` keep Recharts' meaning (the category, slice or
  angle the chart shows while the pointer is over it), but nothing is drawn at rest: the tooltip,
  the cursor line and the active mark appear on hover or focus, so a page of charts is quiet until
  the reader touches one.
* `DataTable` is the port's own component (upstream's Data Table is a recipe on TanStack Table). The
  manual modes delegate sorting/filtering/pagination to the consumer, so there is no `getSortedRowModel`
  equivalent to compose.
* `Questionnaire` exposes answers through `QuestionnaireAnswers` instead of `FormData`, and its item
  registry is the C# equivalent of the primitive's context rather than a public API.
* `MessageScroller` mirrors the primitive's documented contract (default position, autoscroll/release,
  spacer, prepend, queued jump, visibility store); the private store internals are not reproduced.
* The AI Elements section ports the 21 upstream patterns (`content/docs/ai-elements/radix/*.mdx`) as
  documentation built from the same components: prose, Usage, section previews and highlighted code
  snippets. The upstream demo scripts simulate streaming through `useChat`; the port renders the
  completed visible state and keeps the user-driven interactions (expand/collapse, tabs, menus, tool
  approval, hover cards). The React-only "Installation" (`npx shadcn add`) and "Migrating from AI SDK
  Elements" sections are omitted, like the component pages.
* The Blocks section ports the 27 catalogued blocks (`registry/bases/radix/blocks`): the 16 sidebars,
  5 logins, 5 signups and `dashboard-01`, plus the three internal theme-gallery previews
  (`preview`, `preview-02`, `preview-03`). Each block is a full-page composition at
  `/blocks/{slug}`; the gallery uses the upstream BlockViewer: a live, interactive iframe of the
  block page, Preview/Code tabs over a file list with the ported Razor source, the
  100 %/60 %/30 % device widths, open-in-new-tab, refresh and the copy-command action.
  `preview-02` uses an inline SVG QR code (no `react-qr-code`), and its six columns drop upstream's
  `content-visibility`/`contain-intrinsic-size` perf hints because Blazor has no portal and those
  hints made the fixed Select panels stack under later columns.
* The docs guides port Introduction (`/docs`), Getting Started (`/docs/installation`), Theming,
  Typeset, Dark Mode, RTL, and the `scroll-fade`/`shimmer` utilities. The CLI/registry/changelog pages
  describe the Node distribution of shadcn/ui and are not part of this port.
* The chart gallery (`registry/new-york-v4/charts`) is ported: 70 examples across area, bar, line,
  pie, radar, radial and tooltip at `/docs/charts/{type}`, each with upstream's Preview/Code toggle and
  the example's Razor source. The SVG engine was extended to cover Recharts' gradients, stacking,
  curves, dots/custom dots, per-datum colors, labels/label lists, active bar/pie shapes, horizontal
  and negative bars, legends, tooltips, radar grids/radius axes and radial rings/text. Pie and radial
  angles use Recharts' convention (`startAngle` 0 at three o'clock, counter-clockwise), radial data
  rows start at the innermost ring, the bars use Recharts' 10 % category gap / four-pixel bar gap,
  the value axis mirrors `getNiceTickValues`, and the `/docs/charts` gallery uses the upstream blue
  chart palette (every other page keeps the neutral preset). Known deltas: replaying Recharts'
  negative radar `margin`s and radial `cornerRadius` is not modelled; tooltip `labelKey` is
  expressed through the payload label. Every component example is a `DocExample` card
  with the upstream Preview/Code toggle; the shown code is the example's own Razor markup (generated
  into `Docs/ExampleCode.cs` by `scripts/port-example-cards.mjs`), highlighted by the same optional
  shiki bridge.
* The Graph family (`mdxcn`, MIT) is ported as text figures: `Graph` plus 34 `Graph*` components
  (spark, heatmap, waterfall, funnel, waffle, slope, uptime, diff, invoice, bars, stack, compare,
  matrix, plot, rank, score, kpi, stat, meter, bullet, cells, check, activity, calendar, timeline,
  gantt, tree, flow, table, sheet, spec, board, countdown, timer). They share the `--graph-*` tokens
  and the dashed `graph-frame`/`graph-rule` utilities; data is typed (`Values`, `Rows`, `Items`), not
  parsed from MDX children, and the reveal motion is CSS so the figures are in the first HTML
  response. The MDX/YAML adapters (`graph-comark`, `graph-knap`) are intentionally not ported.
* The third-party wrappers themselves (`react-day-picker`, `embla-carousel`, `react-resizable-panels`,
  `recharts`, `@tanstack/react-table`, `@shadcn/react/*`) are intentionally not shipped.

## Automated parity check

`scripts/check-parity.ps1 -ReferenceDir <dir with the preset *.tsx>` compares the preset's semantic
`cn-*` tokens against the ported sources in both directions:

* every `cn-*` token the preset names must appear somewhere in the port (a missing
  `cn-alert-dialog-action` is a real omission, not a layout choice);
* every `cn-*` token a component uses must be named by its own preset source (an unknown `cn-*`
  class is usually a typo), with an allowlist for the tokens the preset stylesheet provides for a
  component whose source writes utilities directly (`cn-separator` and its orientation classes).

The utility classes themselves are no longer compared: they moved into `styles/style-nova.css`, so
the port's C# only carries the semantic class and the layout utilities the preset source names.

`scripts/check-examples.mjs <dir with the upstream *-example.tsx>` compares the documentation
examples: for every component it lists the upstream `<Example title="…">` entries and the page's
`.docs-example-title` headings, so a missing demo (or a renamed one) shows up as
`missing N -> Title | Title`. The current state is 457 upstream examples, 0 missing titles on the
ported pages; the only upstream source without a docs page is `component-example.tsx`, which has no
component page upstream either.

Last run: 65 components, 0 missing tokens, 0 unknown tokens.



