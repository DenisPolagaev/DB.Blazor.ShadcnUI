using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using DB.Blazor.ShadcnUI.Components;

namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>The palette groups of the single components.</summary>
public static class ComponentGroups
{
    /// <summary>Cards, item rows and the other structural parts.</summary>
    public const string Layout = "Layout";

    /// <summary>Badges, alerts, progress and the other feedback parts.</summary>
    public const string Display = "Display";

    /// <summary>Inputs, switches and labels.</summary>
    public const string Forms = "Forms";

    /// <summary>Navigation and paging.</summary>
    public const string Navigation = "Navigation";

    /// <summary>Dialogs, sheets, popovers and menus.</summary>
    public const string Overlays = "Overlays";

    /// <summary>Rich content such as Markdown and code.</summary>
    public const string Content = "Content";

    /// <summary>Tables and lists.</summary>
    public const string Data = "Data";
}

/// <summary>
/// Builds the component catalog: one palette entry per visual component, with presets.
/// </summary>
/// <remarks>
/// <para>
/// The palette only offers components a person would drop on a page. Composite components arrive as
/// <em>presets</em> - a <c>Card</c> with its header, title, description, content and footer, a
/// <c>Dialog</c> with a trigger and a body - because a person writes them that way too. The parts
/// (<c>CardHeader</c>, <c>DialogContent</c>, ...) are catalogued but hidden from the palette; they
/// live in the collapsed "component parts" list for the rare case that one has to be added by hand.
/// </para>
/// <para>
/// Everything is reflection over the component's own <c>[Parameter]</c>s: the default of every
/// editable parameter comes from a fresh instance, so the inspector cannot drift from the component.
/// </para>
/// </remarks>
internal static class ComponentDescriptors
{
    private const string Namespace = "DB.Blazor.ShadcnUI.Components";

    /// <summary>One palette entry; <paramref name="Template"/> turns it into a preset.</summary>
    private sealed record Entry(
        string Type,
        string Category,
        bool Container = false,
        string? Text = null,
        Func<BlockCatalog, PageSection?>? Template = null,
        string? Description = null);

    private static readonly Dictionary<string, string> TextDefaults = new(StringComparer.Ordinal)
    {
        ["Button"] = "Button",
        ["Badge"] = "Badge",
        ["Label"] = "Label",
        ["Kbd"] = "⌘K",
        ["BreadcrumbLink"] = "Home",
        ["BreadcrumbPage"] = "Page",
    };

    /// <summary>The palette, in order. Everything else in the namespace becomes a hidden part.</summary>
    private static readonly Entry[] Palette =
    [
        // Layout
        new("Card", ComponentGroups.Layout, true, Template: CardPreset,
            Description: "A card with a title, a description, content and a footer button."),
        new("Item", ComponentGroups.Layout, true, Template: ItemPreset,
            Description: "A list row with a header, a title and a description."),
        new("Empty", ComponentGroups.Layout, true, Template: EmptyPreset,
            Description: "An empty state with a title, a description and an action."),
        new("Field", ComponentGroups.Layout, true, Template: FieldPreset,
            Description: "A labelled field: label, input and help text."),
        new("InputGroup", ComponentGroups.Layout, true, Template: InputGroupPreset,
            Description: "An input with an inline addon and a button."),
        new("ButtonGroup", ComponentGroups.Layout, true, Template: ButtonGroupPreset,
            Description: "Two buttons joined into one control."),
        new("Separator", ComponentGroups.Layout),
        new("AspectRatio", ComponentGroups.Layout),
        new("ResizablePanelGroup", ComponentGroups.Layout, true, Template: ResizablePreset,
            Description: "Two resizable panels side by side."),

        // Display
        new("Badge", ComponentGroups.Display),
        new("Alert", ComponentGroups.Display, true, Template: AlertPreset,
            Description: "An alert with a title and a description."),
        new("Avatar", ComponentGroups.Display, true, Template: AvatarPreset,
            Description: "An avatar with initials as the fallback."),
        new("Progress", ComponentGroups.Display),
        new("Skeleton", ComponentGroups.Display),
        new("Spinner", ComponentGroups.Display),
        new("Kbd", ComponentGroups.Display),
        new("Rating", ComponentGroups.Display),
        new("NumberTicker", ComponentGroups.Display),
        new("RelativeTime", ComponentGroups.Display),
        new("TextAnimate", ComponentGroups.Display),
        new("CompareSlider", ComponentGroups.Display),

        // Forms
        new("Button", ComponentGroups.Forms),
        new("Input", ComponentGroups.Forms),
        new("Textarea", ComponentGroups.Forms),
        new("Label", ComponentGroups.Forms),
        new("Switch", ComponentGroups.Forms),
        new("Checkbox", ComponentGroups.Forms),
        new("Slider", ComponentGroups.Forms),
        new("Toggle", ComponentGroups.Forms, Text: "Toggle"),
        new("NativeSelect", ComponentGroups.Forms, true, Template: NativeSelectPreset,
            Description: "A native select with two options."),

        // Navigation
        new("Breadcrumb", ComponentGroups.Navigation, true, Template: BreadcrumbPreset,
            Description: "Home / Section / Page breadcrumbs."),
        new("Pagination", ComponentGroups.Navigation, true, Template: PaginationPreset,
            Description: "Previous, page numbers, next."),
        new("Tabs", ComponentGroups.Navigation, true, Template: TabsPreset,
            Description: "Two tabs with their panels."),
        new("Stepper", ComponentGroups.Navigation, true, Template: StepperPreset,
            Description: "A three-step progress header."),

        // Overlays
        new("Dialog", ComponentGroups.Overlays, true, Template: DialogPreset,
            Description: "A dialog with a trigger, a title, a description and a close button."),
        new("Sheet", ComponentGroups.Overlays, true, Template: SheetPreset,
            Description: "A side sheet with a trigger and a header."),
        new("DropdownMenu", ComponentGroups.Overlays, true, Template: DropdownMenuPreset,
            Description: "A menu button with two items."),
        new("Popover", ComponentGroups.Overlays, true, Template: PopoverPreset,
            Description: "A popover with a trigger and a body."),
        new("Tooltip", ComponentGroups.Overlays, true, Template: TooltipPreset,
            Description: "A tooltip around a button."),
        new("Collapsible", ComponentGroups.Overlays, true, Template: CollapsiblePreset,
            Description: "A collapsible section with a trigger."),
        new("Accordion", ComponentGroups.Overlays, true, Template: AccordionPreset,
            Description: "A single-open accordion with two questions."),
        new("Select", ComponentGroups.Overlays, true, Template: SelectPreset,
            Description: "A select with a trigger and two options."),

        // Content
        new("Markdown", ComponentGroups.Content, Template: MarkdownPreset,
            Description: "Markdown text rendered by the library."),
        new("CodeBlock", ComponentGroups.Content, true, Template: CodeBlockPreset,
            Description: "A code block with a header and a title."),
        new("Message", ComponentGroups.Content, true, Template: MessagePreset,
            Description: "A chat message with a header and a body."),
        new("Trace", ComponentGroups.Content, true, Template: TracePreset,
            Description: "An agent trace entry with a title and a line."),

        // Data
        new("Table", ComponentGroups.Data, true, Template: TablePreset,
            Description: "A table with a header row and one data row."),
    ];

    /// <summary>Parameters of the component base classes that are composition, not content.</summary>
    private static readonly HashSet<string> Hidden = new(StringComparer.Ordinal)
    {
        "Class", "Style", "AdditionalAttributes", "ChildContent", "DataSlot", "Id", "For",
    };

    /// <summary>Builds the catalog: the palette entries first, then the parts.</summary>
    public static IReadOnlyList<BlockDescriptor> Create()
    {
        var assembly = typeof(Button).Assembly;
        var types = ReadComponentTypes(assembly).ToDictionary(type => BaseName(type), StringComparer.Ordinal);
        var descriptors = new List<BlockDescriptor>(types.Count);

        foreach (var entry in Palette)
        {
            if (types.TryGetValue(entry.Type, out var type) && Describe(entry, type) is { } descriptor)
            {
                descriptors.Add(descriptor);
            }
        }

        var palette = Palette.Select(entry => entry.Type).ToHashSet(StringComparer.Ordinal);

        foreach (var (name, type) in types.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!palette.Contains(name) && Describe(Part(name), type) is { } descriptor)
            {
                descriptors.Add(descriptor);
            }
        }

        return descriptors;
    }

    private static Entry Part(string type) => new(type, ComponentGroups.Layout);

    /// <summary>Every public component in the namespace, closed over <c>string</c> when generic.</summary>
    private static IEnumerable<Type> ReadComponentTypes(Assembly assembly) =>
        assembly.GetTypes()
            .Where(type => type is { IsPublic: true, IsAbstract: false } &&
                           typeof(IComponent).IsAssignableFrom(type) &&
                           type.Namespace == Namespace &&
                           !type.Name.EndsWith("Icon", StringComparison.Ordinal))
            .Select(Close);

    private static Type Close(Type type)
    {
        if (!type.IsGenericTypeDefinition)
        {
            return type;
        }

        var arguments = type.GetGenericArguments();

        return arguments.Length == 1 ? type.MakeGenericType(typeof(string)) : type;
    }

    private static string BaseName(Type type) => type.Name.Split('`')[0];

    private static BlockDescriptor? Describe(Entry entry, Type type)
    {
        if (type.IsGenericTypeDefinition || type.IsAbstract)
        {
            return null;
        }

        var instance = CreateInstance(type);
        var parameters = ReadParameters(type).ToArray();
        var properties = new List<BlockProperty>();
        var hasChildContent = parameters.Any(parameter => parameter.Name == "ChildContent");

        // A component can own a parameter literally named Text (CodeBlockLine, PdfFooter): then the
        // synthetic ChildContent field would collide, so the real parameter wins.
        if (hasChildContent && !parameters.Any(parameter => parameter.Name == "Text"))
        {
            properties.Add(BlockProperty.Field(
                "Text",
                "Text",
                BlockPropertyKind.Text,
                JsonValue.Create(string.Empty),
                parameterName: "ChildContent",
                description: "Used when the node has no children."));
        }

        foreach (var parameter in parameters.OrderBy(parameter => parameter.Name, StringComparer.Ordinal))
        {
            if (Hidden.Contains(parameter.Name) || parameter.Name == "ChildContent")
            {
                continue;
            }

            if (BuildProperty(parameter, instance) is { } property)
            {
                properties.Add(property);
            }
        }

        var name = BaseName(type);
        var part = !IsPalette(name);
        var title = Humanize(name);

        return new BlockDescriptor($"component:{Kebab(name)}", title, entry.Category, type)
        {
            Kind = BlockKind.Component,
            IsPart = part,
            AcceptsChildrenOverride = entry.Container || (part && hasChildContent),
            Description = entry.Description ?? string.Empty,
            Tags = [name, entry.Category],
            DefaultText = entry.Text ?? TextDefaults.GetValueOrDefault(name),
            Properties = properties,
            Template = entry.Template,
        };
    }

    private static bool IsPalette(string name) => Palette.Any(entry => string.Equals(entry.Type, name, StringComparison.Ordinal));

    /* ---------------------------------------------------------------------------------------- */
    /* Presets: what a person would write by hand, in one drop.                                  */
    /* ---------------------------------------------------------------------------------------- */

    private static PageSection? CardPreset(BlockCatalog catalog)
    {
        var card = N(catalog, "Card");

        if (card is null)
        {
            return null;
        }

        Add(card, Group(catalog, "CardHeader", N(catalog, "CardTitle", "Card title"),
            N(catalog, "CardDescription", "A short description of the card.")));
        Add(card, N(catalog, "CardContent"));
        Add(card, Group(catalog, "CardFooter", N(catalog, "Button", "Action")));

        return card;
    }

    private static PageSection? AlertPreset(BlockCatalog catalog)
    {
        var alert = N(catalog, "Alert");

        if (alert is null)
        {
            return null;
        }

        Add(alert, N(catalog, "AlertTitle", "Heads up!"));
        Add(alert, N(catalog, "AlertDescription", "You can add components to your page from the palette."));

        return alert;
    }

    private static PageSection? ItemPreset(BlockCatalog catalog)
    {
        var item = N(catalog, "Item");

        if (item is null)
        {
            return null;
        }

        Add(item, Group(catalog, "ItemHeader", N(catalog, "ItemTitle", "Item title")));
        Add(item, Group(catalog, "ItemContent", N(catalog, "ItemDescription", "Item description.")));

        return item;
    }

    private static PageSection? AvatarPreset(BlockCatalog catalog)
    {
        var avatar = N(catalog, "Avatar");

        Add(avatar, N(catalog, "AvatarFallback", "CN"));

        return avatar;
    }

    private static PageSection? EmptyPreset(BlockCatalog catalog)
    {
        var empty = N(catalog, "Empty");

        if (empty is null)
        {
            return null;
        }

        Add(empty, Group(catalog, "EmptyHeader",
            N(catalog, "EmptyTitle", "No results"),
            N(catalog, "EmptyDescription", "Try another search, or create the first item.")));
        Add(empty, Group(catalog, "EmptyContent", N(catalog, "Button", "Create")));

        return empty;
    }

    private static PageSection? FieldPreset(BlockCatalog catalog)
    {
        var field = N(catalog, "Field");

        if (field is null)
        {
            return null;
        }

        Add(field, N(catalog, "FieldLabel", "Email"));
        Add(field, N(catalog, "Input"));
        Add(field, N(catalog, "FieldDescription", "We never share your address."));

        return field;
    }

    private static PageSection? InputGroupPreset(BlockCatalog catalog)
    {
        var group = N(catalog, "InputGroup");

        if (group is null)
        {
            return null;
        }

        Add(group, N(catalog, "InputGroupInput"));
        Add(group, Group(catalog, "InputGroupAddon", N(catalog, "InputGroupText", "@")));

        return group;
    }

    private static PageSection? ButtonGroupPreset(BlockCatalog catalog)
    {
        var group = N(catalog, "ButtonGroup");

        Add(group, N(catalog, "Button", "Day"));
        Add(group, N(catalog, "Button", "Week"));

        return group;
    }

    private static PageSection? ResizablePreset(BlockCatalog catalog)
    {
        var group = N(catalog, "ResizablePanelGroup");

        if (group is null)
        {
            return null;
        }

        Add(group, N(catalog, "ResizablePanel"));
        Add(group, N(catalog, "ResizableHandle"));
        Add(group, N(catalog, "ResizablePanel"));

        return group;
    }

    private static PageSection? BreadcrumbPreset(BlockCatalog catalog)
    {
        var breadcrumb = N(catalog, "Breadcrumb");
        var list = N(catalog, "BreadcrumbList");

        if (breadcrumb is null || list is null)
        {
            return null;
        }

        Add(list, Group(catalog, "BreadcrumbItem", N(catalog, "BreadcrumbLink", "Home")));
        Add(list, N(catalog, "BreadcrumbSeparator"));
        Add(list, Group(catalog, "BreadcrumbItem", N(catalog, "BreadcrumbPage", "Components")));
        Add(breadcrumb, list);

        return breadcrumb;
    }

    private static PageSection? PaginationPreset(BlockCatalog catalog)
    {
        var pagination = N(catalog, "Pagination");
        var content = N(catalog, "PaginationContent");

        if (pagination is null || content is null)
        {
            return null;
        }

        Add(content, Group(catalog, "PaginationItem", N(catalog, "PaginationPrevious")));

        foreach (var page in new[] { "1", "2", "3" })
        {
            Add(content, Group(catalog, "PaginationItem", N(catalog, "PaginationLink", page)));
        }

        Add(content, Group(catalog, "PaginationItem", N(catalog, "PaginationNext")));
        Add(pagination, content);

        return pagination;
    }

    private static PageSection? TabsPreset(BlockCatalog catalog)
    {
        var tabs = N(catalog, "Tabs");
        var list = N(catalog, "TabsList");

        if (tabs is null || list is null)
        {
            return null;
        }

        foreach (var (value, label) in new[] { ("account", "Account"), ("password", "Password") })
        {
            var trigger = N(catalog, "TabsTrigger", label);
            Set(trigger, "Value", value);
            Add(list, trigger);

            var content = N(catalog, "TabsContent");
            Set(content, "Value", value);

            var body = N(catalog, "Markdown");
            Set(body, "Content", $"{label} settings live here.");
            Add(content, body);

            Add(tabs, content);
        }

        tabs.Children.Insert(0, list);
        return tabs;
    }

    private static PageSection? AccordionPreset(BlockCatalog catalog)
    {
        var accordion = N(catalog, "Accordion");

        if (accordion is null)
        {
            return null;
        }

        Set(accordion, "Type", "Single");
        Set(accordion, "Collapsible", true);

        foreach (var (value, question) in new[] { ("item-1", "Is it accessible?"), ("item-2", "Is it styled?") })
        {
            var item = N(catalog, "AccordionItem");
            Set(item, "Value", value);
            Add(item, N(catalog, "AccordionTrigger", question));
            Add(item, N(catalog, "AccordionContent", "Yes. It follows the WAI-ARIA pattern."));
            Add(accordion, item);
        }

        return accordion;
    }

    private static PageSection? SelectPreset(BlockCatalog catalog)
    {
        var select = N(catalog, "Select");
        var trigger = N(catalog, "SelectTrigger");
        var content = N(catalog, "SelectContent");

        if (select is null || trigger is null || content is null)
        {
            return null;
        }

        Add(trigger, N(catalog, "SelectValue"));
        Add(select, trigger);

        foreach (var (value, label) in new[] { ("apple", "Apple"), ("banana", "Banana") })
        {
            var item = N(catalog, "SelectItem", label);
            Set(item, "Value", value);
            Add(content, item);
        }

        Add(select, content);
        return select;
    }

    private static PageSection? TablePreset(BlockCatalog catalog)
    {
        var table = N(catalog, "Table");
        var header = N(catalog, "TableHeader");
        var body = N(catalog, "TableBody");

        if (table is null || header is null || body is null)
        {
            return null;
        }

        var headRow = N(catalog, "TableRow");

        foreach (var title in new[] { "Name", "Status", "Amount" })
        {
            Add(headRow, N(catalog, "TableHead", title));
        }

        Add(header, headRow);

        var bodyRow = N(catalog, "TableRow");

        foreach (var cell in new[] { "Acme Inc.", "Paid", "$250.00" })
        {
            Add(bodyRow, N(catalog, "TableCell", cell));
        }

        Add(body, bodyRow);
        Add(table, header);
        Add(table, body);

        return table;
    }

    private static PageSection? DialogPreset(BlockCatalog catalog)
    {
        var dialog = N(catalog, "Dialog");

        if (dialog is null)
        {
            return null;
        }

        Add(dialog, Group(catalog, "DialogTrigger", N(catalog, "Button", "Open dialog")));

        var content = N(catalog, "DialogContent");

        if (content is not null)
        {
            Add(content, Group(catalog, "DialogHeader",
                N(catalog, "DialogTitle", "Edit profile"),
                N(catalog, "DialogDescription", "Make changes here and press save.")));
            Add(content, Group(catalog, "DialogFooter", Group(catalog, "DialogClose", N(catalog, "Button", "Close"))));
            Add(dialog, content);
        }

        return dialog;
    }

    private static PageSection? SheetPreset(BlockCatalog catalog)
    {
        var sheet = N(catalog, "Sheet");

        if (sheet is null)
        {
            return null;
        }

        Add(sheet, Group(catalog, "SheetTrigger", N(catalog, "Button", "Open sheet")));

        var content = N(catalog, "SheetContent");

        if (content is not null)
        {
            Add(content, Group(catalog, "SheetHeader",
                N(catalog, "SheetTitle", "Settings"),
                N(catalog, "SheetDescription", "Change the page settings.")));
            Add(sheet, content);
        }

        return sheet;
    }

    private static PageSection? DropdownMenuPreset(BlockCatalog catalog)
    {
        var menu = N(catalog, "DropdownMenu");

        if (menu is null)
        {
            return null;
        }

        Add(menu, Group(catalog, "DropdownMenuTrigger", N(catalog, "Button", "Menu")));
        Add(menu, Group(catalog, "DropdownMenuContent",
            N(catalog, "DropdownMenuItem", "Profile"),
            N(catalog, "DropdownMenuSeparator"),
            N(catalog, "DropdownMenuItem", "Sign out")));

        return menu;
    }

    private static PageSection? PopoverPreset(BlockCatalog catalog)
    {
        var popover = N(catalog, "Popover");

        if (popover is null)
        {
            return null;
        }

        Add(popover, Group(catalog, "PopoverTrigger", N(catalog, "Button", "Open popover")));
        Add(popover, Group(catalog, "PopoverContent",
            N(catalog, "PopoverTitle", "Dimensions"),
            N(catalog, "PopoverDescription", "Set the width and height of the layer.")));

        return popover;
    }

    private static PageSection? TooltipPreset(BlockCatalog catalog)
    {
        var tooltip = N(catalog, "Tooltip");

        if (tooltip is null)
        {
            return null;
        }

        Add(tooltip, Group(catalog, "TooltipTrigger", N(catalog, "Button", "Hover me")));
        Add(tooltip, N(catalog, "TooltipContent", "Add to library"));

        return tooltip;
    }

    private static PageSection? CollapsiblePreset(BlockCatalog catalog)
    {
        var collapsible = N(catalog, "Collapsible");

        if (collapsible is null)
        {
            return null;
        }

        Add(collapsible, Group(catalog, "CollapsibleTrigger", N(catalog, "Button", "Toggle")));
        Add(collapsible, N(catalog, "CollapsibleContent", "Hidden content."));

        return collapsible;
    }

    private static PageSection? NativeSelectPreset(BlockCatalog catalog)
    {
        var select = N(catalog, "NativeSelect");

        if (select is null)
        {
            return null;
        }

        foreach (var (value, label) in new[] { ("one", "One"), ("two", "Two") })
        {
            var option = N(catalog, "NativeSelectOption", label);
            Set(option, "Value", value);
            Add(select, option);
        }

        return select;
    }

    private static PageSection? StepperPreset(BlockCatalog catalog)
    {
        var stepper = N(catalog, "Stepper");

        if (stepper is null)
        {
            return null;
        }

        foreach (var (index, title) in new[] { (0, "Account"), (1, "Details"), (2, "Done") })
        {
            var item = N(catalog, "StepperItem");
            Set(item, "Index", index);
            Set(item, "Title", title);
            Add(stepper, item);
        }

        return stepper;
    }

    private static PageSection? MarkdownPreset(BlockCatalog catalog)
    {
        var markdown = N(catalog, "Markdown");
        Set(markdown, "Content", "**Hello** from a Markdown node. Edit this text in the inspector.");

        return markdown;
    }

    private static PageSection? CodeBlockPreset(BlockCatalog catalog)
    {
        var block = N(catalog, "CodeBlock");

        if (block is null)
        {
            return null;
        }

        Add(block, Group(catalog, "CodeBlockHeader", N(catalog, "CodeBlockTitle", "example.ts")));

        var content = N(catalog, "CodeBlockContent");
        Set(content, "Code", "console.log('hello');");
        Set(content, "Language", "ts");
        Add(block, content);

        return block;
    }

    private static PageSection? MessagePreset(BlockCatalog catalog)
    {
        var message = N(catalog, "Message");

        if (message is null)
        {
            return null;
        }

        Add(message, N(catalog, "MessageHeader", "Assistant"));
        Add(message, N(catalog, "MessageContent", "Sure, here is the summary you asked for."));

        return message;
    }

    private static PageSection? TracePreset(BlockCatalog catalog)
    {
        var trace = N(catalog, "Trace");

        if (trace is null)
        {
            return null;
        }

        Add(trace, N(catalog, "TraceTitle", "Search the docs"));
        Add(trace, N(catalog, "TraceDescription", "Found 4 results in 120 ms."));

        return trace;
    }

    /* Helpers --------------------------------------------------------------------------------- */

    private static PageSection? N(BlockCatalog catalog, string name, string? text = null)
    {
        if (catalog.Find($"component:{Kebab(name)}") is not { } descriptor)
        {
            return null;
        }

        var node = new PageSection
        {
            Block = descriptor.Slug,
            Props = descriptor.CreateDefaultProps(),
        };

        if (text is not null && descriptor.Properties.Any(property => property.Name == "Text"))
        {
            node.Props["Text"] = text;
        }

        return node;
    }

    private static PageSection? Group(BlockCatalog catalog, string name, params PageSection?[] children)
    {
        var group = N(catalog, name);

        if (group is null)
        {
            return null;
        }

        foreach (var child in children)
        {
            Add(group, child);
        }

        return group;
    }

    private static void Add(PageSection? parent, PageSection? child)
    {
        if (parent is not null && child is not null)
        {
            parent.Children.Add(child);
        }
    }

    private static void Set(PageSection? node, string property, object? value)
    {
        if (node is null)
        {
            return;
        }

        node.Props[property] = JsonSerializer.SerializeToNode(value, value?.GetType() ?? typeof(string), PageDocumentJson.Options);
    }

    private static IEnumerable<PropertyInfo> ReadParameters(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetCustomAttribute<ParameterAttribute>() is { CaptureUnmatchedValues: false });

    private static BlockProperty? BuildProperty(PropertyInfo parameter, object? instance)
    {
        var type = Nullable.GetUnderlyingType(parameter.PropertyType) ?? parameter.PropertyType;

        var kind = type switch
        {
            _ when type == typeof(string) => BlockPropertyKind.Text,
            _ when type == typeof(bool) => BlockPropertyKind.Boolean,
            _ when type == typeof(int) || type == typeof(long) || type == typeof(short) ||
                   type == typeof(double) || type == typeof(float) || type == typeof(decimal) => BlockPropertyKind.Number,
            _ when type.IsEnum => BlockPropertyKind.Enum,
            _ => (BlockPropertyKind?)null,
        };

        if (kind is null)
        {
            return null;
        }

        var value = instance is null ? null : parameter.GetValue(instance);
        var defaultValue = value is null ? null : JsonSerializer.SerializeToNode(value, parameter.PropertyType, PageDocumentJson.Options);
        var options = kind == BlockPropertyKind.Enum ? Enum.GetNames(type) : null;

        return BlockProperty.Field(parameter.Name, Humanize(parameter.Name), kind.Value, defaultValue, options);
    }

    private static object? CreateInstance(Type type)
    {
        try
        {
            return Activator.CreateInstance(type);
        }
        catch (Exception exception) when (exception is MissingMethodException or TargetInvocationException or MemberAccessException)
        {
            return null;
        }
    }

    /// <summary><c>ShowValue</c> -&gt; <c>Show value</c>, <c>CardHeader</c> -&gt; <c>Card header</c>.</summary>
    private static string Humanize(string name)
    {
        var text = System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z0-9])([A-Z])", " $1");

        return text.Length == 0 ? name : char.ToUpperInvariant(text[0]) + text[1..];
    }

    /// <summary><c>CardHeader</c> -&gt; <c>card-header</c>.</summary>
    private static string Kebab(string name) =>
        System.Text.RegularExpressions.Regex
            .Replace(name, "(?<=[a-z0-9])([A-Z])", "-$1")
            .ToLowerInvariant();
}
