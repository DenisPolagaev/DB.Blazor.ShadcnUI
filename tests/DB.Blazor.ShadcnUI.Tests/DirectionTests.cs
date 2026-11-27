using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>DirectionProvider</c> contract: the resolved direction, the <c>dir</c> attribute the
/// CSS hooks read, and the inheritance a nested provider gets from its ancestor.
/// </summary>
public class DirectionTests : BunitContext
{
    [Fact]
    public void DirectionProvider_RendersTheDirAttribute()
    {
        var cut = Render<DirectionProvider>(parameters => parameters
            .Add(component => component.Direction, ShadcnDirection.Rtl));

        var wrapper = cut.Find("[data-slot='direction-provider']");
        Assert.Equal("rtl", wrapper.GetAttribute("dir"));
        Assert.Equal("display: contents", wrapper.GetAttribute("style"));
    }

    [Fact]
    public void DirectionProvider_DefaultsToLtr()
    {
        var cut = Render<DirectionProvider>();

        Assert.Equal("ltr", cut.Find("[data-slot='direction-provider']").GetAttribute("dir"));
    }

    [Fact]
    public void DirectionProvider_RawDirWins()
    {
        var cut = Render<DirectionProvider>(parameters => parameters
            .Add(component => component.Direction, ShadcnDirection.Ltr)
            .Add(component => component.Dir, "rtl"));

        Assert.Equal(ShadcnDirection.Rtl, cut.Instance.Effective);
        Assert.Equal("rtl", cut.Find("[data-slot='direction-provider']").GetAttribute("dir"));
    }

    [Fact]
    public void DirectionProvider_InheritsTheParentDirection()
    {
        var cut = Render<DirectionProvider>(parameters => parameters
            .Add(component => component.Direction, ShadcnDirection.Rtl)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<DirectionProvider>(0);
                builder.CloseComponent();
            }));

        var wrappers = cut.FindAll("[data-slot='direction-provider']");
        Assert.Equal(2, wrappers.Count);
        Assert.All(wrappers, wrapper => Assert.Equal("rtl", wrapper.GetAttribute("dir")));
    }
}
