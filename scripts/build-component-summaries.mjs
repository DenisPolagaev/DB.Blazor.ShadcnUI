// Writes the XML documentation of the component classes that are declared in `.razor` files.
//
//   node scripts/build-component-summaries.mjs
//
// A Razor component's class is generated from the markup, so a `.razor` file cannot carry the
// `<summary>` that IntelliSense (and the demo's API tables) show. This script emits a partial
// declaration for every public component whose type has no XML summary in the built assembly: the
// two declarations merge, and the doc comment on this one is what the compiler publishes.
//
// The summaries are authored here because that is the only place a shared, reviewable list exists;
// the *set* of declarations is derived from the folders and the library's XML doc file, so a new
// component surfaces as a missing entry (the script prints it) instead of a silent gap.
//
// Re-run it after a build (`dotnet build src/DB.Blazor.ShadcnUI`) when a new component is added.

import fs from "node:fs";
import path from "node:path";

const root = path.resolve(import.meta.dirname, "..");
const componentsDir = path.join(root, "src/DB.Blazor.ShadcnUI/Components");
const namespace = "DB.Blazor.ShadcnUI.Components";
const output = path.join(componentsDir, "ComponentSummaries.cs");

const rootSummaries = {
  Alert: "A callout that draws attention to a message: an icon, a title and a description.",
  AlertDialog:
    "A modal confirmation dialog — the blocking counterpart of Dialog, for an action that needs an answer.",
  AspectRatio: "Keeps its content at a fixed width-to-height ratio.",
  Attachment:
    "A file or image attachment: media, name, metadata and actions, with an upload state.",
  Badge: "A compact status label: a badge, or any element that should look like one.",
  Breadcrumb: "The path to the current page, as a list of links and separators.",
  Bubble: "One conversational bubble: the message text, its side of the conversation and its reactions.",
  ButtonGroup: "Groups related buttons, and the controls between them, into one segmented control.",
  Card: "A surface with a header, content and footer for one grouped piece of information.",
  Checkbox: "A checkbox with an optional indeterminate state, backed by a native input.",
  CodeBlock: "A code block with a header, line numbers, a copy action and optional syntax highlighting.",
  Command: "A command palette: a filterable list of actions with keyboard navigation.",
  CompareSlider: "A before/after image comparison with a draggable divider.",
  Dialog: "A modal window over the page: focus-trapped content that must be dismissed.",
  DirectionProvider: "Sets the text direction (LTR/RTL) of its subtree.",
  DropdownMenu: "A menu of actions or options anchored to a trigger button.",
  Empty: "The empty state of a list, table or page: media, title, description and an action.",
  Field: "One form field: label, control, description and error, with orientation control.",
  IconLibraryProvider: "Sets the icon library — Lucide, Tabler, Hugeicons, Phosphor or Remixicon — of its subtree.",
  ShadcnIcon: "An icon rendered by name, from the set the nearest IconLibraryProvider selects.",
  InputGroup: "Composes inputs with addons, buttons and text into one control.",
  Item: "One row in a list or card: media, content, actions and a footer.",
  Kbd: "A keyboard key or shortcut, rendered as a key cap.",
  Label: "An accessible label associated with a form control.",
  Marker: "An inline status, system note or labelled separator in a conversation.",
  Message: "One turn of a conversation, with an avatar, header, content and footer.",
  NativeSelect: "A native select element with the shadcn chevron and styling.",
  NavigationMenu: "A row of links with panels that open on hover or focus.",
  QueryBuilder: "A nested AND/OR rule builder with typed values and a SQL preview.",
  Pagination: "Page navigation with previous, next and numbered page links.",
  PettyCashPlaceholder: "",
  Popover: "Rich content in a panel anchored to a trigger.",
  Progress: "A progress bar that shows the completion of a task.",
  RelativeTime: "A timestamp that updates as time passes, with the absolute value in a tooltip.",
  ScrollArea: "A styled scroll container with custom scrollbars.",
  Separator: "A visual or semantic divider between content.",
  Sheet: "A panel that slides in from an edge of the screen.",
  Sidebar: "A composable application sidebar: groups, menus, a collapsible rail and a mobile sheet.",
  Skeleton: "A placeholder shape shown while content loads.",
  Slider: "A track with one or more thumbs for choosing a value in a range.",
  Spinner: "A loading indicator.",
  Switch: "An on/off toggle backed by a native checkbox.",
  Table: "A responsive table with a header, body, footer and caption.",
  Textarea: "A multi-line text input.",
  Timeline: "Events on a vertical or horizontal line, with states and rich content.",
  Toaster: "The toast host: renders and dismisses the toasts raised through the toast service.",
  Toggle: "A two-state button that can be pressed or unpressed.",
  Trace: "The container for the steps of an agent turn: reasoning, tool calls, sources and results.",
  Graph: "The base renderer for the mdxcn text figures: a character grid with rules, ticks and labels.",
  ShadcnThemeProvider: "The provider that applies, persists and exposes the shadcn theme: preset, mode and contrast.",
  ThemeToggle: "The button that switches between light and dark mode through the theme service.",
  DataTableFilterBar: "The filter controls above a DataTable: a search box and per-column filters.",
  AlertDialogCancel: "The button that dismisses an AlertDialog without performing its action.",
};

// Suffix -> summary template. `{f}` is the family name, `{F}` the family link.
const suffixSummaries = {
  Header: "The header section of a {f}.",
  Title: "The title of a {f}.",
  Description: "The descriptive text of a {f}.",
  Content: "The content area of a {f}.",
  Footer: "The footer section of a {f}.",
  Action: "An action control of a {f}.",
  Actions: "The action controls of a {f}.",
  Trigger: "The element that opens the {f}.",
  Close: "The control that closes the {f}.",
  Item: "One item of a {f}.",
  Group: "A group inside a {f}.",
  Label: "A label inside a {f}.",
  Separator: "A visual separator inside a {f}.",
  List: "The list of a {f}.",
  Value: "The selected-value display of a {f}.",
  Portal: "The portal wrapper of a {f}.",
  Shortcut: "A keyboard shortcut hint inside a {f}.",
  Indicator: "The indicator that marks the open item of a {f}.",
  Viewport: "The shared viewport that renders the open panel of a {f}.",
  Input: "The text input of a {f}.",
  Empty: "The empty state of a {f}.",
  Loading: "The loading state of a {f}.",
  Clear: "The control that clears the {f}.",
  Link: "A link inside a {f}.",
  Next: "The next-page control of the {f}.",
  Previous: "The previous-page control of the {f}.",
  Ellipsis: "The ellipsis that stands in for the pages that do not fit.",
  Image: "The image of the {f}.",
  Fallback: "The fallback shown while the image loads or fails to load.",
  Badge: "The notification badge overlay of the {f}.",
  Media: "The media slot of the {f}.",
  Skeleton: "The loading placeholder of the {f}.",
  Rail: "The click target that toggles the {f}.",
  Inset: "The main content frame next to the {f}.",
  Provider: "The provider that owns the {f} state for its subtree.",
  Chip: "One selected value inside the {f}.",
  Chips: "The row of selected values inside the {f}.",
  ChipsInput: "The text field that adds a value inside the {f}.",
  Collection: "The collection wrapper that exposes the filtered items to the {f}.",
  Host: "The host that owns the {f} state and renders its panels.",
  Anchor: "The element the {f} is positioned against.",
  Dialog: "The {f} rendered as a modal dialog.",
  ConfirmDialog: "The {f} rendered as a confirmation dialog.",
  AddressBlock: "A postal address block for a {f}.",
  Page: "One printed page of a {f}.",
  Section: "A titled section of a {f}.",
  Totals: "The totals block of a {f}.",
  TooltipContent: "The tooltip body of a {f} chart.",
  TooltipHost: "The host that renders the tooltip of a {f} chart.",
  LegendContent: "The legend body of a {f} chart.",
  Container: "The sizing and token context that a {f} chart draws in.",
  CopyButton: "The button that copies the code of a {f} to the clipboard.",
  Line: "One line of the code in a {f}.",
};

// Family-specific exceptions that the suffix template cannot phrase well.
const overrides = {
  AccordionContent: "The collapsible panel of an AccordionItem.",
  AccordionItem: "One collapsible section of an Accordion, with its trigger and content.",
  AccordionTrigger: "The button that expands or collapses one AccordionItem.",
  AlertDialogMedia: "An image or icon area inside the AlertDialog header.",
  AvatarImage: "The image of an Avatar; AvatarFallback covers it while it loads or fails.",
  AvatarFallback: "The initials or icon shown while the Avatar image loads or fails.",
  AvatarGroup: "A row of overlapping Avatars.",
  AvatarGroupCount: "The counter shown at the end of an AvatarGroup.",
  BadgeOverflow: "The `+N` counter shown when a set of badges overflows.",
  BubbleContent: "The text or markup inside a Bubble.",
  BubbleGroup: "A run of consecutive Bubbles from the same sender.",
  BubbleReactions: "The reaction row attached to a Bubble.",
  ButtonGroupSeparator: "A separator between two buttons or controls in a ButtonGroup.",
  ButtonGroupText: "A text label between the buttons of a ButtonGroup.",
  CardAction: "The action slot in the top-right corner of a CardHeader.",
  CarouselNext: "The control that advances the Carousel one slide.",
  CarouselPrevious: "The control that moves the Carousel back one slide.",
  ChartLegend: "The legend of a Chart, with one entry per series.",
  ChartTooltip: "The tooltip of a Chart, rendered at the hovered point.",
  CheckboxCard: "A Card that acts as a checkbox.",
  CollapsibleTrigger: "The button that expands or collapses the Collapsible content.",
  CollapsibleContent: "The panel that the CollapsibleTrigger expands.",
  CommandDialog: "A Command rendered inside a Dialog, for a global command palette.",
  CommandInput: "The search field that filters the items of a Command.",
  CommandItem: "One selectable action in a Command list.",
  CommandList: "The scrollable list of a Command.",
  CommandGroup: "A titled group of related CommandItems.",
  CommandEmpty: "The message shown when a Command has no matching items.",
  CommandSeparator: "A divider between groups of commands.",
  CommandShortcut: "A keyboard shortcut hint shown at the end of a CommandItem.",
  ConfirmDialog: "A Dialog opened from a service or a trigger to confirm one action.",
  DialogClose: "The button that closes the Dialog.",
  DialogHost: "The host that renders the app's dialogs outside the page tree.",
  DialogHeader: "The header section of a Dialog: title, description and optional media.",
  DialogFooter: "The footer section of a Dialog, usually holding the actions.",
  DirectionProvider: "Sets the text direction (LTR/RTL) of its subtree.",
  DrawerHeader: "The header section of a Drawer.",
  DrawerFooter: "The footer section of a Drawer, usually holding the actions.",
  DrawerTitle: "The accessible title of a Drawer.",
  DrawerDescription: "The supporting description of a Drawer.",
  DrawerClose: "The button that closes the Drawer.",
  DrawerTrigger: "The element that opens the Drawer.",
  DropdownMenuItem: "One action or option in a DropdownMenu.",
  DropdownMenuCheckboxItem: "A DropdownMenuItem with a check box that toggles an option.",
  DropdownMenuRadioGroup: "A single-choice group inside a DropdownMenu.",
  DropdownMenuRadioItem: "A DropdownMenu item in a single-choice radio group.",
  DropdownMenuGroup: "A titled group of related DropdownMenu items.",
  DropdownMenuLabel: "A label inside a DropdownMenu.",
  DropdownMenuSeparator: "A divider between DropdownMenu items.",
  DropdownMenuShortcut: "A keyboard shortcut hint shown at the end of a DropdownMenuItem.",
  DropdownMenuSubTrigger: "The item that opens a submenu of the DropdownMenu.",
  DropdownMenuTrigger: "The element that opens the DropdownMenu.",
  ContextMenuItem: "One action or option in a ContextMenu.",
  ContextMenuCheckboxItem: "A ContextMenu item with a check box that toggles an option.",
  ContextMenuRadioGroup: "A single-choice group inside a ContextMenu.",
  ContextMenuRadioItem: "A ContextMenu item in a single-choice radio group.",
  ContextMenuGroup: "A titled group of related ContextMenu items.",
  ContextMenuLabel: "A label inside a ContextMenu.",
  ContextMenuSeparator: "A divider between ContextMenu items.",
  ContextMenuShortcut: "A keyboard shortcut hint shown at the end of a ContextMenu item.",
  ContextMenuSubTrigger: "The item that opens a submenu of the ContextMenu.",
  ContextMenuPortal: "The portal wrapper of the ContextMenu panel.",
  ContextMenuTrigger: "The region whose right click opens the ContextMenu.",
  MenubarItem: "One action or option in a Menubar menu.",
  MenubarCheckboxItem: "A Menubar item with a check box that toggles an option.",
  MenubarRadioGroup: "A single-choice group inside a Menubar menu.",
  MenubarRadioItem: "A Menubar item in a single-choice radio group.",
  MenubarGroup: "A titled group of related Menubar items.",
  MenubarLabel: "A label inside a Menubar menu.",
  MenubarSeparator: "A divider between Menubar items.",
  MenubarShortcut: "A keyboard shortcut hint shown at the end of a Menubar item.",
  MenubarSubTrigger: "The item that opens a submenu of a Menubar menu.",
  MenubarTrigger: "The top-level button that opens one Menubar menu.",
  MenubarPortal: "The portal wrapper of a Menubar panel.",
  EmptyHeader: "The header section of an Empty state.",
  EmptyTitle: "The title of an Empty state.",
  EmptyDescription: "The supporting description of an Empty state.",
  EmptyContent: "The content area of an Empty state, usually holding the action.",
  EmptyMedia: "The icon or image at the top of an Empty state.",
  FieldSet: "A group of related fields with a legend.",
  FieldLegend: "The legend of a FieldSet.",
  FieldGroup: "A vertical stack of related fields.",
  FieldContent: "The label-and-control column of a Field with a horizontal orientation.",
  FieldLabel: "The label of a Field.",
  FieldTitle: "The title of a Field whose label is not a native label element.",
  FieldDescription: "The help text of a Field.",
  FieldError: "The validation message of a Field, read from the ambient EditContext.",
  FieldSeparator: "A divider between groups of fields.",
  InputGroupAddon: "An addon at the start or end of an InputGroup: an icon, text or a button.",
  InputGroupButton: "A button inside an InputGroup.",
  InputGroupText: "Static text inside an InputGroup.",
  InputGroupTextarea: "A textarea styled as the main control of an InputGroup.",
  InputOTPGroup: "One group of InputOTP slots.",
  InputOTPSlot: "One character slot of an InputOTP.",
  InputOTPSeparator: "A separator between two InputOTP groups.",
  ItemGroup: "A list of Items with an optional header.",
  ItemHeader: "The header row of an Item, above the content.",
  ItemMedia: "The icon, avatar or image of an Item.",
  ItemContent: "The title and description column of an Item.",
  ItemTitle: "The title of an Item.",
  ItemDescription: "The supporting text of an Item.",
  ItemActions: "The action controls at the end of an Item.",
  ItemFooter: "The footer row of an Item.",
  ItemSeparator: "A divider between two Items.",
  KbdGroup: "A row of key caps, for example a key combination.",
  MarkerContent: "The text content of a Marker.",
  MarkerIcon: "The icon of a Marker.",
  MessageAvatar: "The avatar of a Message.",
  MessageHeader: "The header row of a Message: sender and timestamp.",
  MessageContent: "The content column of a Message.",
  MessageFooter: "The footer row of a Message, usually holding the actions.",
  MessageGroup: "A run of consecutive Messages from the same sender.",
  MessageScrollerProvider: "The provider that owns a MessageScroller's scroll and anchor state.",
  MessageScrollerViewport: "The scrollable viewport of a MessageScroller.",
  MessageScrollerContent: "The content column inside a MessageScroller viewport.",
  MessageScrollerItem: "One anchored turn inside a MessageScroller.",
  MessageScrollerButton: "The jump-to-latest control of a MessageScroller.",
  NativeSelectOption: "One option of a NativeSelect.",
  NativeSelectOptGroup: "A labelled group of NativeSelect options.",
  NavigationMenuList: "The top-level row of NavigationMenu items.",
  NavigationMenuTrigger: "The button that opens one NavigationMenu panel.",
  NavigationMenuContent: "One panel of a NavigationMenu.",
  NavigationMenuItem: "One top-level item of a NavigationMenu.",
  NavigationMenuLink: "A link inside a NavigationMenu panel.",
  NavigationMenuViewport: "The shared viewport that renders the open NavigationMenu panel.",
  NavigationMenuIndicator: "The indicator that marks the open NavigationMenu item.",
  PaginationContent: "The row of pagination controls.",
  PaginationItem: "One item in the pagination row.",
  PaginationLink: "One numbered page link.",
  PaginationNext: "The control that moves to the next page.",
  PaginationPrevious: "The control that moves to the previous page.",
  PaginationEllipsis: "The ellipsis that stands in for skipped pages.",
  PdfHeader: "The running header of a PdfDocument page.",
  PdfFooter: "The running footer of a PdfDocument page.",
  PdfPage: "One page of a PdfDocument.",
  PdfSection: "A titled section of a PdfDocument.",
  PdfTable: "A ruled table inside a PdfDocument.",
  PdfTotals: "The totals block of a PdfInvoice.",
  PdfAddressBlock: "A postal address block for a PdfDocument.",
  PopoverTrigger: "The element that opens the Popover.",
  PopoverHeader: "The header section of a Popover.",
  PopoverTitle: "The title of a Popover.",
  PopoverDescription: "The supporting description of a Popover.",
  PopoverAnchor: "The element the Popover is positioned against when it is not the trigger.",
  QueryBuilderGroupView: "One group of rules inside a QueryBuilder.",
  QueryBuilderRuleView: "One rule inside a QueryBuilder group.",
  QuestionnaireTitle: "The title of one Questionnaire step.",
  QuestionnaireDescription: "The supporting description of one Questionnaire step.",
  QuestionnaireProgress: "The progress indicator of a Questionnaire.",
  QuestionnaireChoices: "The list of choices of one Questionnaire step.",
  QuestionnaireChoice: "One choice of a Questionnaire step.",
  QuestionnaireChoiceInput: "The input of a Questionnaire choice.",
  QuestionnaireChoiceLabel: "The label of a Questionnaire choice.",
  QuestionnaireChoiceDescription: "The supporting description of a Questionnaire choice.",
  QuestionnaireChoiceShortcut: "The keyboard shortcut hint of a Questionnaire choice.",
  QuestionnaireInput: "The free-form input of one Questionnaire step.",
  QuestionnaireError: "The validation message of one Questionnaire step.",
  QuestionnaireActions: "The action row of one Questionnaire step.",
  QuestionnaireNext: "The control that moves to the next Questionnaire step.",
  QuestionnairePrevious: "The control that moves to the previous Questionnaire step.",
  QuestionnaireSkip: "The control that skips the current Questionnaire step.",
  QuestionnaireSubmit: "The control that submits a Questionnaire.",
  RadioGroupItem: "One radio option of a RadioGroup.",
  ScrollBar: "A custom scrollbar inside a ScrollArea.",
  SelectGroup: "A labelled group of related Select options.",
  SelectItem: "One selectable option of a Select.",
  SelectLabel: "A label inside a Select group.",
  SelectSeparator: "A divider between Select options.",
  SelectTrigger: "The button that opens the Select list.",
  SelectValue: "The selected-value display inside a SelectTrigger.",
  SelectScrollUpButton: "The control that scrolls the Select list towards the start.",
  SelectScrollDownButton: "The control that scrolls the Select list towards the end.",
  SheetHeader: "The header section of a Sheet.",
  SheetTitle: "The accessible title of a Sheet.",
  SheetDescription: "The supporting description of a Sheet.",
  SheetFooter: "The footer section of a Sheet, usually holding the actions.",
  SheetClose: "The button that closes the Sheet.",
  SheetTrigger: "The element that opens the Sheet.",
  SidebarHeader: "The header section of a Sidebar.",
  SidebarFooter: "The footer section of a Sidebar.",
  SidebarContent: "The scrollable content area of a Sidebar.",
  SidebarGroup: "A titled group of Sidebar menu items.",
  SidebarGroupLabel: "The label of a Sidebar group.",
  SidebarGroupAction: "The action button of a Sidebar group header.",
  SidebarGroupContent: "The content area of a Sidebar group.",
  SidebarMenu: "A list of Sidebar menu items.",
  SidebarMenuItem: "One row in a Sidebar menu.",
  SidebarMenuButton: "One link or button in a Sidebar menu.",
  SidebarMenuAction: "The action button shown on hover at the end of a Sidebar menu item.",
  SidebarMenuBadge: "The notification badge at the end of a Sidebar menu item.",
  SidebarMenuSkeleton: "The loading placeholder for Sidebar menu rows.",
  SidebarMenuSub: "A nested list of Sidebar menu items.",
  SidebarMenuSubItem: "One row in a nested Sidebar menu.",
  SidebarMenuSubButton: "One link or button in a nested Sidebar menu.",
  SidebarRail: "The click target on the edge of a Sidebar that toggles it.",
  SidebarInset: "The main content frame next to a Sidebar.",
  SidebarInput: "The search input of a Sidebar.",
  SidebarSeparator: "A divider between Sidebar sections.",
  SidebarTrigger: "The button that toggles a Sidebar.",
  TableHeader: "The header row group of a Table.",
  TableBody: "The body row group of a Table.",
  TableFooter: "The footer row group of a Table.",
  TableRow: "One row of a Table.",
  TableHead: "One header cell of a Table.",
  TableCell: "One data cell of a Table.",
  TableCaption: "The caption of a Table.",
  TabsList: "The row of tab triggers.",
  TabsTrigger: "The button that activates one tab.",
  TabsContent: "The panel of one tab.",
  ToggleGroupItem: "One toggle button in a ToggleGroup.",
  TooltipTrigger: "The element that shows the Tooltip on hover or focus.",
  TraceLine: "One line of a Trace step: icon, title and description.",
  TraceTitle: "The title of a Trace step.",
  TraceDescription: "The supporting text of a Trace step.",
  TraceIcon: "The icon of a Trace step.",
  TraceCollapsible: "A Trace step that expands into its detail.",
  TraceCollapsibleTrigger: "The button that expands one TraceCollapsible step.",
  TraceCollapsibleContent: "The detail of a TraceCollapsible step.",
  CardHeader: "The header section of a Card: title, description and action.",
  CardTitle: "The title of a Card.",
  CardDescription: "The supporting description of a Card.",
  CardContent: "The content area of a Card.",
  CardFooter: "The footer section of a Card.",
  CardAction: "The action slot in the top-right corner of a CardHeader.",
  CodeBlockHeader: "The header bar of a CodeBlock: title and actions.",
  CodeBlockTitle: "The title of a CodeBlock, usually the file name or language.",
  CodeBlockActions: "The action controls of a CodeBlock header.",
  CodeBlockContent: "The code region of a CodeBlock.",
  CodeBlockLine: "One line of the code in a CodeBlock.",
  CodeBlockFooter: "The footer bar of a CodeBlock.",
  CodeBlockCopyButton: "The button that copies the code of a CodeBlock to the clipboard.",
  ChartContainer: "The sizing and token context that a Chart draws in.",
  ChartLegendContent: "The legend body of a Chart.",
  ChartTooltipContent: "The tooltip body of a Chart.",
  ChartTooltipHost: "The host that renders the Chart tooltip at the hovered point.",
  ComboboxChips: "The row of selected values inside a Combobox.",
  ComboboxChip: "One selected value inside a Combobox.",
  ComboboxChipsInput: "The text field that adds a value to a Combobox.",
  ComboboxValue: "The selected-value display of a Combobox.",
  ComboboxTrigger: "The button that opens the Combobox list.",
  ComboboxInput: "The search field of a Combobox.",
  ComboboxList: "The list of options of a Combobox.",
  ComboboxItem: "One selectable option of a Combobox.",
  ComboboxGroup: "A labelled group of related Combobox options.",
  ComboboxLabel: "A label inside a Combobox group.",
  ComboboxEmpty: "The message shown when a Combobox has no matching options.",
  ComboboxLoading: "The loading state of a Combobox list.",
  ComboboxClear: "The control that clears the Combobox value.",
  ComboboxSeparator: "A divider between Combobox options.",
  ComboboxCollection: "The collection wrapper that exposes the filtered items to the Combobox.",
  AvatarGroup: "A row of overlapping Avatars.",
  BubbleContent: "The text or markup inside a Bubble.",
  YesNoPlaceholder: "",
  Trace: "The container for the steps of an agent turn: reasoning, tool calls, sources and results.",
};

function readTypes() {
  const folders = new Map();
  for (const entry of fs.readdirSync(componentsDir, { withFileTypes: true })) {
    if (!entry.isDirectory()) continue;
    const dir = path.join(componentsDir, entry.name);
    const types = [];
    for (const file of fs.readdirSync(dir)) {
      if (file.endsWith(".razor")) {
        const source = fs.readFileSync(path.join(dir, file), "utf8");
        const base = file.slice(0, -".razor".length);
        types.push({ name: base, generic: /@typeparam\s+\w+/.test(source), folder: entry.name });
      } else if (file.endsWith(".cs") && file === `${entry.name}.cs`) {
        types.push({ name: entry.name, generic: false, folder: entry.name });
      }
    }
    folders.set(entry.name, types);
  }
  return folders;
}

function documentedTypes() {
  const candidates = [
    path.join(root, "src/DB.Blazor.ShadcnUI/bin/Debug/net10.0/DB.Blazor.ShadcnUI.xml"),
    path.join(root, "src/DB.Blazor.ShadcnUI/bin/Release/net10.0/DB.Blazor.ShadcnUI.xml"),
  ];
  const file = candidates.find((candidate) => fs.existsSync(candidate));
  if (!file) {
    throw new Error("Build the library first: src/DB.Blazor.ShadcnUI/bin/.../DB.Blazor.ShadcnUI.xml is missing.");
  }
  const xml = fs.readFileSync(file, "utf8");
  return new Set([...xml.matchAll(/<member name="T:([^"]+)"/g)].map((match) => match[1]));
}

const documented = documentedTypes();
const families = [...readTypes().keys()].sort((a, b) => b.length - a.length);

function familyOf(name) {
  return families.find((family) => name.startsWith(family)) ?? "";
}

function summaryFor(name, generic) {
  const bare = name.replace(/`\d+$/, "");
  if (rootSummaries[bare]) {
    return rootSummaries[bare];
  }
  if (overrides[bare]) {
    return overrides[bare];
  }

  if (bare.endsWith("Icon")) {
    const glyph = bare
      .slice(0, -"Icon".length)
      .replace(/([a-z0-9])([A-Z])/g, "$1-$2")
      .toLowerCase();
    return `The \`${glyph}\` glyph, rendered by the active icon library.`;
  }

  if (bare.startsWith("Graph") && bare.length > "Graph".length) {
    const figure = bare
      .slice("Graph".length)
      .replace(/([a-z0-9])([A-Z])/g, "$1-$2")
      .toLowerCase();
    return `The \`${figure}\` text figure: a character-drawn chart rendered by Graph.`;
  }

  const family = familyOf(bare);
  const suffix = bare.slice(family.length);
  if (suffix && suffixSummaries[suffix]) {
    return suffixSummaries[suffix].replaceAll("{f}", family);
  }

  return null;
}

const missing = [];
for (const [, types] of readTypes()) {
  for (const type of types) {
    const full = `${namespace}.${type.name}`;
    const documentedName = type.generic ? `${full}\`1` : full;
    if (documented.has(documentedName)) {
      continue;
    }
    const summary = summaryFor(type.name, type.generic);
    if (!summary) {
      missing.push(type.name);
      continue;
    }
    missing.push({ name: type.name, generic: type.generic, summary });
  }
}

const unresolved = missing.filter((entry) => typeof entry === "string");
const resolved = missing.filter((entry) => typeof entry !== "string");

const lines = [
  "// <auto-generated />",
  "// Generated by scripts/build-component-summaries.mjs — edit the summaries in that script.",
  "//",
  "// XML documentation for the component classes that are declared in `.razor` files: a doc comment",
  "// cannot live in the generated class, so it lives on a matching partial declaration.",
  "",
  "namespace DB.Blazor.ShadcnUI.Components;",
  "",
];

for (const entry of resolved.sort((a, b) => a.name.localeCompare(b.name))) {
  const declaration = entry.generic ? `public partial class ${entry.name}<TItem> { }` : `public partial class ${entry.name} { }`;
  const summary = entry.summary
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replace(/`([^`]+)`/g, "<c>$1</c>");
  lines.push(`/// <summary>${summary}</summary>`);
  lines.push(declaration);
  lines.push("");
}

fs.writeFileSync(output, lines.join("\n"));
console.log(`Wrote ${output} (${resolved.length} summaries)`);
if (unresolved.length > 0) {
  console.log(`Missing summaries (${unresolved.length}): ${unresolved.sort().join(", ")}`);
}
