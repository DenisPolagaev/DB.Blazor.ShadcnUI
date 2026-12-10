---
name: db-shadcn-blazor
description: Manages DB.Blazor.ShadcnUI components in Blazor projects — adding, searching, fixing, theming and composing UI with the shadcn/ui API for Blazor. Applies when a project references DB.Blazor.ShadcnUI, imports DB.Blazor.ShadcnUI.Components, or asks for shadcn/ui in Blazor, a theme preset (nova, luma, lyra, maia, mira, rhea, sera, vega), the page builder, blocks or the icon packages.
user-invocable: false
allowed-tools: Bash(dotnet add *), Bash(dotnet build *), Bash(dotnet run *), Bash(dotnet publish *)
---

# DB.Blazor.ShadcnUI

[shadcn/ui](https://ui.shadcn.com) for Blazor Server, WebAssembly and MAUI Blazor. The components
are Razor components with the same names, variants, `data-slot` markup and CSS tokens as the React
original. They ship as NuGet packages — there is no React, no npm runtime and no code-generation
step.

> **Use the MCP server when it is available.** It exposes the actual parameter list, defaults and
> complete Razor examples of every component. Call `get_project_registries` first, then
> `search_items_in_registries`, `view_items_in_registries` and
> `get_item_examples_from_registries`. Without MCP, read the documentation site and the XML docs in
> the package.

## Principles

1. **Use existing components first.** The library already has almost every shadcn/ui family,
   including blocks, charts, AI elements and editors. Search before writing custom markup.
2. **Compose, don't reinvent.** Settings page = `Tabs` + `Card` + `FieldGroup`. Dashboard =
   `Sidebar` + `Card` + `Chart` + `DataTable`. Login = `Card` + `FieldGroup` + `Button`.
3. **Use built-in variants before custom styles.** `Variant="ButtonVariant.Outline"`,
   `Size="ButtonSize.Sm"`, `BadgeVariant.Secondary`.
4. **Use semantic tokens.** `bg-background`, `text-muted-foreground`, `border-border` — never raw
   `bg-blue-500` or inline colors.
5. **Keep the project's hosting model.** Components work in Server, WebAssembly and MAUI. Do not
   add JavaScript-only workarounds when a component already handles the interaction.

## Project context

Before editing, establish:

- The project's `TargetFramework` (`net10.0`/`net11.0` are supported).
- Whether `DB.Blazor.ShadcnUI` (and `.Blocks`, `.Builder`, icon packages) is referenced.
- Whether `_Imports.razor` contains `@using DB.Blazor.ShadcnUI.Components`.
- Whether the host page links `_content/DB.Blazor.ShadcnUI/dp-shadcn.css` or a preset stylesheet.
- The root preset class (`<html class="style-nova">`) and the current `dark`/`dir` attributes.
- The interactive render mode of the host (`InteractiveServer`, `InteractiveWebAssembly` or
  `InteractiveAuto`).

The MCP tool `get_project_registries` reports all of this as JSON.

## Critical Rules

### Installation → [rules/installation.md](./rules/installation.md)

- **Package first.** `dotnet add package DB.Blazor.ShadcnUI` (and `.Blocks`, `.Builder` or an
  `.Icons.*` package only when used).
- **One namespace import.** Add `@using DB.Blazor.ShadcnUI.Components` to `_Imports.razor`; add
  `@using DB.Blazor.ShadcnUI.Blocks` / `.Builder` / `.Icons` only for those features.
- **Link the stylesheet once.** `_content/DB.Blazor.ShadcnUI/dp-shadcn.css` contains every preset;
  the `style-<preset>` class on `<html>` activates one. The preset files under
  `_content/DB.Blazor.ShadcnUI/presets/` are an alternative.
- **Interactive runtime required.** Static SSR renders the markup but not the interactions; put the
  components under an interactive render mode.

### Razor API, not React props → [rules/razor-vs-react.md](./rules/razor-vs-react.md)

- **`Class`, not `className`.** Every component has a `Class` parameter merged through `Merge`; use
  `Class="..."` on components and `class="..."` on plain HTML.
- **Enum values are C# enums.** `Variant="ButtonVariant.Outline"`, `Size="ButtonSize.Sm"`,
  `Orientation="ShadcnOrientation.Vertical"`, `Align="DropdownMenuAlign.End"` — never the string
  `"outline"` unless the parameter is typed as a string.
- **Two-way binding is `@bind-Value`.** `@bind-Value="_selected"` for `Select`, `Input`,
  `Textarea`, `Switch`, `Checkbox`, `Slider`, `Tabs`, `Accordion` (where applicable).
- **Events are `EventCallback`.** `OnClick="SaveAsync"`, `ValueChanged="..."`; methods may be
  sync or return `Task`.
- **Generic components declare `TItem`.** `<Select TItem="string">`, `<DataTable TItem="Person">`,
  `<Accordion TItem="string">`; the compiler cannot infer it from `ChildContent` alone.
- **Parameters use PascalCase.** `Placeholder`, `Disabled`, `Open`, `DefaultValue`, `Class`,
  `Style`; attributes that are not parameters are splatted (`aria-*`, `data-*`, `id`, `@onclick`).

### Composition → [rules/components.md](./rules/components.md)

- **Items always inside their group.** `SelectItem` → `SelectGroup`; `DropdownMenuItem` →
  `DropdownMenuGroup`; `CommandItem` → `CommandGroup`; `TabsTrigger` → `TabsList`.
- **Overlays always need a title.** `DialogTitle`, `SheetTitle`, `DrawerTitle`,
  `AlertDialogTitle`; use `Class="sr-only"` when it should be visually hidden.
- **Use full Card composition.** `CardHeader` / `CardTitle` / `CardDescription` / `CardContent` /
  `CardFooter`; do not dump everything into `CardContent`.
- **`Avatar` always needs `AvatarFallback`.** The image can fail.
- **Callouts use `Alert`.** Empty states use `Empty`. Loading placeholders use `Skeleton`.
  Separators use `Separator`. Status labels use `Badge`.
- **A `Button` has no `IsLoading`.** Compose `Spinner` + `Disabled` instead.
- **Overlay services need hosts.** `<DialogHost />` and `<Toaster />` once in the layout;
  `AddShadcnDialogs()` in `Program.cs` for the dialog/prompt/confirm services.

### Forms → [rules/forms.md](./rules/forms.md)

- **Forms use `EditForm` + `FieldGroup` + `Field`.** Do not build form layout with raw `div` and
  `space-y-*`.
- **Validation uses the ambient `EditContext`.** `<DataAnnotationsValidator />` or
  `<ShadcnDataAnnotationsValidator />`, `<FieldError For="() => _model.Email" />`; renderless
  validators also exist.
- **Use the right input.** `Input`, `Textarea`, `NativeSelect`, `Select`, `Combobox`, `Checkbox`,
  `RadioGroup`, `Switch`, `InputOTP`, `NumberField`, `PhoneInput`, `DatePicker`, `TimePicker`.
- **Option sets (2–7 choices) use `ToggleGroup`.** Do not loop `Button` with manual active state.
- **Field status uses `data-invalid`/`aria-invalid`.** Set them on the `Field` and the control when
  the validation state is invalid.

### Styling → [rules/styling.md](./rules/styling.md)

- **Spacing uses `gap-*`, not `space-x-*`/`space-y-*`.** `flex flex-col gap-4`.
- **Equal width and height uses `size-*`.** `size-10`, not `w-10 h-10`.
- **Use `truncate`.** Not `overflow-hidden text-ellipsis whitespace-nowrap`.
- **No manual `dark:` color overrides.** Use semantic tokens; `dark` is a class on `<html>`.
- **No manual `z-index` on overlay components.** Dialog, Sheet, Popover, DropdownMenu, Tooltip and
  ContextMenu handle their own stacking.
- **Conditional classes go through a helper.** Build a string with a small local function or switch;
  do not scatter template ternaries.

### Icons → [rules/icons.md](./rules/icons.md)

- **Use `ShadcnIcon` / `LucideIcon`-style components.** Do not paste raw SVG unless the library has
  no matching glyph.
- **Icon packages are opt-in.** `DB.Blazor.ShadcnUI.Icons.Lucide`, `.Tabler`, `.Hugeicons`,
  `.Phosphor`, `.Remixicon`; wrap the subtree in `<IconLibraryProvider Set="...">` and use
  `<ShadcnIcon Name="activity" />`.
- **Icons inside components inherit sizing.** Pass `Class="size-4"` only when the component does
  not size the icon itself.

### Theming → [rules/theming.md](./rules/theming.md)

- **Presets are classes + stylesheets.** `style-nova` … `style-vega`; dark mode is the `dark`
  class; RTL is `dir="rtl"`.
- **Override tokens, not component internals.** `--primary`, `--primary-foreground`, `--radius`,
  `--background`, `--foreground` in the app's CSS.
- **Use `ShadcnThemeProvider` for runtime switching.** `<ShadcnThemeProvider>` around the app;
  `ThemeToggle` for the header. The service persists the preset, mode and contrast in a cookie and
  accepts `?theme=...&mode=...&contrast=...`.
- **Contrast overlays are `data-contrast="more"` and `data-contrast="wcag"`.**

### Chat and AI → [rules/chat.md](./rules/chat.md)

- **Chat composes the primitives.** `MessageScroller` for the scroll container, `Message` for rows,
  `Bubble` for surfaces; never hand-rolled bubbles or a raw scroll div.
- **Attachments use `Attachment`; system notes use `Marker`; activity uses `Trace`.**
- **`MessageScroller` owns scroll behavior.** Do not write custom stick-to-bottom hooks.

### Blocks and builder → [rules/blocks-builder.md](./rules/blocks-builder.md)

- **Blocks are complete pages/sections.** Reference `DB.Blazor.ShadcnUI.Blocks` and import
  `DB.Blazor.ShadcnUI.Blocks`; the block components are named `Sidebar01Block`, `Login01Block`,
  `Hero01Block`, etc.
- **The builder is a JSON page model.** `PageBuilder` edits a tree of blocks/components/layout;
  `PageRenderer` renders the same JSON on a public route. Use `LocalStoragePageStore` or implement
  `IPageStore`.

## Key Patterns

```razor
@* Button: C# enum, not a React string. *@
<Button Variant="ButtonVariant.Outline" Size="ButtonSize.Sm" OnClick="SaveAsync">
    Save
</Button>

@* Two-way binding. *@
<Select TItem="string" @bind-Value="_selected">
    <SelectTrigger>
        <SelectValue Placeholder="Choose a value" />
    </SelectTrigger>
    <SelectContent>
        <SelectGroup>
            <SelectItem Value="@("a")">Option A</SelectItem>
            <SelectItem Value="@("b")">Option B</SelectItem>
        </SelectGroup>
    </SelectContent>
</Select>

@* Card composition. *@
<Card>
    <CardHeader>
        <CardTitle>Team</CardTitle>
        <CardDescription>Manage your team members.</CardDescription>
    </CardHeader>
    <CardContent>
        <Input Placeholder="Search..." @bind-Value="_query" />
    </CardContent>
    <CardFooter>
        <Button OnClick="InviteAsync">Invite</Button>
    </CardFooter>
</Card>

@* Form field with validation. *@
<EditForm Model="_model" OnValidSubmit="SubmitAsync">
    <DataAnnotationsValidator />
    <FieldGroup>
        <Field>
            <FieldLabel For="email">Email</FieldLabel>
            <Input Id="email" @bind-Value="_model.Email" />
            <FieldDescription>We will never share it.</FieldDescription>
            <FieldError For="() => _model.Email" />
        </Field>
    </FieldGroup>
    <Button Type="submit">Save</Button>
</EditForm>

@* Dialog: title is required for accessibility. *@
<Dialog>
    <DialogTrigger>
        <Button>Open</Button>
    </DialogTrigger>
    <DialogContent>
        <DialogHeader>
            <DialogTitle>Edit profile</DialogTitle>
            <DialogDescription>Make changes and save.</DialogDescription>
        </DialogHeader>
        <DialogFooter>
            <DialogClose><Button Variant="ButtonVariant.Outline">Cancel</Button></DialogClose>
        </DialogFooter>
    </DialogContent>
</Dialog>
```

## Component Selection

| Need | Use |
| --- | --- |
| Button/action | `Button` with a `ButtonVariant` |
| Form inputs | `Input`, `Textarea`, `Select`, `Combobox`, `Switch`, `Checkbox`, `RadioGroup`, `InputOTP`, `Slider`, `NumberField`, `PhoneInput` |
| 2–7 option set | `ToggleGroup` + `ToggleGroupItem` |
| Data display | `Table`, `DataTable<TItem>`, `Card`, `Badge`, `Avatar` |
| Navigation | `Sidebar`, `NavigationMenu`, `Breadcrumb`, `Tabs`, `Pagination`, `Stepper` |
| Overlays | `Dialog`, `Sheet`, `Drawer`, `AlertDialog`, `DropdownMenu`, `ContextMenu`, `Popover`, `Tooltip`, `HoverCard` |
| Feedback | `Toaster`/`ToastService`, `Alert`, `Progress`, `Skeleton`, `Spinner`, `Empty` |
| Command palette | `Command` inside `Dialog` or `CommandDialog` |
| Charts | `ChartContainer` + `ChartArea`/`ChartBar`/`ChartLine`/`ChartPie`/`ChartRadar`/`ChartRadial` |
| Layout | `Card`, `Separator`, `Resizable`, `ScrollArea`, `Accordion`, `Collapsible`, `Item` |
| Desktop/mobile shell | the `Sidebar*Block` family or `Sidebar` primitives |
| Chat / AI | `MessageScroller`, `Message`, `Bubble`, `Attachment`, `Marker`, `Trace`, `PromptInput` |
| Editors | `RichTextEditor`, `MarkdownEditor`, `CodeBlock`, `Markdown` |
| Data grids | `DataTable<TItem>`, `Kanban`, `Gantt`, `Spreadsheet`, `PivotTable`, `Tree` |

## Workflow

1. **Read the project context** — `get_project_registries` via MCP, or inspect the `.csproj`,
   `_Imports.razor` and host page.
2. **Search before writing** — `search_items_in_registries` with the user's words; check blocks too.
3. **Read the API and an example** — `view_items_in_registries` and
   `get_item_examples_from_registries`. Prefer the actual parameter names over memory.
4. **Install** — add the package, the namespace, the stylesheet and the hosts as needed
   (`get_add_command_for_items`).
5. **Compose** — use the component's full structure and the library's variants.
6. **Verify** — `dotnet build` (warnings are errors in this repository), then run the app and check
   the page in a browser, including dark mode and a narrow viewport.
7. **Audit** — run `get_audit_checklist` and fix every item.

## Detailed References

- [rules/installation.md](./rules/installation.md) — package, imports, CSS, render modes, hosts
- [rules/razor-vs-react.md](./rules/razor-vs-react.md) — React prop → C# parameter map
- [rules/components.md](./rules/components.md) — groups, overlays, Card, Tabs, Avatar, Alert, Empty, Skeleton
- [rules/forms.md](./rules/forms.md) — EditForm, FieldGroup, Field, validation, input choice
- [rules/styling.md](./rules/styling.md) — semantic tokens, spacing, size, dark mode, classes
- [rules/icons.md](./rules/icons.md) — ShadcnIcon, icon packages, sizing
- [rules/theming.md](./rules/theming.md) — presets, dark mode, RTL, contrast, theme service
- [rules/chat.md](./rules/chat.md) — MessageScroller, Message, Bubble, Attachment, Marker, Trace
- [rules/blocks-builder.md](./rules/blocks-builder.md) — blocks, PageBuilder, PageRenderer, stores
