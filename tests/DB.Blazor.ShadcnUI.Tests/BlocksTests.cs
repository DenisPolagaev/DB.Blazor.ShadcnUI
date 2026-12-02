using Bunit;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Renders every page block the Blocks package ships. The blocks are compositions, not primitives,
/// so a smoke render is what protects them from a breaking change in a component they build on.
/// </summary>
public class BlocksTests : BunitContext
{
    /// <summary>Every block component in <c>DB.Blazor.ShadcnUI.Blocks</c>.</summary>
    public static TheoryData<Type> Blocks
    {
        get
        {
            var data = new TheoryData<Type>();
            foreach (var type in typeof(DB.Blazor.ShadcnUI.Blocks.Sidebar01Block).Assembly.GetTypes()
                         .Where(type => type is { IsClass: true, IsAbstract: false } &&
                                        typeof(Microsoft.AspNetCore.Components.IComponent).IsAssignableFrom(type) &&
                                        type.Name.EndsWith("Block", StringComparison.Ordinal) &&
                                        type.Namespace == "DB.Blazor.ShadcnUI.Blocks")
                         .OrderBy(type => type.Name, StringComparer.Ordinal))
            {
                data.Add(type);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Blocks))]
    public void Block_RendersWithoutThrowing(Type block)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = Render(builder =>
        {
            builder.OpenComponent(0, block);
            builder.CloseComponent();
        });

        Assert.NotEmpty(cut.Markup);
    }

    [Fact]
    public void Package_ShipsTheExpectedBlockCount()
    {
        Assert.Equal(87, Blocks.Count());
    }
}
