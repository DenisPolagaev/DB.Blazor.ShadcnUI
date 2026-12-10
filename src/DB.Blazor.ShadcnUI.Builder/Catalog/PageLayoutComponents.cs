namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>The builder's own layout nodes, offered before the components in the palette.</summary>
/// <remarks>
/// Layout nodes are the "canvas" of the page: without them a page is a single column of blocks.
/// They are plain Tailwind grid/flex utilities written in the component, so the classes a saved page
/// uses are already in the compiled stylesheet.
/// </remarks>
internal static class PageLayoutComponents
{
    /// <summary>The layout descriptors.</summary>
    public static IReadOnlyList<BlockDescriptor> Create() =>
    [
        new BlockDescriptor("layout:stack", "Stack", "Layout", typeof(PageStack))
        {
            Kind = BlockKind.Layout,
            Description = "A vertical stack with a consistent gap.",
            Tags = ["layout", "stack", "column", "vertical"],
            Properties = [TextProperty("Nodes text")],
        },
        new BlockDescriptor("layout:columns", "Columns", "Layout", typeof(PageColumns))
        {
            Kind = BlockKind.Layout,
            Description = "A responsive grid: one column on a phone, two or three on a tablet.",
            Tags = ["layout", "columns", "grid", "row"],
            Properties =
            [
                BlockProperty.Field("Columns", "Columns", BlockPropertyKind.Number, System.Text.Json.Nodes.JsonValue.Create(2d)),
                TextProperty("Nodes text"),
            ],
        },
    ];

    private static BlockProperty TextProperty(string label) =>
        BlockProperty.Field(
            "Text",
            label,
            BlockPropertyKind.Text,
            System.Text.Json.Nodes.JsonValue.Create(string.Empty),
            parameterName: "ChildContent",
            description: "Used when the node has no children.");
}
